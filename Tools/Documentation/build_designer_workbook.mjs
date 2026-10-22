import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';

// ARTIFACT_WORK_DIR contains a node_modules junction to the bundled runtime.
const runtimeRequire=createRequire(path.join(process.env.ARTIFACT_WORK_DIR,'bootstrap.cjs'));
const {Workbook,SpreadsheetFile}=await import(pathToFileURL(runtimeRequire.resolve('@oai/artifact-tool')).href);
const root=process.cwd();
const data=JSON.parse(await fs.readFile(path.join(root,'DesignerConfig/config-data.json'),'utf8'));
const overrideData=JSON.parse(await fs.readFile(path.join(root,'DesignerConfig/prefab-overrides.json'),'utf8'));
const textReview=JSON.parse(await fs.readFile(path.join(root,'DesignerConfig/source-text-review.json'),'utf8'));
const out=path.join(root,'outputs/designer-handoff-20261022');
await fs.mkdir(out,{recursive:true});
const wb=Workbook.create();
const overview=wb.worksheets.add('使用说明');
const colors={ink:'#243247',header:'#29384C',input:'#FFF2CC',gray:'#E9EDF2',accent:'#526889'};
const categories=['数值与规则','字幕与文本','音效','音乐','坐标与尺寸'];
const sheets={};
for(const name of categories) sheets[name]=wb.worksheets.add(name);
const ov=wb.worksheets.add('预制体覆盖记录');
const sr=wb.worksheets.add('源码文案审查');
const glossary=[
 ['Category','类别','按数值、字幕、音效、音乐和坐标分组'],
 ['Label','参数名称','中文常用名或保留的准确字段名'],
 ['NewValue','新值（可编辑）','只改这一列；空字符串可以表示删空字幕'],
 ['CurrentValue','导出原值','保持不变，Unity导入时用于防止覆盖后续修改'],
 ['Unit','单位','无明确单位的字段以Hint和源码为准'],
 ['Hint','说明','包含Tooltip、空间语义、音频素材路径及只读提示'],
 ['AssetPath','目标资源','相对工程根的场景、Prefab或SO路径'],
 ['ObjectId','目标组件fileID','文本标识，保持全部数字精度，不可改成科学计数'],
 ['ObjectPath','对象层级','用于人工定位；不作为唯一主键'],
 ['Component','组件','实际组件或ScriptableObject类型'],
 ['Property','序列化属性','数组使用Array.data[i]；不可改名或增删索引'],
 ['Type','值类型','由Unity实际SerializedProperty再次核验'],
 ['Min / Max','属性约束','源代码Min/Range提示；不能靠改表绕过导入校验'],
 ['Source','源码位置','实现该属性的源码，便于程序审阅'],
];
const instructions=[
 ['感知 / Perception 策划配置表','','','','',''],
 ['2026-10-22 FX工程配置快照','','','','',''],
 ['操作','1. 只改分类表黄色NewValue列；CurrentValue和定位列保持原样。','','','',''],
 ['操作','2. Unity菜单打开策划配置工具，选择本xlsx（或UTF-8 CSV），先预览/校验再应用。','','','',''],
 ['操作','3. 同一批任何错误先解决；应用前检查对象路径、数值单位和音频素材。','','','',''],
 ['来源',`${data.assets.length}个场景/Prefab/自有SO资源；${data.sourceMode==='unity'?'Unity实际序列化属性导出':'静态YAML提取'}。`,'','','',''],
 ['覆盖',data.sourceMode==='unity'?'包含场景实例有效值；同源多实例用完整global标识定位；临时生成对象不作为可写配置。':'本表列直接序列化配置；预制体实例覆盖另列，需Unity导出有效值。','','','',''],
 ['边界','源码固定规则、非序列化文案、对象接线、数组结构增删不由该表直接改写。','','','',''],
 ['音频','替换素材用asset:GUID:fileID；先在Unity导入素材并从导出表复制准确引用。','','','',''],
 ['坐标','Transform为本地坐标；RectTransform为UI锚点空间；旋转角须走工具写localEulerAngles。','','','',''],
 ['身份','SaveIdentity、音频ID/路径等标识由程序管理；带只读提示的行不应修改。','','','',''],
 ['版本','原游戏有历史合并状态；本配置快照不代表工程已完成通关/平台构建验收。','','','',''],
 ['类别','参数条数','编辑入口','','',''],
 ...categories.map(name=>[name,data.rows.filter(r=>r.Category===name).length,name+'工作表 / NewValue','','','']),
 ['合计',data.rows.length,data.sourceMode==='unity'?'Unity导出的现有可编辑配置叶子':'仅直接序列化参数；完整有效对象表由Unity导出','','',''],
 ['','','','','',''],
 ['列名','中文含义','如何使用','','',''],
 ...glossary.map(row=>[...row,'','','']),
];
overview.getRange(`A1:F${instructions.length}`).values=instructions;
overview.showGridLines=false;
overview.getRange(`A1:F${instructions.length}`).format.font={name:'Arial',size:11,color:colors.ink};
overview.getRange('A1').format.font={name:'Arial',size:16,bold:true,color:colors.ink};
overview.getRange('A2').format.font={name:'Arial',size:11,italic:true,color:colors.accent};
overview.getRange('A:A').format.columnWidth=22;
overview.getRange('B:B').format.columnWidth=37;
overview.getRange('C:C').format.columnWidth=96;
overview.getRange('D:F').format.columnWidth=4;
overview.getRange(`A3:C12`).format.rowHeight=36;
overview.getRange('B3:F12').merge(true);
overview.getRange('B3:F12').format.wrapText=true;
overview.getRange('A13:C13').format={fill:colors.header,font:{name:'Arial',size:11,bold:true,color:'#FFFFFF'}};
const glossaryHeader=21;
overview.getRange(`A${glossaryHeader}:C${glossaryHeader}`).format={fill:colors.header,font:{name:'Arial',size:11,bold:true,color:'#FFFFFF'}};
overview.getRange(`A${glossaryHeader+1}:C${instructions.length}`).format.rowHeight=28;
overview.getRange(`C${glossaryHeader+1}:C${instructions.length}`).format.wrapText=true;

