# 感官符号画线演出（独立测试版）

> 当前状态：已接入主场景，接线、暂停与连续撞墙规则见 [OpeningIntegration.md](OpeningIntegration.md)。下文记录此前独立测试阶段；其中“主场景不接入”等表述仅适用于当时。测试场景继续保留供单独调试。

## 2026-10-09 镜头修订版（当前推荐试玩）

打开 `Assets/Scenes/SymbolFlightReferenceTest.unity`。此场景复制自用户已调整的旧测试场景，再在副本中重排镜头与符号；原 `SymbolPresentationTest.unity` 的位置、缩放和相机调整保留，主场景不接入。

用户确认：视频的运动关系上下翻转，主角向上；第四次挣脱后自动离环、飞行；只加入纵向引导线与椭圆联系线，不加入尖长几何、额外同心圆或屏幕边框；离环至恢复正常视野约 52 秒，本轮不撞墙、不接游戏。

操作：W 持续上移至约束，释放后再按，共四次；第四次断线后自动演出。Space 从挣扎重新开始；F 直接预览断线后的飞行；1～4 保留旧解锁预览，Esc 取消。正常视野使用测试相机原有 Orthographic Size（当前 3），结束精确恢复。

断线后时间轴：

- 0～4 秒：主角从偏移 1.5 向上行进至 11.5，镜头跟随而不拉远。起始环外缘 8.43，菱形完全越过后才进入变焦段。
- 4～13 秒：平滑拉远到正交 Size 26。主角与镜头各自有轨迹，保留少量跟随距离；不使用上一版 95 的过大峰值。
- 13～39 秒：保持景别继续向上经过符号群与连线。四符号分别在第 13、15、17、19 秒开始，绘制 6 秒；世界布局向上翻转，触觉位于其他三枚上方右侧。符号完整后保持在世界中，自然退出画面，不在中途定时消失。
- 39～52 秒：空旷空间内逐渐收近，飞行平滑减速至偏移 180，镜头最终对准主角并恢复原始 Size。结束保持画面，不触发正式流程。

新增类及职责：`Opening/ReferenceFlightPose` 是无场景依赖的纯轨迹数据，计算位置、跟随和变焦，用相邻段一致的速度避免停顿；`Opening/FlightGuideVisual` 仅创建并显示纵线和椭圆线，依赖现有 OpeningLine 材质。两者独立，避免镜头计算与绘线混合。原 `SymbolPresentationSandbox` 增加仅修订场景启用的 Reference Flight 开关，由 Start 读取相机正常视野，Update 采集 W、推进挣扎或自动飞行并应用姿态；正式 OpeningSequenceController 未改。旧测试场景保持原分支。

新场景的 Sandbox Controls 引用原表现、符号编排与新 Flight Guides；Flight Guides 使用开场线条材质。`ReferenceFlightSceneBuilder` 仅复制旧测试场景建立修订版，重复执行生成新文件名；`ReferenceFlightChecks` 检查离环前不变焦、运动不倒退、阶段速度连续及 52 秒恢复镜头。两个工具在 Perception → 符号演出 菜单下。

远景可读性：`OpeningSuspendedDiamond` 新增可选最小像素线宽与半径，默认 0，旧场景维持原表现；仅新场景设置 1.2 像素线宽、3 像素半径，避免远景主角消失。这只是轮廓渲染下限，不修改移动、圆环约束或碰撞尺寸。

修订版验证：Unity 2022.3.62f3 独立副本编译通过，轨迹边界检查通过，渲染 781 帧覆盖 0～52 秒；真实 Play Mode 跑完整自动飞行，确认离环前无变焦、终点恢复原视野、Space 对应重播方法复位。两个原有场景在本轮前后 SHA-256 一致。尚未进行目标平台构建；四次 W 的实际操作节奏仍请在测试场景试玩确认。

以下为 10 月 7 日原型的说明，旧测试场景仍可使用。

### 镜头修订版第二轮视觉调整

按新反馈，上方椭圆中心由 x=-4 改为 0，水平半径由 18 缩为 14、垂直半径由 2.2 缩为 1.7；下方联系弧根据中央符号圆环的实际相交位置延伸，补齐上方缺口。

修订场景开启 OpeningSuspendedDiamond 的 Fill Diamond Background：用独立菱形网格、背景材质副本和屏幕 UV 重现当前位置的背景（含暗角），渲染在引导线前、菱形描边后方。网格跟随呼吸与最小像素半径，OnDisable 回收网格和材质；旧场景默认关闭。

按用户本轮要求恢复后段同心圆：由现有 FlightGuideVisual 绘制三圈，中心沿引导轴偏移 y=132，半径 12/9.6/7.2。第 28 秒起每隔 1.1 秒开始一圈，单圈 5 秒，内外圈交替方向，实际增加弧长而非整体淡入。纵向线结束于外环下缘 y=120，接住原来悬空的线头。主角穿过同心圆后继续收近，飞行时间与终点不变。没有新增运行时类，现有职责和场景引用不变。

第二轮验证：Unity 编译及轨迹检查通过，实际渲染完整 52 秒并检查符号群、菱形填充和同心圆描线画面。正式主场景及旧测试场景哈希保持不变。本轮未重复整套玩法测试或平台构建。

