from pathlib import Path
from PIL import Image,ImageChops
import json,hashlib,zipfile
ROOT=Path(__file__).parent
SOURCES=[Path(r'C:\Users\HECAI6~1\AppData\Local\Temp\codex-clipboard-fc3d3f97-c5af-4243-8d7b-9bc7083a433e.jpg'),Path(r'C:\Users\HECAI6~1\AppData\Local\Temp\codex-clipboard-3e384453-e50c-4b76-9c35-ad54455ba524.jpg')]
PAGES=[('P01_RainEnd',12,[('01_WideRain',[0,0,1079,1046],0),('03_RainPortrait',[693,1046,1079,1625],4),('02_SeeFactory',[0,1046,693,1625],7.5)]),
 ('P02_FactoryEntry',19,[('01_Call',[630,0,1079,598],0),('02_Echo',[0,0,630,415],3.5),('03_Drips',[0,415,630,598],6.5),('04_NoReply',[0,598,1079,1056],9),('06_GoInside',[372,1056,1079,1625],13.5),('05_Sigh',[0,1056,372,1625],15.5)])]
def sha(b):return hashlib.sha256(b).hexdigest()
manifest={'version':3,'source_canvas':[1079,1625],'reading_order':'each row right to left, then downward','art_policy':'Use latest two user JPEGs unchanged, baked original lettering and bubbles; panel fade only. No AI, repaint, separate lettering or new bubbles.','pages':[]}
(ROOT/'UnityPanels').mkdir(parents=True,exist_ok=True);(ROOT/'OriginalPages').mkdir(exist_ok=True)
for page,(key,seconds,regions),source in zip([1,2],PAGES,SOURCES):
    data=source.read_bytes();im=Image.open(source).convert('RGB');assert im.size==(1079,1625)
    original=ROOT/'OriginalPages'/(key+'.jpg');original.write_bytes(data)
    restored=Image.new('RGB',im.size);panels=[]
    for title,box,reveal in regions:
        name=key+'_'+title;path=ROOT/'UnityPanels'/(name+'.png');crop=im.crop(box);crop.save(path,optimize=True)
        restored.paste(crop,tuple(box[:2]));panels.append({'name':name,'page':page,'box':box,'reveal_seconds':reveal,'runtime_file':'UnityPanels/'+name+'.png','runtime_sha256':sha(path.read_bytes()),'runtime_dimensions':list(crop.size)})
    assert ImageChops.difference(restored,im).getbbox() is None
    assert sum((r[1][2]-r[1][0])*(r[1][3]-r[1][1]) for r in regions)==1079*1625
    assert sha(source.read_bytes())==sha(data)
    manifest['pages'].append({'page':page,'name':key,'source':str(source),'source_copy':str(original.relative_to(ROOT)),'source_sha256':sha(data),'seconds':seconds,'panels':panels,'decoded_RGB_reconstruction_exact':True})
(ROOT/'panels.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
with zipfile.ZipFile(ROOT/'第四章_原漫画逐格_右至左.zip','w',zipfile.ZIP_DEFLATED,6) as z:
    for folder in ['UnityPanels','OriginalPages']:
        for p in (ROOT/folder).iterdir():z.write(p,p.relative_to(ROOT))
    z.write(ROOT/'panels.json','panels.json')
print('9 panels reconstruct both latest supplied images exactly; all rows read right to left.')