function cellValue(row,key){
 const value=row[key];
 if(['ObjectId','AssetPath','ObjectPath','Property','Source','Type'].includes(key)) return String(value??'');
 return value??'';
}
for(let k=0;k<categories.length;k++){
 const name=categories[k],sheet=sheets[name], rows=data.rows.filter(r=>r.Category===name);
 const matrix=[data.headers,...rows.map(r=>data.headers.map(h=>cellValue(r,h)))];
 sheet.getRange(`A1:O${matrix.length}`).values=matrix;
 sheet.showGridLines=false;
 sheet.freezePanes.freezeRows(1);sheet.freezePanes.freezeColumns(2);
 const range=sheet.getRange(`A1:O${matrix.length}`);
 range.format.font={name:'Arial',size:11,color:colors.ink};
 range.format.rowHeight=26;
 range.format.verticalAlignment='center';
 const widths=[16,32,46,46,27,72,46,26,70,30,47,20,14,14,66];
 widths.forEach((width,j)=>sheet.getRangeByIndexes(0,j,matrix.length,1).format.columnWidth=width);
 sheet.getRange(`C2:C${matrix.length}`).format.fill=colors.input;
 sheet.getRange(`D2:D${matrix.length}`).format.fill=colors.gray;
 sheet.getRange(`H2:H${matrix.length}`).setNumberFormat('@');
 sheet.getRange(`C2:D${matrix.length}`).setNumberFormat('0.######');
 sheet.getRange(`C2:F${matrix.length}`).format.wrapText=true;
 sheet.getRange('A1:O1').format={fill:colors.header,font:{name:'Arial',size:11,bold:true,color:'#FFFFFF'},rowHeight:30};
 sheet.tables.add(`A1:O${matrix.length}`,true,`Config${k+1}`);
 // Separate fill survives Excel table filters and makes the edit column clear.
 sheet.getRange(`C2:C${matrix.length}`).format.fill=colors.input;
 for(let i=0;i<rows.length;i++){
   if(rows[i].Type==='String' || String(rows[i].Hint).length>80 || String(rows[i].CurrentValue).length>60){
     const lines=Math.max(Math.ceil(String(rows[i].CurrentValue).length/42),Math.ceil(String(rows[i].Hint).length/66),2);
     sheet.getRangeByIndexes(i+1,0,1,15).format.rowHeight=Math.min(180,20*lines);
   }
 }
 sheet.getRange(`C2:C${matrix.length}`).conditionalFormats.addCustom('C2<>D2',{fill:'#FFF2CC',font:{bold:true,color:'#9C4C00'}});
 console.log(`${name}: ${rows.length}`);
}

