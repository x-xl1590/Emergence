"""Export nine unchanged native panels from the two supplied PSD composites.

Two original speech bubbles cross panel dividers. Only their native outline/interior
is copied to an opaque overhang on the right panel; other overhang pixels are clear.
Three neighboring left panels overlap eight native pixels to cover mipmap seams.
Every overlap copies the same opaque source pixels, preserving exact page rebuilds.
This script writes only --out; source PSDs are opened read-only and hashes rechecked.
"""
from pathlib import Path
import argparse, sys, json, hashlib
from PIL import Image, ImageDraw, ImageFilter, ImageChops
from collections import deque
import numpy as np

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--source',type=Path,default=Path(__file__).resolve().parent/'Sources')
parser.add_argument('--out',type=Path,default=Path(__file__).resolve().parent)
parser.add_argument('--deps',type=Path,default=Path(r'C:/Users/hecai65647/Desktop/5人聚光灯/output/GoodEndingCG_20261018/deps'))
args=parser.parse_args()
sys.path.append(str(args.deps))
from psd_tools import PSDImage
OUT=args.out.resolve();(OUT/'UnityPanels').mkdir(parents=True,exist_ok=True)
(OUT/'Verification').mkdir(exist_ok=True)
PAGES=[(14,'P01_RainEnd',12,[
 ('01_WideRain',[0,0,2101,2040],0),
 ('03_RainPortrait',[1348,2040,2101,3162],4),
 ('02_SeeFactory',[0,2040,1348,3162],7.5)],
 {'panel':'03_RainPortrait','crop':[1288,2148,1482,2424],'layer_index':2}),
 (15,'P02_FactoryEntry',19,[
 ('01_Call',[1222,0,2101,1164],0),
 ('02_Echo',[0,0,1222,808],3.5),
 ('03_Drips',[0,808,1222,1164],6.5),
 ('04_NoReply',[0,1164,2101,2050],9),
 ('06_GoInside',[719,2050,2101,3162],13.5),
 ('05_Sigh',[0,2050,719,3162],15.5)],
 {'panel':'01_Call','crop':[1192,257,1538,818],'layer_index':8})]
OPAQUE_RIGHT_OVERLAP={
 'P01_RainEnd_02_SeeFactory':8,
 'P02_FactoryEntry_02_Echo':8,
 'P02_FactoryEntry_03_Drips':8,
}

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def native_bubble_mask(psd,spec):
    layer=psd[spec['layer_index']]
    full=Image.new('RGBA',psd.size)
    full.paste(layer.topil().convert('RGBA'),(layer.left,layer.top))
    outline=full.crop(spec['crop']).getchannel('A')
    # The one-pixel dilation closes small antialias gaps in the selection only.
    # Output color pixels always come from the original opaque merged page.
    binary=outline.point(lambda p:255 if p else 0).filter(ImageFilter.MaxFilter(3))
    wall=np.asarray(binary)>0;outside=np.zeros(wall.shape,bool);q=deque();h,w=wall.shape
    for x in range(w):
        for y in (0,h-1):
            if not wall[y,x] and not outside[y,x]:outside[y,x]=True;q.append((x,y))
    for y in range(h):
        for x in (0,w-1):
            if not wall[y,x] and not outside[y,x]:outside[y,x]=True;q.append((x,y))
    while q:
        x,y=q.popleft()
        for nx,ny in [(x-1,y),(x+1,y),(x,y-1),(x,y+1)]:
            if 0<=nx<w and 0<=ny<h and not wall[ny,nx] and not outside[ny,nx]:
                outside[ny,nx]=True;q.append((nx,ny))
    assert np.count_nonzero(~outside)>.3*w*h,'Original bubble contour did not enclose its interior.'
    mask=Image.new('L',psd.size)
    mask.paste(Image.fromarray((~outside).astype('uint8')*255),tuple(spec['crop'][:2]))
    return mask

