"""Read Unity text serialization without modifying assets; build source/config indexes.

Requires PyYAML for extraction only. Run with PYTHONPATH pointing to a temporary
PyYAML installation. Runtime and the Unity editor tool have no Python dependency.
"""
from pathlib import Path
import csv, json, re, collections, sys
import yaml

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'DesignerConfig'
OUT.mkdir(exist_ok=True)
DOCS = ROOT / 'Docs'
SCRIPTS = sorted((ROOT/'Assets/Scripts').rglob('*.cs'))

def rel(p): return p.relative_to(ROOT).as_posix()
def meta_guid(p):
    m = re.search(r'^guid: ([a-f0-9]+)', p.read_text(encoding='utf-8-sig', errors='replace'), re.M)
    return m.group(1) if m else ''

guid_paths = {}
for p in (ROOT/'Assets').rglob('*.meta'):
    g = meta_guid(p)
    if g: guid_paths[g] = rel(Path(str(p)[:-5]))

source_index, by_guid, all_fields = [], {}, collections.defaultdict(list)
for p in SCRIPTS:
    text = p.read_text(encoding='utf-8-sig')
    fields = {}
    pattern = r'((?:\[[^\]]*\]\s*)*)(?:public|private|protected|internal)\s+(?:(?:static|readonly|const)\s+)*([\w.<>\[\]]+)\s+(_?\w+)\s*(?:=\s*([^;\n]+))?;'
    for m in re.finditer(pattern, text):
        attr, typ, name, default = m.groups()
        tooltip = re.search(r'Tooltip\("((?:[^"\\]|\\.)*)"\)', attr)
        minimum = re.search(r'Min\(([-.\d]+)f?\)', attr)
        rang = re.search(r'Range\(([-.\d]+)f?,\s*([-.\d]+)f?\)', attr)
        info = {'type':typ, 'default':default or '', 'hint':tooltip.group(1) if tooltip else '',
                'min':rang.group(1) if rang else (minimum.group(1) if minimum else ''),
                'max':rang.group(2) if rang else '', 'line':text[:m.start()].count('\n')+1}
        fields[name] = info
        all_fields[name].append(info)
    classes = re.findall(r'\b(?:class|struct|interface|enum)\s+(\w+)(?:\s*:\s*([^\n{]+))?', text)
    events = re.findall(r'\bevent\s+([^;\n]+)\s+(\w+)\s*;', text)
    methods = re.findall(r'^\s*(?:public|private|protected|internal)\s+(?:(?:static|virtual|override|async|sealed)\s+)*(?:[\w.<>,\[\]?]+\s+)+(\w+)\s*\(',text,re.M)
    item = {'path':rel(p),'lines':len(text.splitlines()),'editor':'Editor' in p.parts,'classes':classes,'events':events,'fields':fields,'methods':list(dict.fromkeys(methods))}
    source_index.append(item)
    mp = Path(str(p)+'.meta')
    if mp.exists(): by_guid[meta_guid(mp)] = item

enum_names = {name for item in source_index for name, _ in item['classes']
              if re.search(r'\benum\s+'+re.escape(name)+r'\b',(ROOT/item['path']).read_text(encoding='utf-8-sig'))}

scene_paths = [ROOT/'Assets/Scenes'/name for name in ('Start Scene.unity','GameScenes.unity','EndingScene.unity')]
asset_paths = scene_paths + sorted((ROOT/'Assets/Prefabs').rglob('*.prefab')) + sorted((ROOT/'Assets/Data').rglob('*.asset')) + sorted((ROOT/'Assets/Audio/Libraries').glob('*.asset'))
headers = ['Category','Label','NewValue','CurrentValue','Unit','Hint','AssetPath','ObjectId','ObjectPath','Component','Property','Type','Min','Max','Source']
rows, scene_index, overrides, omissions = [], [], [], []
counts = collections.Counter()