const overrideRows=[['AssetPath','InstanceId','TargetGuid','TargetFileId','Property','OverrideValue','Reference'],
 ...overrideData.map(r=>[r.asset,String(r.instanceId),String(r.target?.guid??''),String(r.target?.fileID??''),r.propertyPath??'',String(r.value??''),JSON.stringify(r.objectReference??{})])];
ov.getRange(`A1:G${overrideRows.length}`).values=overrideRows;
const sourceRows=[['Source','Line','Text','Status'],...textReview.map(r=>[r.source,r.line,r.text,r.status])];
sr.getRange(`A1:D${sourceRows.length}`).values=sourceRows;
for(const [sheet,cols,n] of [[ov,7,overrideRows.length],[sr,4,sourceRows.length]]){
 sheet.showGridLines=false;sheet.freezePanes.freezeRows(1);
 sheet.getRangeByIndexes(0,0,n,cols).format.font={name:'Arial',size:11,color:colors.ink};
 sheet.getRangeByIndexes(0,0,1,cols).format={fill:colors.header,font:{name:'Arial',size:11,bold:true,color:'#FFFFFF'}};
 sheet.getRangeByIndexes(0,0,n,cols).format.rowHeight=32;
 sheet.getRangeByIndexes(0,0,n,cols).format.columnWidth=36;
 sheet.tables.add(`A1:${String.fromCharCode(64+cols)}${n}`,true,sheet===ov?'PrefabOverrides':'SourceTextReview');
}
sr.getRange('A:A').format.columnWidth=66;sr.getRange('B:B').format.columnWidth=10;
sr.getRange('C:C').format.columnWidth=100;sr.getRange('D:D').format.columnWidth=90;
sr.getRange(`C2:C${sourceRows.length}`).format.wrapText=true;
ov.getRange('A:A').format.columnWidth=57;ov.getRange('E:E').format.columnWidth=58;
ov.getRange('F:F').format.columnWidth=65;ov.getRange('G:G').format.columnWidth=55;

wb.recalculate();
console.log((await wb.inspect({kind:'table',range:'数值与规则!A1:F6',include:'values',tableMaxRows:6,tableMaxCols:6,maxChars:2500})).ndjson);
for(const name of ['使用说明',...categories,'预制体覆盖记录','源码文案审查']){
 const lastCol=name==='使用说明'?'F':name==='源码文案审查'?'D':name==='预制体覆盖记录'?'E':'F';
 const end=name==='使用说明'?19:5;
 const image=await wb.render({sheetName:name,range:`A1:${lastCol}${end}`,scale:1,format:'png'});
 await fs.writeFile(path.join(out,`preview-${name}.png`),new Uint8Array(await image.arrayBuffer()));
}
const book=await SpreadsheetFile.exportXlsx(wb);
await book.save(path.join(out,'Game-Designer-Config.xlsx'));
console.log(JSON.stringify({output:path.join(out,'Game-Designer-Config.xlsx'),rows:data.rows.length,sheets:8}));
