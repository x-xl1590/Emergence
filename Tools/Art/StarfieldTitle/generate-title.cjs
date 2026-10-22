/* 程序化“星野”章节艺术字。字形已经转成路径，无需本机安装字体。
 * npm install sharp
 * node generate-title.cjs [output-directory]
 * 可改下面的palette、strokes、星轨路径；所有PNG保留真实透明通道。
 */
const fs = require('fs');
const path = require('path');
const sharp = require('sharp');
const serif = process.env.STAR_TITLE_VARIANT !== 'angular';
const data = JSON.parse(fs.readFileSync(path.join(__dirname, serif ? 'glyphs-serif.json' : 'glyphs.json'), 'utf8'));
const output = path.resolve(process.argv[2] || path.join(__dirname, '..'));
const palette = { top: '#f6edcb', middle: '#e0d5aa', bottom: '#b8af87', orbit: '#c7be97' };
const width = 1600, height = 800;
const glyphs = serif ? [
  { char: '星', x: 320, y: 530, sx: .48, sy: -.46 },
  { char: '野', x: 820, y: 530, sx: .48, sy: -.46 }
] : [
  { char: '星', x: 320, y: 530, sx: .60, sy: -.44 },
  { char: '野', x: 775, y: 530, sx: .60, sy: -.44 }
];
function outlines(extra='') {
  return glyphs.map(g => `<path d="${data.glyphs[g.char].path}" transform="translate(${g.x} ${g.y}) scale(${g.sx} ${g.sy})" ${extra}/>`).join('');
}
function star(x, y, rx, ry, fill, opacity=1) {
  const a=rx*.19,b=ry*.19;
  return `<path d="M${x} ${y-ry} L${x+a} ${y-b} L${x+rx} ${y} L${x+a} ${y+b} L${x} ${y+ry} L${x-a} ${y+b} L${x-rx} ${y} L${x-a} ${y-b}Z" fill="${fill}" opacity="${opacity}"/>`;
}
const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">
<title>星野 · 程序化章节艺术字</title>
<defs>
  <linearGradient id="gold" x1="0" y1="0" x2="0" y2="1"><stop stop-color="${palette.top}"/><stop offset=".55" stop-color="${palette.middle}"/><stop offset="1" stop-color="${palette.bottom}"/></linearGradient>
  <linearGradient id="orbit"><stop stop-color="${palette.orbit}" stop-opacity=".08"/><stop offset=".32" stop-color="${palette.orbit}" stop-opacity=".85"/><stop offset=".8" stop-color="${palette.top}"/><stop offset="1" stop-color="${palette.orbit}" stop-opacity=".08"/></linearGradient>
  <mask id="outside"><rect width="1600" height="800" fill="white"/>${outlines('fill="black" stroke="black" stroke-width="32"')}</mask>
  <mask id="cut"><rect width="1600" height="800" fill="white"/><path d="M474 399L518 384M1122 258L1180 239" fill="none" stroke="black" stroke-width="4"/></mask>
</defs>
<g mask="url(#outside)" fill="none" stroke="url(#orbit)" stroke-linecap="round">
  <path d="M250 615C510 653 1052 277 1405 205" stroke-width="2.2"/>
  <path d="M401 608Q728 594 1092 608" stroke-width="1.2"/>
</g>
<g mask="url(#cut)" fill="${palette.middle}">${outlines()}
  ${serif ? '<path d="M252 553L754 553L749 543L344 543Z"/><path d="M1125 563Q1125 594 1116 615" fill="none" stroke="'+palette.middle+'" stroke-width="1.5"/>' : ''}
</g>
${serif ? star(536,214,9,18,palette.top)+star(1115,622,4,12,palette.middle,.85) : ''}
${star(1307,265,17,35,palette.top)}
${star(309,321,7,17,palette.middle,.85)}
${star(1053,116,6,14,palette.middle,.72)}
${star(552,651,3,7,palette.orbit,.65)}
<circle cx="1239" cy="168" r="2" fill="${palette.orbit}" opacity=".8"/>
</svg>`;

(async () => {
  fs.mkdirSync(output, { recursive: true });
  fs.writeFileSync(path.join(output, 'Starfield_Title_Gold.svg'), svg, 'utf8');
  const png = await sharp(Buffer.from(svg), { density: 144 }).resize(width,height).png().toBuffer();
  const trimmed = await sharp(png).trim({background:'#00000000', threshold:0}).extend({top:32,bottom:32,left:32,right:32,background:'#00000000'}).png().toBuffer();
  fs.writeFileSync(path.join(output, 'Starfield_Title_Gold.png'), trimmed);
  const meta = await sharp(trimmed).metadata();
  const left = Math.round((width-meta.width)/2), top = Math.round((height-meta.height)/2);
  await sharp({create:{width,height,channels:4,background:'#000000'}}).composite([{input:trimmed,left,top}]).png().toFile(path.join(output,'Preview_Black_1600x800.png'));
  const stats = await sharp(trimmed).raw().toBuffer({resolveWithObject:true});
  let empty=0, partial=0, opaque=0;
  for(let i=3;i<stats.data.length;i+=4) {let a=stats.data[i];if(a===0)empty++;else if(a===255)opaque++;else partial++;}
  const report={text:'星野',method:'代码提取字形轮廓 + SVG路径装饰 + Sharp抗锯齿栅格化',font:data.font,width:meta.width,height:meta.height,channels:meta.channels,hasAlpha:meta.hasAlpha,transparentPixels:empty,antialiasedPixels:partial,opaquePixels:opaque,palette,unityModified:false};
  fs.writeFileSync(path.join(output,'generation-report.json'), JSON.stringify(report,null,2));
  console.log(JSON.stringify(report));
})().catch(e=>{console.error(e);process.exitCode=1;});
