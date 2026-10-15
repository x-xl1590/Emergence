# 第三关地下视野

`GameScenes` 的 `World/Integrated Presentation/30_Level03_UndergroundRain/Artwork Grid/Level03_Artwork/L03_岩壁外观` 已挂载 `UndergroundDarkness`。只在玩家位于该岩壁 Tilemap 的局部包围盒（外扩 0.5）且开启视觉时显示。

参考 Maze 的圆形 Point Light（内半径 0.1、外半径 5）的明暗布局。本工程采用 URP 世界坐标柔边遮罩，兼容现有非受光素材，不改全局灯光和共享材质。

- Clear Radius：1.5 世界单位，中心完全保留原画。
- Soft Edge：0.9 世界单位；2.4 以外的普通地形不可见。
- Area Padding：0.5，范围跟随岩壁 Tilemap 和父对象移动。
- Shader：`Assets/Art/Scent/UndergroundDarkness.shader`，直接序列化引用，构建不会因 Shader.Find 裁剪丢失。
- 不增加 Trigger，不修改 LevelEnd。LateUpdate 在镜头跟随后检测当前位置；外部传送、重生、离开区域立即关闭，重新进入自动恢复。
- 关闭视觉继续使用原有无视觉表现，不遮挡撞墙金线；气味层 19、听觉层 20/21、屏幕 HUD 保留。天气弹丸在已有 60 层保持可见，避免黑暗隐藏近身伤害预警，不改命中规则。

`UndergroundDarkness` 是独立世界表现组件，依赖玩家 Transform、原 SenseController、Main Camera、岩壁 Tilemap 和遮罩 Shader。Awake 创建一个四顶点网格与独立材质；LateUpdate 仅更新位置/半径；OnDisable 隐藏；OnDestroy 释放运行时资源。不会修改感官状态、AI、碰撞、检查点或存档。

场景接线直接添加组件及资源引用，没有重存整个场景。查看效果需让 Unity 重新加载磁盘上的 GameScenes；若当前有未保存的场景修改，先另存副本，避免旧内存场景覆盖本次接线。

