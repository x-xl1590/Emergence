"""Turn the editor's authoritative CSV into the five planner workbook sections.

No values/identities are inferred here. Only navigation labels and explanatory
units are enriched using the earlier static source/serialization index.
"""
from pathlib import Path
import collections, csv, json, re, shutil

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'DesignerConfig'
old=json.loads((OUT/'config-data.json').read_text(encoding='utf-8'))
oldrows={(r['AssetPath'],str(r['ObjectId']),r['Property']):r for r in old['rows']}
with (OUT/'game-config-unity.csv').open(encoding='utf-8-sig',newline='') as f:
    reader=csv.DictReader(f); headers=list(reader.fieldnames); raw=list(reader)
rows=[]
for original in raw:
    row=dict(original)
    prior=oldrows.get((row['AssetPath'],row['ObjectId'],row['Property']),{})
    typ=row['Type']; component=row['Component']; field=row['Property']; text=(component+' '+field).lower()
    if component in ('Transform','RectTransform') or any(t in text for t in ('position','offset','bounds','direction','radius','range','rect','size','distance','panels','area','anchor','pivot','scale','angle')):
        category='坐标与尺寸'
    elif component=='MusicLibrary' or any(t in text for t in ('music','bgm','track')): category='音乐'
    elif component=='SfxLibrary' or component=='AudioSource' or typ=='ObjectReference' or any(t in text for t in ('audio','sound','clip','volume','pitch','cue','voice','sfx')): category='音效'
    elif typ=='String': category='字幕与文本'
    else: category='数值与规则'
    row['Category']=category
    if prior.get('Label'): row['Label']=prior['Label']
    if not row['Unit']: row['Unit']=prior.get('Unit','')
    if prior.get('Hint') and not row['Hint']: row['Hint']=prior['Hint']
    if component=='Transform': row['Hint']='本地空间；父级变换影响世界坐标。'+row['Hint']
    if component=='RectTransform': row['Hint']='UI锚点/本地空间；受父级与Canvas缩放影响。'+row['Hint']
    for key in ('NewValue','CurrentValue'):
        # Keep raw strings exactly for text and references, including CR/CRLF.
        if typ=='Float': row[key]=float(row[key])
        elif typ in ('Integer','Enum'): row[key]=int(row[key])
    rows.append(row)

if not (OUT/'game-config-static.csv').exists(): shutil.copyfile(OUT/'game-config.csv',OUT/'game-config-static.csv')
with (OUT/'game-config.csv').open('w',encoding='utf-8-sig',newline='') as f:
    writer=csv.DictWriter(f,fieldnames=headers);writer.writeheader();writer.writerows(rows)
result={'headers':headers,'rows':rows,'counts':dict(collections.Counter(r['Category'] for r in rows)),
        'assets':sorted({r['AssetPath'] for r in rows}),'sourceMode':'unity','omissions':[]}
(OUT/'config-data.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
summary={'rows':len(rows),'counts':result['counts'],'assets':len(result['assets']),
         'globalIdRows':sum(r['ObjectId'].startswith('global:') for r in rows),
         'carriageReturnCells':sum('\r' in r[k] for r in rows for k in ('NewValue','CurrentValue') if isinstance(r[k],str))}
(OUT/'configuration-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(summary,ensure_ascii=False))