LABELS = {
    '_moveSpeed':'基础移动速度', '_sprintMultiplier':'疾跑速度倍率', '_maxHealth':'最大生命值',
    '_damage':'单次伤害', '_hitProtection':'受伤保护时间', '_respawnProtection':'重生保护时间',
    '_hitRadius':'弹丸命中半径', '_volume':'条目音量', '_loop':'循环播放', '_clip':'音频素材',
    '_id':'稳定标识/音频编号（程序管理）', '_text':'对话正文', '_subtitle':'字幕正文',
    '_name':'条目名称', '_duration':'持续时间', '_fadeIn':'淡入时间', '_fadeOut':'淡出时间',
    '_startSeconds':'音频截取起点', '_endSeconds':'音频截取终点', '_minimumInterval':'最短重复间隔',
    '_priority':'播放优先级', '_enabled':'启用条目', '_quotes':'显示引号', '_effect':'画面效果枚举',
    '_panelInterval':'逐格间隔', '_panelFade':'逐格淡入', '_blendStart':'渐变开始时间',
    '_blendSeconds':'渐变时长', '_contentFraction':'画面占屏比例', '_subtitleSize':'字幕字号',
    'm_LocalPosition':'本地位置', 'm_LocalScale':'本地缩放', 'm_LocalEulerAnglesHint':'本地旋转角',
    'm_AnchoredPosition':'UI锚点位置', 'm_SizeDelta':'UI尺寸偏移', 'm_AnchorMin':'UI最小锚点',
    'm_AnchorMax':'UI最大锚点', 'm_Pivot':'UI轴心', 'm_Volume':'音源音量', 'm_Pitch':'音源音高',
    'm_audioClip':'音源素材', 'Loop':'音源循环', 'm_PlayOnAwake':'启用时播放', 'Priority':'音源优先级',
    '_initialUnlocked':'初始解锁感官位掩码', '_initialEnabled':'初始开启感官位掩码',
    '_range':'检测距离', '_lifetime':'存活时间', '_capacity':'容量上限', '_sampleDistance':'采样间距',
    '_interactRange':'交互范围', '_stageSeconds':'阶段时长', '_fadeSeconds':'黑幕淡变时长',
    '_holdSeconds':'停留时间', '_speed':'速度', '_delay':'等待时间', '_color':'颜色', '_tint':'染色',
}

def friendly(field):
    parts=field.split('.')
    translated=[LABELS.get(part, part) for part in parts]
    return ' / '.join(translated)

def info_for(field, source):
    leaf = re.sub(r'\[.*', '', field.split('.')[-1])
    if leaf in source.get('fields',{}): return source['fields'][leaf]
    found = all_fields.get(leaf, [])
    return found[0] if found and len({v['type'] for v in found})==1 else {}

def classify(component, field, typ):
    s=(component+' '+field).lower()
    if component in ('Transform','RectTransform') or any(v in s for v in ('position','offset','bounds','direction','radius','range','rect','size','distance','panels','area','anchor','pivot','scale','angle')):
        return '坐标与尺寸'
    if component=='MusicLibrary' or any(v in s for v in ('music','bgm','track')): return '音乐'
    if component in ('SfxLibrary','AudioCue') or any(v in s for v in ('audio','sound','clip','volume','pitch','cue','voice','sfx')): return '音效'
    if typ=='String': return '字幕与文本'
    return '数值与规则'

def unit_for(component, field, typ):
    s=field.lower()
    if any(v in s for v in ('seconds','duration','interval','delay','lifetime','hold','fade')): return '秒'
    if 'speed' in s and 'multiplier' not in s: return '世界单位/秒（UI/演出字段以说明为准）'
    if component=='RectTransform' and any(v in s for v in ('position','sizedelta')): return 'Canvas参考像素'
    if any(v in s for v in ('position','distance','radius','range','offset','bounds')): return '本地/世界单位，见字段'
    if any(v in s for v in ('angle','rotation')): return '度（LocalRotation为四元数，未开放）'
    return '布尔' if typ=='Boolean' else ''

def flatten(value, path=''):
    if isinstance(value, dict):
        if 'fileID' in value:
            yield path,value
        else:
            for key, val in value.items():
                if key=='serializedVersion': continue
                yield from flatten(val, f'{path}.{key}' if path else key)
    elif isinstance(value,list):
        for i,val in enumerate(value): yield from flatten(val,f'{path}.Array.data[{i}]')
    else: yield path,value

def typename(value, info, field):
    declared=info.get('type','')
    if isinstance(value,dict): return 'ObjectReference'
    if declared=='bool': return 'Boolean'
    if declared=='string' or isinstance(value,str) or value is None: return 'String'
    if declared.split('.')[-1] in enum_names or declared in ('KeyCode','DialogueSpeaker','SenseKind','Effect'): return 'Enum'
    if isinstance(value,bool): return 'Boolean'
    if isinstance(value,float) or declared in ('float','double') or field.endswith(('.x','.y','.z','.w','.r','.g','.b','.a','.width','.height')): return 'Float'
    return 'Integer'