manifest={'version':5,'source_canvas':[2101,3162],
 'box_convention':'[left,top,right,bottom), original PSD pixels, top-left origin',
 'reading_order':'each row right to left, then downward',
 'art_policy':'New supplied PSD embedded composites unchanged. Preserve all native lettering, speech bubbles, linework and additions. Nine original reveal times. Native bubble overhang masks extend two right panels; three adjacent opaque left panels overlap eight source pixels to cover filtering seams. No AI or repainting.',
 'runtime_notes':['Set sequence _pageSize to (2101,3162).','Panel.Bounds = Rect(box[0],box[1],box[2]-box[0],box[3]-box[1]).','Keep current nine-panel order, fade, total duration and lifecycle.','P01 portrait and P02 call PNGs contain transparent left extensions; retain input alpha and Clamp. Current smooth import uses Trilinear with mipmaps and maxTextureSize 4096 on every platform.','P01 SeeFactory, P02 Echo and P02 Drips contain eight extra opaque source pixels on the right. Use their expanded Bounds to cover neighboring mipmap alpha seams.'],
 'pages':[]}
for page_no,(n,key,seconds,regions,bubble) in enumerate(PAGES,1):
    src=args.source/(key+'_20261018.psd');digest=sha(src)
    source=Image.open(src).convert('RGBA');assert source.size==(2101,3162)
    psd=PSDImage.open(src);mask=native_bubble_mask(psd,bubble)
    source.save(OUT/'Verification'/(key+'_SourceComposite.png'))
    mask.save(OUT/'Verification'/(key+'_BubbleMask.png'))
    rebuild=Image.new('RGBA',source.size);early=Image.new('RGBA',source.size,(28,31,36,255));panels=[]
    for title,rect,time in regions:
        name=key+'_'+title;overlap=OPAQUE_RIGHT_OVERLAP.get(name,0)
        actual=list(rect);actual[2]=min(source.width,actual[2]+overlap)
        if title==bubble['panel']:
            actual[0]=min(rect[0],bubble['crop'][0]);part=source.crop(actual)
            alpha=Image.new('L',part.size)
            ImageDraw.Draw(alpha).rectangle((rect[0]-actual[0],0,part.width-1,part.height-1),fill=255)
            part.putalpha(ImageChops.lighter(alpha,mask.crop(actual)))
        else:part=source.crop(actual)
        if overlap:assert part.getchannel('A').getextrema()==(255,255)
        path=OUT/'UnityPanels'/(name+'.png');part.save(path,optimize=True)
        rebuild.alpha_composite(part,tuple(actual[:2]))
        if title==bubble['panel']:early.alpha_composite(part,tuple(actual[:2]))
        panels.append({'name':name,'page':page_no,'box':actual,'normal_grid_box':rect,
            'unity_bounds':{'x':actual[0],'y':actual[1],'width':actual[2]-actual[0],'height':actual[3]-actual[1]},
            'reveal_seconds':time,'runtime_file':'UnityPanels/'+path.name,
            'runtime_dimensions':list(part.size),'runtime_sha256':sha(path),
            'has_transparent_bubble_overhang':title==bubble['panel'],
            'opaque_right_overlap_pixels':overlap})
    delta=np.asarray(rebuild).astype('int16')-np.asarray(source).astype('int16')
    assert not np.any(delta),'Completed panel stack must reproduce source exactly.'
    rebuild.save(OUT/'Verification'/(key+'_Reconstructed.png'))
    early.thumbnail((1051,1581));early.save(OUT/'Verification'/(key+'_EarlyBubbleVisible.png'))
    assert sha(src)==digest,'Source changed during read-only export.'
    manifest['pages'].append({'page':page_no,'name':key,'source':str(src),'source_sha256':digest,
        'canvas':list(source.size),'seconds':seconds,'panels':panels,'bubble_source':bubble,
        'decoded_RGBA_reconstruction_exact':True,'max_pixel_difference':int(np.abs(delta).max()),
        'source_unchanged':True})
(OUT/'panels.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'out':str(OUT),'panels':9,'exact_reconstruction':True,'max_pixel_difference':0,
    'png_bytes':sum(p.stat().st_size for p in (OUT/'UnityPanels').glob('*.png'))}))
