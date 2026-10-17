# 星野动态瓦片与雨关原瓦片

2026-10-17 根据用户对 T 形雨雪双箱地图的确认，撤回对雨关的笔触替换。Assets/Art/Level05StarNight/Tilemap/Tiles 下 31 个共用 Tile，以及 Baked/Level05GroundMerged.mat、Level05WallsMerged.mat，恢复此次笔触替换前的 Sprite 和材质内容。所有原 GUID、图块坐标、碰撞与机关接线保留；雨关钢管装饰保留。

动态星夜笔触只用于 Assets/Scenes/Level05_Starfield_Prototype.unity：探索区 L05_星野_独立地图 与终局 Arena_Excel原图 的地面/墙体，共四个 TilemapRenderer。冰台与碰撞层保持原材质。专用材质在 Assets/Art/Level05Brush20261017/StarfieldGround.mat 与 StarfieldWalls.mat，引用现有 BrushPattern.png / BrushFlow.shader，不覆盖雨关材质或共用 Tile。

材质使用世界坐标连续采样；PatternScale=0.035、FlowSpeed=0.0018、AnimationStrength=0.0015。墙体保留原 alpha 轮廓。游戏使用缩放时间，暂停冻结；视觉关闭仍交给原 WorldVisualGroup。BrushTimeOverride=-1 为正常游戏时钟，非负值只用于截图验证。

Assets/Editor/Level05BrushInstaller.cs 的菜单改为 Perception/美术/星野动态瓦片/接入当前星野场景。只处理已打开的独立星野场景和上述四个外观层，支持 Undo，标记场景待保存，不自动开场景或保存。旧的覆盖共用 Tile/雨关材质逻辑已移除。Level05BrushPreviewClock 只负责编辑状态下星野 Scene 预览；StarfieldSceneBuilder 在未来重建时优先选用同一专用材质。

本次不改关卡流转、独立场景进入方式、坐标或碰撞。历史生成图集 FloorAtlas/WallAtlas 保留，但不再改写共用 Tile 的 Sprite 引用。