for asset in asset_paths:
    content=asset.read_text(encoding='utf-8-sig',errors='replace')
    chunks=list(re.finditer(r'^--- !u!(\d+) &(-?\d+)([^\n]*)\n',content,re.M))
    blocks={}
    # Skip massive Tilemap/native mesh blocks; all target MonoBehaviours, objects,
    # transforms, audio sources and prefab instance records remain read in full.
    for i,m in enumerate(chunks):
        kind=int(m.group(1)); oid=m.group(2)
        if kind not in (1,4,224,114,82,1001): continue
        body=content[m.end():chunks[i+1].start() if i+1<len(chunks) else len(content)]
        try: doc=yaml.load(body, Loader=getattr(yaml,'CSafeLoader',yaml.SafeLoader))
        except yaml.YAMLError as error:
            omissions.append({'asset':rel(asset),'id':oid,'reason':str(error)[:200]}); continue
        if not doc: continue
        component=next(iter(doc)); data=doc[component] or {}
        blocks[oid]=(kind,component,data,'stripped' in m.group(3))
    gos={oid:d for oid,(k,c,d,s) in blocks.items() if k==1}
    trans={oid:d for oid,(k,c,d,s) in blocks.items() if k in (4,224)}
    go_trans={str(d.get('m_GameObject',{}).get('fileID',0)):oid for oid,d in trans.items()}
    def object_path(go, seen=None):
        seen=set() if seen is None else seen
        if go in seen: return '<cycle>'
        seen.add(go)
        name=str(gos.get(go,{}).get('m_Name','<prefab instance '+go+'>'))
        t=trans.get(go_trans.get(go,''),{})
        father=str(t.get('m_Father',{}).get('fileID',0))
        if father in trans:
            parent=str(trans[father].get('m_GameObject',{}).get('fileID',0))
            return object_path(parent,seen)+'/'+name
        return name
    per=collections.Counter()
    for oid,(kind,component,data,stripped) in blocks.items():
        if kind==1001:
            mods=data.get('m_Modification',{}).get('m_Modifications',[])
            for mod in mods: overrides.append({'asset':rel(asset),'instanceId':oid,**mod})
            continue
        source={}
        if kind==114:
            sg=data.get('m_Script',{}).get('guid','')
            source=by_guid.get(sg,{})
            if not source: continue
            component=Path(source['path']).stem
        if kind not in (114,4,224,82): continue
        go=str(data.get('m_GameObject',{}).get('fileID',0))
        labelpath=object_path(go) if go!='0' else str(data.get('m_Name',asset.stem))
        if kind==114:
            per[component]+=1
            scene_index.append({'asset':rel(asset),'id':oid,'object':labelpath,'component':component,'source':source['path'],'enabled':data.get('m_Enabled',1),'stripped':stripped})
        if stripped: continue
        if kind in (4,224):
            allowed=('m_LocalPosition','m_LocalScale','m_LocalEulerAnglesHint','m_AnchoredPosition','m_SizeDelta','m_AnchorMin','m_AnchorMax','m_Pivot')
            selected={k:v for k,v in data.items() if k in allowed}
        elif kind==82:
            selected={k:v for k,v in data.items() if k in ('m_audioClip','m_Volume','m_Pitch','Loop','m_PlayOnAwake','Priority','MinDistance','MaxDistance','Pan2D','rolloffMode','m_Mute')}
        else: selected={k:v for k,v in data.items() if not k.startswith('m_')}
        for field,value in flatten(selected):
            info=info_for(field,source)
            typ=typename(value,info,field)
            hint=info.get('hint','')
            # Strings are read even when empty; internal IDs and audio cue IDs
            # remain listed but are not treated as safe gameplay edits.
            if typ=='ObjectReference':
                gid=value.get('guid',''); fid=value.get('fileID',0)
                assetref=guid_paths.get(gid,'')
                is_audio=assetref.lower().endswith(('.wav','.mp3','.ogg','.aiff','.aif','.flac'))
                if not is_audio and not (fid==0 and ('clip' in field.lower() or kind==82)): continue
                value=f'asset:{gid}:{fid}' if gid and fid else 'null'
                hint=(hint+' '+assetref).strip()
            if typ=='String': value='' if value is None else str(value)
            if typ=='Boolean': value='true' if value else 'false'
            if not isinstance(value,(str,int,float)): continue
            category=classify(component,field,typ)
            if component=='Transform': hint='本地坐标/缩放；父级变换会影响世界坐标。'+hint
            if component=='RectTransform': hint='UI布局；AnchoredPosition/SizeDelta受锚点、Pivot与Canvas缩放影响。'+hint
            if field=='m_LocalEulerAnglesHint' or field.startswith('m_LocalEulerAnglesHint.'):
                hint='Euler角导入应写Transform.localEulerAngles，不能只改提示缓存。'+hint
            if re.search(r'(^|\.)(_?id|_?scenePath|_?sceneName|_?horizontalAxis|_?verticalAxis)$',field,re.I): hint='标识/路由，需程序复核，不建议策划改名。'+hint
            sourcepath=source.get('path',f'UnityEngine.{component}')
            if component=='SaveIdentity' or re.search(r'(^|\.)_?id$',field,re.I): hint='【只读，程序管理】'+hint
            rows.append(dict(zip(headers,[category,friendly(field),value,value,unit_for(component,field,typ),hint,rel(asset),str(oid),labelpath,component,field,typ,info.get('min',''),info.get('max',''),sourcepath])))
            counts[category]+=1

