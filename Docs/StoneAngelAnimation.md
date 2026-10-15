# 石天使素材与动画

两只石天使使用用户提供的 `石天使没扣.gif`，原画为白色眼球与黑色线条组合。资源路径：`Assets/Art/Characters/StoneAngel/`。

## 透明素材

程序逐帧提取主轮廓，去掉轮廓外的背景，保留被轮廓包围的眼白；只在最外缘处理透明抗锯齿。没有生成式重绘。所有帧使用同一裁剪矩形 `(224,233)–(651,790)`，输出 427×557，保留原本伸缩和位移，不逐帧重新居中。

- `StoneAngel_00.png`～`StoneAngel_12.png`：13 张 RGBA 原尺寸帧。
- `SourceTiming.json`：源时序、裁剪范围和逐帧轮廓范围。
- `StoneAngel_Loop.anim`：每帧 80 ms，12.5 FPS，1.04 秒循环；源文件中重复帧的停留时间保留。
- `StoneAngel.controller`：使用同一原 GIF 循环，兼容原 `IsMoving / FacingX / FacingY` 参数。原素材只有这一个动作，不伪造四方向。

导入设置：Single Sprite、Full Rect、中心 Pivot、Bilinear、无 Mipmap、无压缩、NPOT None、Alpha Is Transparency。PPU 为 `557 / 1.375`，保持替换前 Sprite 的高度；原 Transform 缩放不变。

## 已接入对象

`Assets/Scenes/GameScenes.unity` 中两只确认的 `DarknessWatcher`：

- `40_Independent 常驻区域 / L05 第五关 / 10_Enemies 怪物 / DarknessWatcher`
- `40_Independent 常驻区域 / L05_Upper 上方附加区域 / 10_Enemies 怪物 / DarknessWatcher (1)`

只更新它们 Body 的初始 Sprite 与 Animator Controller 引用。复用现有 `FourDirectionAnimator`、`DarknessWatcherPresenter`、`VisionLink` 等组件，不增加运行时类。待机和移动都播放该原 GIF 循环，暂停随世界时间停止；关闭视觉仍由原组件隐藏 Renderer。

原移动、碰撞、感知范围、激活条件、声音、伤害和重生保持原配置；共享影兽控制器和其它怪物没有替换。通用 `DarknessWatcher.prefab` 也保留原配置，本次只作用于指定的两个场景实例。

## 验证与使用

隔离 Unity 中检查两处实际场景引用、每个原动画帧、循环边界、暂停和显示尺寸，并用项目实际材质渲染截图。报告位于 `Docs/StoneAngelQA/stone-angel-validation.txt`。没有重新打包安装包。

正式工程重新导入后，重新打开 `GameScenes` 查看。若编辑器已打开旧场景，应保留其它尚未保存的编辑，再重新加载磁盘场景，避免把旧素材引用保存回去。编辑器工具 `StoneAngelReplacement` 仅供隔离批处理生成和验证，不在正式编辑器中运行。
