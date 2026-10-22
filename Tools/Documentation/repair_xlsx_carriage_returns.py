"""Preserve CR characters normalized by the workbook export engine.

Only the already-authored C/D text cells are corrected in the exported OpenXML.
Numeric XML character references preserve CR through standard XML parsers. This
does not author a workbook or change any styles, formulas, structure or values.
"""
from pathlib import Path
import json, zipfile, re, html

ROOT=Path(__file__).resolve().parents[2]
data=json.loads((ROOT/'DesignerConfig/config-data.json').read_text(encoding='utf-8'))
book=ROOT/'outputs/designer-handoff-20261022/Game-Designer-Config.xlsx'
categories=['数值与规则','字幕与文本','音效','音乐','坐标与尺寸']
patches={}
for sheet_index,category in enumerate(categories,2):
    sheet_rows=[r for r in data['rows'] if r['Category']==category]
    targets={}
    for row_index,row in enumerate(sheet_rows,2):
        for col,key in [('C','NewValue'),('D','CurrentValue')]:
            value=row[key]
            if isinstance(value,str) and '\r' in value:
                escaped=html.escape(value,quote=False).replace('\r','&#13;')
                targets[f'{col}{row_index}']=escaped
    if targets: patches[f'xl/worksheets/sheet{sheet_index}.xml']=targets
temporary=book.with_suffix('.repair.xlsx')
count=0
with zipfile.ZipFile(book) as source,zipfile.ZipFile(temporary,'w',zipfile.ZIP_DEFLATED) as target:
    for info in source.infolist():
        payload=source.read(info.filename)
        if info.filename in patches:
            text=payload.decode('utf-8')
            for address,value in patches[info.filename].items():
                pattern=rf'<(?P<prefix>\w+:)?c\b(?P<attrs>[^>]*\br="{address}"[^>]*)>.*?</(?P=prefix)c>'
                def replace(match):
                    prefix=match.group('prefix') or ''
                    attrs=re.sub(r'\s+t="[^"]*"','',match.group('attrs'))
                    return f'<{prefix}c{attrs} t="inlineStr"><{prefix}is><{prefix}t xml:space="preserve">{value}</{prefix}t></{prefix}is></{prefix}c>'
                text,n=re.subn(pattern,replace,text,count=1,flags=re.S)
                if n!=1: raise RuntimeError(f'Missing exported text cell {info.filename}!{address}')
                count+=1
            payload=text.encode('utf-8')
        target.writestr(info,payload)
temporary.replace(book)
print(json.dumps({'preservedCarriageReturnCells':count,'file':str(book)},ensure_ascii=False))
