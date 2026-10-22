"""Exact PSD page/panel extraction; no repainting, inversion, or character slicing."""
from pathlib import Path
import argparse,hashlib,json,math,sys,zipfile
from PIL import Image,ImageChops,ImageDraw,ImageFont

parser=argparse.ArgumentParser()
parser.add_argument('--source',type=Path,default=Path(r'C:\Users\hecai65647\Desktop'))
parser.add_argument('--out',type=Path,default=Path(__file__).parent)
parser.add_argument('--deps',type=Path,default=Path(__file__).parent.parent/'GoodEndingCG_20261018/deps')
args=parser.parse_args()
if args.deps.exists():sys.path.insert(0,str(args.deps))
from psd_tools import PSDImage

OUT=args.out;OUT.mkdir(parents=True,exist_ok=True)
FONT=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',22)
PAGES=[
 {'name':'雨结束','key':'P01_RainEnd','seconds':12,'regions':[
     ('01_WideRain', [0,0,2101,2040],0),
     ('02_SeeFactory',[0,2040,1331,3162],4),
     ('03_RainPortrait',[1331,2040,2101,3162],7.5)]},
 {'name':'工厂进入','key':'P02_FactoryEntry','seconds':19,'regions':[
     # Original positions stay fixed. The question precedes its echo in the reveal order.
     ('01_Call',[1228,0,2101,1164],0),
     ('02_Echo',[0,0,1228,808],3.5),
     ('03_Drips',[0,808,1228,1164],6.5),
     ('04_NoReply',[0,1164,2101,2050],9),
     ('05_Sigh',[0,2050,725,3162],13.5),
     ('06_GoInside',[725,2050,2101,3162],15.5)]}
]
manifest={'version':1,'source_canvas':[2101,3162],'runtime_page':[1080,1625],
 'notes':['源PSD只读；所有格子保留原画、原文字、黑白和完整人物，不重绘。','以整格为独立散件，原PSD可见图层另导出透明PNG及原坐标/透明度。','格子区域无重叠、无遗漏，原分辨率重组逐像素等同PSD合并预览。','Unity只导入1080×1625页尺度的9张分格；原尺寸及图层散件留在交付目录，避免包体重复。','第一页左侧逐格，完成后保留；第二页右侧先呼喊、后回声、滴答、无人回应、叹息、进入。'], 'pages':[]}
