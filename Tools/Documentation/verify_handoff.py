"""Read-only cross-checks for the delivered documentation and workbook."""
from pathlib import Path
import collections,csv,json,re,struct,zipfile,xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
errors=[]
docs=[ROOT/'README.md',*(ROOT/'Docs').glob('Architecture-*.md'),ROOT/'Docs/DesignerConfig.md',ROOT/'Docs/Project-Source-Index.md',ROOT/'Docs/Diagrams/README.md']
links=0
for doc in docs:
    text=doc.read_text(encoding='utf-8-sig')
    for target in re.findall(r'\[[^\]]*\]\(([^)]+)\)',text):
        target=target.split('#')[0]
        if not target or re.match(r'\w+://|mailto:',target): continue
        links+=1
        if not (doc.parent/target).exists(): errors.append(f'Missing link {doc.name}: {target}')

diagrams=json.loads((ROOT/'Docs/Diagrams/diagram-manifest.json').read_text(encoding='utf-8-sig'))
if isinstance(diagrams,dict): diagrams=diagrams.get('diagrams',diagrams.get('results',[]))
blocks=[]
for doc in docs:
    if doc.name=='README.md' and doc.parent.name=='Diagrams': continue
    for m in re.finditer(r'```mermaid\s*\n(.*?)```',doc.read_text(encoding='utf-8-sig'),re.S):
        blocks.append(m.group(1).strip())
sources=[p.read_text(encoding='utf-8-sig').strip() for p in (ROOT/'Docs/Diagrams').glob('*.mmd')]
if collections.Counter(blocks)!=collections.Counter(sources): errors.append('Exported Mermaid differs from documentation')

data=json.loads((ROOT/'DesignerConfig/config-data.json').read_text(encoding='utf-8'))
headers=data['headers']; expected={(r['AssetPath'],r['ObjectId'],r['Property']):r for r in data['rows']}
if len(expected)!=len(data['rows']): errors.append('Duplicate configuration keys')
book=ROOT/'outputs/designer-handoff-20261022/Game-Designer-Config.xlsx'
ns={'s':'http://schemas.openxmlformats.org/spreadsheetml/2006/main'}
def f32(value): return struct.pack('!f',float(value))
actual={}; long_ids=0; cr_cells=0
with zipfile.ZipFile(book) as z:
    strings=[]
    if 'xl/sharedStrings.xml' in z.namelist():
        strings=[''.join(si.itertext()) for si in ET.fromstring(z.read('xl/sharedStrings.xml')).findall('s:si',ns)]
    for name in z.namelist():
        if not re.fullmatch(r'xl/worksheets/sheet\d+.xml',name): continue
        table=ET.fromstring(z.read(name)); values=[]; types=[]
        for row in table.findall('s:sheetData/s:row',ns):
            cells={}; rowtypes={}
            for c in row.findall('s:c',ns):
                letters=re.match('[A-Z]+',c.attrib['r']).group(); index=0
                for ch in letters: index=index*26+ord(ch)-64
                typ=c.attrib.get('t','n'); value=c.findtext('s:v',default='',namespaces=ns)
                if typ=='s': value=strings[int(value)]
                elif typ=='inlineStr': value=''.join(c.find('s:is',ns).itertext())
                cells[index-1]=value; rowtypes[index-1]=typ
                if c.find('s:f',ns) is not None: cells[index-1]='<FORMULA>'
            values.append([cells.get(i,'') for i in range(15)]);types.append(rowtypes)
        if not values or values[0]!=headers: continue
        for v,t in zip(values[1:],types[1:]):
            if not any(v): continue
            r=dict(zip(headers,v));key=(r['AssetPath'],r['ObjectId'],r['Property'])
            if key in actual: errors.append(f'Duplicate workbook key: {key}')
            actual[key]=r
            if t.get(7) not in ('str','s','inlineStr'): errors.append(f'ObjectId not text: {key}')
            long_ids+=len(r['ObjectId'])>15
            for h in headers:
                if key not in expected: continue
                left=r[h];right=expected[key][h]
                if h in ('NewValue','CurrentValue') and r['Type']=='Float':
                    same=f32(left)==f32(right)
                elif h in ('NewValue','CurrentValue') and r['Type'] in ('Integer','Enum'):
                    same=int(left)==int(right)
                else: same=str(left)==str(right)
                if not same: errors.append(f'Workbook mismatch: {key} / {h}')
                if h in ('NewValue','CurrentValue') and '\r' in str(left): cr_cells+=1
if set(actual)!=set(expected): errors.append('Workbook key coverage differs from canonical configuration')
result={'passed':not errors,'documentationLinksChecked':links,'diagramSources':len(blocks),'configRows':len(actual),
        'longTextObjectIds':long_ids,'preservedCarriageReturnCells':cr_cells,'errors':errors}
(ROOT/'Tools/Documentation/HandoffValidation.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
if errors: raise SystemExit(1)
