# 第一幕：挣脱圆环

独立演出入口仍为 `OpeningActOne.unity`。已另建 `PerceptionStart.unity`，在保留本场景演出的基础上接入自动撞墙、无视觉探索与视觉拾取，详见 `Docs/VisionSystem.md`。原场景没有追加房间。

开场专用脚本集中在 `Assets/Scripts/Opening/`：OpeningSequenceController、OpeningSequenceState、OpeningSuspendedDiamond、OpeningThreadDynamics；对应验证脚本位于其 `Editor/` 子目录。共享的 DiamondVisual 与 LevelFlow 仍按职责放在 World 中。移动保留原有命名空间及资源 GUID，场景引用不变。

## 预览操作

1. 打开 `Assets/Scenes/OpeningActOne.unity`；如果场景已经打开，请重新载入磁盘版本。
2. Play 后点击 Game 窗口获得键盘焦点，等待 2.5 秒淡入。
3. 按住 W 上移：前三次达到约束时所有悬线闪亮，菱形被拉回，并带一次轻微回摆。镜头平滑拉远，逐渐露出双圆。
4. 拉回停稳后松开并重新按 W。未到约束就松手不计数；一直按住只触发一次。
5. 第四次所有悬线在菱形端断开，外端仍留在内圆上，回缩后淡出。
6. 自动上升到配置的终点，约 28 秒完成拉远再拉近；镜头再自然收敛停稳。当前场景保存值为 100，脚本默认值为 150。
7. 当前只做开场运动，结尾不接游戏、墙壁或房间。停止再播放可以重试。

## 本次修改的设计

- 圆环是**恰好两个同心圆**：内圈亮、外圈暗，没有填充，也没有第三圈。内半径 8.2、两圈间距 0.23。
- 五条悬线的外端从同一个内圈坐标函数取点，始终准确固定到环上；不再使用独立的屏幕外锚点，也不让末端透明到看不见连接。
- 线条用 48 段模拟惯性、段长约束与柔性弯曲约束，固定步长 1/120 秒。Catmull-Rom 插值只平滑绘制，不改变端点。拖拽从菱形端传递，拉回后有延迟回摆；不再整条直线插值。
- 悬线是开场美术模拟，菱形的约束高度是演出规则，不是完整的物理绳索系统，也不参与正式玩法碰撞。
- 菱形起步有加速，接近约束减速；拉回使用欠阻尼弹簧。镜头使用保留速度的 SmoothDamp，世界图形不随镜头缩放。
- 断线后的上升使用一条连续轨迹，中途拉远/拉近的切换不会使菱形停车。距离由上一版约 13.7 增到 150（超过 10 倍），正交最大 Size 从 13.5 增到 95；相对正常 Size=5 的拉远幅度由 8.5 增到 90（超过 10 倍）。
- 菱形与线宽保持固定世界尺寸，远景不再按摄像机 Size 自动放大，因此拉远后会自然变小。
- 已移除金色测试房间、四面碰撞墙、测试玩家脚本和控制交接事件，不再处理后续玩法衔接。

## Inspector

`Opening Sequence / OpeningSequenceController`：

| 参数 | 默认 | 含义 |
| --- | --- | --- |
| Visuals / View Camera | 已接好 | 表现组件与正交摄像机 |
| Constraint Height | 1.5 | 每次挣扎触发高度 |
| Rise Speed | 1.6 | 起步后目标上升速度，越接近上限越慢 |
| Travel Distance | 150 | 断线后终点相对初始位置的高度 |
| Flight Duration | 28 | 长距离拉远拉近总时长，不含前面四次挣扎 |
| Peak Zoom | 95 | 最远正交视野半高 |

`Opening Suspended Diamond / OpeningSuspendedDiamond`：

- Ring Radius / Ring Spacing：内圈半径和两圈间距，悬线锚点同步更新。
- Diamond / Thread Color：菱形与线条颜色；内外圈明暗由表现组件统一管理。
- Breath Period / Amount：菱形呼吸周期与幅度。
- Sway Amplitude / Period：微弱环境扰动幅度与节奏。
- Layout Height：固定设计区域的世界高度，默认 10；只控制图形整体尺寸，不读取 Camera Size。
- Layout Aspect：固定设计宽高比，默认 16:9；不随窗口宽高比拉伸悬线布局。
- Viewport Position：菱形在固定设计区域中的归一化位置，已不是实时屏幕坐标。
- 摄像机 Camera Size 独立控制开局视野，Transform 独立控制观察位置；开场图形位于 Opening Suspended Diamond 对象的位置，不再自动放到镜头前方 10 个单位。背景仍跟随镜头覆盖画面。
- 当前场景初始正交 Size=5、摄像机无旋转、组件宿主保持单位缩放。没有新增 Layer、包或渲染管线修改。

## 生命周期与验证

- 控制器 Update 读取旧输入系统 W 并推进独立状态；表现组件 LateUpdate 读取本帧结果，按累计时间推进固定小步悬线模拟。
- OnEnable 创建临时渲染对象，OnDisable 释放；重启控制器复位镜头、状态、悬线与淡入。
- 菱形没有 Rigidbody2D，当前只做非碰撞开场演出，因此不需要 FixedUpdate。
- 位置权威在正式场景里属于玩家：`LevelFlow` 在 Awake 用 `SetSpawnTarget` 交出自己的出生点，控制器在 Initialize 里把菱形宿主与镜头起点平移同一个量，使序列终点 `Vector2.up * Travel Distance` 正好落在出生点。演出内部构图、镜头与菱形的相对关系不变，只是整体移动。没有流程层的独立演出场景不会调用该方法，保持编辑期位置。
- 菜单 `Perception > 验证开场状态` 检查 15/30/60/120 FPS 的长按防重复、提前松开、第四次断线、150 单位终点、镜头复位；另检查悬线首尾固定和模拟不发散。
- 自动预览通过模拟 W 输入推进真实状态与表现方法，不等同于手动键盘录屏。实际拖拽观感、镜头节奏仍需 Play Mode 试玩；没有验证最终平台构建。
