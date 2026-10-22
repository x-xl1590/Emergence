# 星野章节艺术字

程序化制作，使用 Noto Serif SC 530 字重的“星”“野”轮廓转路径后修改。生成器只处理这两个字，输出无需安装字体：淡金平涂、星点、字内切口、拉长“星”底横、“野”收笔星芒及背后的细星轨。字形与许可证一起保留；没有图片生成模型参与。

正式素材：`Assets/Art/UI/ChapterTitles/Starfield_Title_Gold.png`，1221×618、RGBA 真透明、32px 透明留边。SVG 全部为路径，没有依赖字体的 `<text>` 节点。

运行需要 Node.js 和 sharp：

```text
npm install sharp
node generate-title.cjs ./output
```

默认生成当前宋体版；`STAR_TITLE_VARIANT=angular` 可用于本地比较原得意黑轮廓，不影响正式素材。修改脚本的 palette、星轨曲线和装饰坐标即可重新出图。`glyphs-serif.json` 为当前轮廓数据；`glyphs.json` 仅作为得意黑比较源。两种轮廓对应的 OFL 许可证均保留。

生成器输出透明PNG、路径SVG、黑底预览和像素/透明通道检查报告；它不自动修改Unity。替换正式PNG时保留现有 `.meta`，以保持Sprite GUID和场景引用。

EndingScene 的原 `Chapter Title 星野` 已改用 UGUI Image，700×354、居中、保留比例、关闭射线接收，初始alpha为0。原EndingView只将章节标题引用类型扩展为Graphic，统一用color.a做原1.2秒淡入／2秒停留／0.6秒淡出；旧TMP标题仍可兼容。两诗、两鼓、黑幕和玩法提示时序保留。
