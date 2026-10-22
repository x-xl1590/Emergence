"""可选：从本机字体重新提取两个字。默认生成流程使用已有JSON，不需要fontTools。"""
import argparse
import json
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.boundsPen import BoundsPen

parser = argparse.ArgumentParser()
parser.add_argument('--font', required=True)
parser.add_argument('--weight', type=float, default=530)
parser.add_argument('--output', type=Path, default=Path(__file__).with_name('glyphs-serif.json'))
args = parser.parse_args()
font = TTFont(args.font)
glyph_set = font.getGlyphSet(location={'wght': args.weight} if 'fvar' in font else None)
glyphs = {}
for char in '星野':
    name = font.getBestCmap().get(ord(char))
    if not name:
        raise ValueError(f'字体缺少“{char}”')
    svg, bounds = SVGPathPen(glyph_set), BoundsPen(glyph_set)
    glyph_set[name].draw(svg)
    glyph_set[name].draw(bounds)
    glyphs[char] = {'path': svg.getCommands(), 'bounds': bounds.bounds}
args.output.write_text(json.dumps({'text': '星野', 'font': Path(args.font).stem,
    'weight': args.weight, 'unitsPerEm': font['head'].unitsPerEm, 'glyphs': glyphs},
    ensure_ascii=False, indent=2), encoding='utf-8')
