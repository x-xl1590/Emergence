"""Export only the original rainy ending art layers. The source PSD is read-only."""
from pathlib import Path
import argparse,hashlib,json,sys
parser=argparse.ArgumentParser()
parser.add_argument('--source',type=Path,required=True,help='Original 雨结束.psd')
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--deps',type=Path,help='Optional psd_tools dependency directory')
args=parser.parse_args()
if args.deps:sys.path.insert(0,str(args.deps))
from PIL import Image
from psd_tools import PSDImage
source_hash=hashlib.sha256(args.source.read_bytes()).hexdigest()
psd=PSDImage.open(args.source);assert psd.size==(2101,3162),'Unexpected original PSD size'
def layer(index):
 native=psd[index];pixels=native.topil();assert pixels is not None
 canvas=Image.new('RGBA',psd.size);canvas.alpha_composite(pixels.convert('RGBA'),(native.left,native.top))
 return canvas.crop((0,0,2101,2040))
far=layer(1);assert psd[1].opacity==147
far.putalpha(far.getchannel('A').point(lambda alpha:round(alpha*147/255)))
near=layer(2)
rain=layer(3)
actor=layer(10);region=(1000,1000,1500,1450);bounds=actor.crop(region).getchannel('A').getbbox();assert bounds
bounds=[bounds[0]+region[0],bounds[1]+region[1],bounds[2]+region[0],bounds[3]+region[1]]
actor=actor.crop(bounds)
args.out.mkdir(parents=True,exist_ok=True)
assets={'BadEnding_FarFactory.png':far,'BadEnding_NearMountain.png':near,'BadEnding_StaticCharacter.png':actor,'BadEnding_BlackRain.png':rain}
for filename,im in assets.items():im.save(args.out/filename,optimize=True)
assert hashlib.sha256(args.source.read_bytes()).hexdigest()==source_hash
manifest={'source_PSD':str(args.source),'source_sha256':source_hash,'canvas':[2101,2040],'character_bounds':bounds,
 'native_layers':{'far':[1],'near':[2],'static_character':[10],'black_rain':[3]},
 'excluded':['typography','panel borders','merged baked rain layers','other panels'],
 'files':{name:hashlib.sha256((args.out/name).read_bytes()).hexdigest() for name in assets},
 'animation':'Day to dusk to night; far/near terrain moves upper-left; stationary original character; original black rain layer scrolls down-right within the composition.'}
(args.out/'layers.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'source_readonly':True,'bounds':bounds,'png_bytes':sum((args.out/name).stat().st_size for name in assets)}))