# Scene instance overrides are kept separately: prefab source defaults must not
# be presented as an overridden scene instance's effective current value.
(OUT/'prefab-overrides.json').write_text(json.dumps(overrides,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'source-index.json').write_text(json.dumps(source_index,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'scene-index.json').write_text(json.dumps(scene_index,ensure_ascii=False,indent=2),encoding='utf-8')
(OUT/'config-data.json').write_text(json.dumps({'headers':headers,'rows':rows,'counts':dict(counts),'assets':[rel(a) for a in asset_paths],'omissions':omissions},ensure_ascii=False,indent=2),encoding='utf-8')
fixed=[]
for p in SCRIPTS:
    if 'Editor' in p.parts: continue
    text=p.read_text(encoding='utf-8-sig')
    for lineno,line in enumerate(text.splitlines(),1):
        if '//' in line: line=line.split('//',1)[0]
        if any(word in line for word in ('Debug.Log','Tooltip(','Header(','CreateAssetMenu','namespace ')): continue
        for m in re.finditer(r'"((?:[^"\\]|\\.)*)"',line):
            value=m.group(1)
            if re.search(r'[\u4e00-\u9fff]',value):
                fixed.append({'source':rel(p),'line':lineno,'text':value,'status':'源码字符串审查清单；可能为序列化默认/错误提示/运行时固定文案，非可直接导入字段'})
(OUT/'source-text-review.json').write_text(json.dumps(fixed,ensure_ascii=False,indent=2),encoding='utf-8')
with (OUT/'game-config.csv').open('w',encoding='utf-8-sig',newline='') as f:
    writer=csv.DictWriter(f,fieldnames=headers);writer.writeheader();writer.writerows(rows)

doc=['# 工程脚本与场景索引','', '本索引由 `Tools/Documentation/build_project_index.py` 静态读取生成。脚本索引为语法扫描，不替代 C# 编译器；场景表表示 YAML 中直接序列化的自有组件。Prefab 继承/覆盖需在 Unity 中重新导出配置确认最终有效值。','',f'自有 C# 文件：{len(source_index)}；总行数：{sum(i["lines"] for i in source_index)}。','', '## 脚本目录','', '| 文件 | 行数 | 类型 | 类/结构/枚举/接口 | 生命周期/方法入口 |','|---|---:|---|---|---|']
for i in source_index:
    cs=', '.join(c[0] for c in i['classes'])
    entry=', '.join(i['methods'])
    doc.append(f'| [{i["path"]}](../{i["path"]}) | {i["lines"]} | {"Editor" if i["editor"] else "运行时"} | {cs} | {entry} |')
doc+=['','## 构建场景中的直接组件','', '| 场景 | 组件 | 序列化数量 |','|---|---|---:|']
for (asset,component),n in sorted(collections.Counter((s['asset'],s['component']) for s in scene_index if s['asset'].endswith('.unity')).items()): doc.append(f'| {asset} | {component} | {n} |')
doc+=['','## 实际对象路径','', '| 资源 | 对象路径 | 组件 | local fileID | enabled |','|---|---|---|---|---:|']
for s in scene_index: doc.append(f'| {s["asset"]} | {s["object"].replace("|","/")} | [{s["component"]}](../{s["source"]}) | `{s["id"]}` | {s["enabled"]} |')
(DOCS/'Project-Source-Index.md').write_text('\n'.join(doc)+'\n',encoding='utf-8')
print(json.dumps({'scriptFiles':len(source_index),'runtimeFiles':sum(not i['editor'] for i in source_index),'rows':len(rows),'counts':counts,'assets':len(asset_paths),'componentInstances':len(scene_index),'prefabOverrides':len(overrides),'parseOmissions':omissions},ensure_ascii=False))
