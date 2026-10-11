# 第一关池核伪立体重拼

按用户 2026-10-10 上传的新参考，直接迭代 Emergence 工程的唯一主场景 `Assets/Scenes/PerceptionWatcher.unity`。

本版继续使用用户原池核瓦片：干区交替铺 Light/Mid，墙顶使用 Mid，朝屏幕下方露出的立面下移 0.25 世界单位并压成灰色，后方另接 0.08 的投影。墙顶上侧与左侧补细高光，水面边界补亮边和暗边，形成俯视角下的高差。

水域保留南入口、六怪长廊、左右水湾及原上厅；中央迷宫和出生区保留干砖。左下角按参考补细金属扶手，具有圆弯、稀疏竖柱、顶部高光和地面影子。扶手是本工程编辑期生成的装饰网格。

修改只涉及第一关美术。原墙体、其它关卡、碰撞、玩家尺度及正式开场由工具在重拼时逐项校验。既有浅水 Tilemap 对象继续复用，玩家水花仍使用之前裁出的原水纹图集。

## 在 Unity 查看和继续编辑

主场景 Hierarchy：`World/Room Grid/Poolcore Level 01`。地面、水、墙影、立面、墙顶、方向高光和池沿分别保留独立 Tilemap。扶手节点为 `09 Pool Edge Rail - Decoration`。

菜单 `Perception > 池核第一关 > 按当前地图拼装瓦片` 重铺美术；`添加参考池沿栏杆` 重建扶手。手工调整之后应先备份节点再使用重拼菜单。

新增 `PoolcoreRailBuilder` 位于 `Assets/Editor`，只在编辑期生成扶手网格并登记视觉引用；`PoolcoreDepthPreview` 同属编辑器工具，负责备份、重拼、真实 Play Mode 取景及恢复正式启动状态，不新增运行时行为。原 `PoolcoreLevel01Builder` 改为复用已有艺术对象，并清理重复或失效的世界视觉引用。

## 围栏参考

- [星露谷原版围栏图集](https://www.spriters-resource.com/pc_computer/stardewvalley/asset/157817/)：用于查看横向、纵向、转角与端头的拼接。
- [Seliel · Fences & Walls](https://seliel-the-shaper.itch.io/fencesandwalls)：用于美术参考铁围栏分件；本版扶手按用户参考的细灰管形状制作。

验证结果以同目录 `Validation_PASS.txt`、`build-validation.txt` 和 `checks.txt` 为准。修改前的磁盘场景和编辑器工具保存在 `修改前备份`，Unity 内存中未保存的场景由取景工具另存到 `重拼前备份`。本轮验证仅检查水花接线，未重新执行踩水物理测试。


## 手工编辑池核瓦片

编辑器菜单 Perception > 池核画板 可分别打开地面、墙顶、水面和墙立面画板，并自动切换正确的 Active Tilemap。画板资产位于 Assets/Art/PoolcoreLevel01/Palettes：池核_地砖墙顶、池核_水面、池核_墙立面。旧 Room Palette 只含灰盒占位砖。

地砖原图为一块完整图案，切成 2×2 个 0.25 网格小格；请在画板框选完整 2×2 图案再用画笔绘制。水纹整组为 8×8，可选完整组或局部。打开菜单时已经预选完整图案，可直接在 Scene 左键绘制。地砖画板上排从左到右为亮、中、暗，下排为相应裂纹版本。墙立面图层本身已向下偏移并着灰色，通常先改地面或墙顶。

编辑器类 PoolcorePaletteSetup 只生成和打开画板、预选笔刷、指定绘制目标，不重拼或保存用户场景，不改玩法与碰撞。新画板已有布局时不会覆盖用户重新摆放的内容。只改美术层不会移动原 Walls 碰撞；要改可行走布局，需要同时编辑原 Walls。