本轮按用户明确要求新增 `Assets/Scenes/SymbolPresentationTest.unity`，不修改 `PerceptionWatcher.unity`、正式拾取流程或 Build Settings。后续用户确认满意后再接入。图标沿用 `Assets/Art/ui_symbol/icons`，不覆盖源图或其导入设置。

## 试玩

打开测试场景并 Play，直接播放断线后的 28 秒飞行，复用现有 `OpeningSequenceState` 的 150 单位移动和 95 峰值正交视野。Space 重播；1/2/3/4 分别预览视觉/听觉/嗅觉/触觉解锁；解锁结束后 WASD 可移动测试菱形；Esc 取消解锁并释放操作。这些按键只是此场景的测试入口，不是正式感官开关或拾取。

开场使用图一的上排左、中、右及右下布局，符号固定在世界坐标，随镜头拉远进入画面。顺序为视觉、听觉、嗅觉、触觉。飞行第 9 秒起每隔 1.1 秒开始一个，每个绘制 5 秒，先圆环后内部；第 18.5～21.5 秒逐渐淡出。延迟是为了让符号进入视野后才开始画环，避免在画面外画完。精神图标已烘焙绘制数据，但不加入这次四感官演出。

解锁时对应符号居中，绘制 2.8 秒、停留 1.2 秒、淡出 0.8 秒。测试控制器暂停自身移动，未修改 Time.timeScale；绘制使用 unscaledDeltaTime。完成后发出 Completed，未来可接下一段演出，再由正式流程决定何时交还控制。

## 组件与接线

| 类 / 位置 | 职责与依赖 | 场景挂载 |
| --- | --- | --- |
| `UI/SymbolStrokeReveal` | 一个 SpriteRenderer 的笔画进度与透明度，依赖原始 Sprite、时间贴图和 SymbolStroke 材质；MaterialPropertyBlock 独立控制，避免修改共享材质 | 每个符号子物体 |
| `Opening/OpeningSymbolSequence` | 只计算四个符号错峰绘制与淡出，不驱动镜头，不解锁感官 | Flight Symbols |
| `UI/SenseUnlockPresentation` | 居中、绘制、停留、淡出；Started/Completed 为流程衔接事件。Play 返回 false 表示忙或参数无效；Cancel 也完成释放通知 | Unlock Presentation，引用 Camera 和四个符号 |
| `Opening/SymbolPresentationSandbox` | 仅测试场景的输入、飞行驱动和模拟移动锁；依赖现有 OpeningSequenceState、OpeningSuspendedDiamond 和上述两个编排组件 | Sandbox Controls |
| `Opening/Editor/SymbolPresentationSceneBuilder` | 创建独立场景并配置引用；菜单 Perception → 符号演出 → 新建独立测试场景。重复创建会用新文件名，保护已调好的测试场景 | 仅编辑器 |

拆分原因：绘制算法必须在开场与解锁复用；它不应拥有玩家状态或决定流程。测试输入也不应进入正式 PlayerController。Start 初始化测试飞行，Update 推进时间；单符号 Awake 隐藏初始画面，外部 SetProgress 控制它。解锁 OnDisable 取消并通知完成，避免调用方永久锁定。

Inspector 可调：Flight Symbols 的 Start Delay / Stagger / Draw Duration / Fade Start / Fade Duration，四个子物体的位置与缩放；Unlock Presentation 的 Draw / Hold / Fade Duration 与事件。每张时间贴图需要 Linear、Point、无压缩、无 mipmaps，不能加入 SpriteAtlas；源图保持当前 Full Rect Sprite。

## 绘制方式与边界

PNG 没有矢量笔画。本版由 `Tools/bake_symbol_reveal.py` 离线分析透明度和像素连通路径，为每个像素烘焙 16 位 RG 绘制时间。外圈沿角度画出，内部沿连通笔画传播，有分支的部分会分叉展开；这不是精确重建原作者的手绘笔顺。复杂触觉碎点作为后段细节显现。原图 RGB/alpha 保持原样，Shader 只控制可见度与笔尖轻微提亮。

运行时不读回纹理、不进行寻路，不生成数千个 LineRenderer。重新替换图标后需重新烘焙；当前圆环判定半径针对这批 512×512 图标，不适用于任意图片。Python 工具依赖 Pillow、numpy，不参与 Unity 构建。

正式接入尚未执行：需要将 OpeningSymbolSequence 的 Evaluate 接入真实飞行时间，将解锁演出的事件接入拾取/控制锁与后续演出。当前演示不改变 SenseController，不冒充正式拾取成功。

## 本轮验证

在独立工程副本使用 Unity 2022.3.62f3 完成脚本编译、测试场景生成和 URP 实际渲染（共 708 帧，包括 28 秒飞行与四次解锁）。检查了圆环先于内部图案、错峰顺序及完整图案。真实 Play Mode 验证了播放期间拒绝重入、自动结束、结束后重播、取消只通知一次，以及演出期间测试菱形保持不动。

复制回工程的是测试场景、它的新材质和时间贴图导入配置；没有保存或替换主场景。正式拾取集成、真实输入手感和目标平台构建本轮未验证。Unity 中请重点试玩 Space 重播、1～4 解锁、Esc 取消，以及结束后 WASD 恢复操作。