thumbs=[]
for page_index,page in enumerate(PAGES,1):
    src=args.source/(page['name']+'.psd');original_hash=hashlib.sha256(src.read_bytes()).hexdigest()
    original=Image.open(src).convert('RGB');assert original.size==(2101,3162)
    scaled=original.resize((1080,1625),Image.Resampling.LANCZOS)
    native_dir=OUT/'NativePanels'/page['key'];native_dir.mkdir(parents=True,exist_ok=True)
    runtime_dir=OUT/'UnityPanels';runtime_dir.mkdir(parents=True,exist_ok=True)
    layers_dir=OUT/'NativeLayers'/page['key'];layers_dir.mkdir(parents=True,exist_ok=True)
    raw_rebuild=Image.new('RGB',original.size,'magenta');runtime_rebuild=Image.new('RGB',scaled.size,'magenta')
    coverage=Image.new('L',original.size,0);cover_draw=ImageDraw.Draw(coverage)
    panels=[]
    for title,box,reveal in page['regions']:
        stem=page['key']+'_'+title
        native=original.crop(box);native_file=native_dir/(stem+'.png');native.save(native_file,optimize=True)
        raw_rebuild.paste(native,tuple(box[:2]));cover_draw.rectangle((box[0],box[1],box[2]-1,box[3]-1),fill=255)
        rb=[round(box[0]*1080/2101),round(box[1]*1625/3162),round(box[2]*1080/2101),round(box[3]*1625/3162)]
        runtime=scaled.crop(rb);runtime_file=runtime_dir/(stem+'.png');runtime.save(runtime_file,optimize=True)
        runtime_rebuild.paste(runtime,tuple(rb[:2]))
        panels.append({'name':stem,'page':page_index,'box':box,'runtime_box':rb,'reveal_seconds':reveal,
            'native_file':str(native_file.relative_to(OUT)),'runtime_file':str(runtime_file.relative_to(OUT)),
            'native_sha256':hashlib.sha256(native_file.read_bytes()).hexdigest(),'runtime_sha256':hashlib.sha256(runtime_file.read_bytes()).hexdigest(),
            'runtime_dimensions':list(runtime.size),'original_dimensions':list(native.size)})
        tile=Image.new('RGB',(540,420),'#24282c');small=runtime.copy();small.thumbnail((514,350));tile.paste(small,((540-small.width)//2,35))
        d=ImageDraw.Draw(tile);d.text((10,6),stem,fill='white',font=FONT);d.text((10,388),'出现 '+str(reveal)+'s',fill='white',font=FONT);thumbs.append(tile)
    assert ImageChops.difference(raw_rebuild,original).getbbox() is None
    assert ImageChops.difference(runtime_rebuild,scaled).getbbox() is None
    assert coverage.getextrema()==(255,255)
    assert sum((b[2]-b[0])*(b[3]-b[1]) for _,b,_ in page['regions'])==2101*3162
    original.save(OUT/(page['key']+'_OriginalComposite.png'),optimize=True)
    runtime_rebuild.save(OUT/(page['key']+'_Reconstructed.png'),optimize=True)
    psd=PSDImage.open(src);layers=[]
    for index,layer in enumerate(psd):
        assert not layer.is_group(),'Unexpected grouped layer; inspect before exporting.'
        im=layer.topil();bbox=im.getchannel('A').getbbox() if im is not None and im.mode=='RGBA' else im.getbbox() if im is not None else None
        file=None
        if bbox:
            file=layers_dir/f'Layer_{index:02d}.png';im.crop(bbox).save(file,optimize=True)
        layers.append({'index':index,'name':layer.name,'kind':layer.kind,'visible':layer.visible,'opacity':layer.opacity,
            'blend_mode':str(layer.blend_mode),'psd_bbox':list(layer.bbox),'local_alpha_bbox':list(bbox) if bbox else None,
            'file':str(file.relative_to(OUT)) if file else None,'empty':bbox is None,'mask':layer.has_mask(),'clipping':layer.clipping})
    assert hashlib.sha256(src.read_bytes()).hexdigest()==original_hash
    manifest['pages'].append({'page':page_index,'name':page['name'],'source':str(src),'source_sha256':original_hash,
        'canvas':list(original.size),'seconds':page['seconds'],'panels':panels,'native_layers':layers,
        'native_reconstruction_exact':True,'runtime_reconstruction_exact':True,'coverage':'100%, non-overlapping'})
sheet=Image.new('RGB',(1620,math.ceil(len(thumbs)/3)*420),'#24282c')
for i,tile in enumerate(thumbs):sheet.paste(tile,((i%3)*540,(i//3)*420))
sheet.save(OUT/'PanelsContactSheet.png')
(OUT/'panels.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
with zipfile.ZipFile(OUT/'第四章漫画_分格与原图层.zip','w',zipfile.ZIP_DEFLATED,6) as archive:
    for folder in ['NativePanels','NativeLayers','UnityPanels']:
        for file in (OUT/folder).rglob('*.png'):archive.write(file,file.relative_to(OUT))
    archive.write(OUT/'panels.json','panels.json');archive.write(OUT/'PanelsContactSheet.png','PanelsContactSheet.png')
print(json.dumps({'panels':sum(len(p['panels']) for p in manifest['pages']),'native_layers':sum(len(p['native_layers']) for p in manifest['pages']),
    'runtime_png_bytes':sum(p.stat().st_size for p in (OUT/'UnityPanels').glob('*.png')),'zip_bytes':(OUT/'第四章漫画_分格与原图层.zip').stat().st_size,'exact_reconstruction':True},ensure_ascii=False))
