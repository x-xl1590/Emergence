# 按关卡批量管理瓦片 Shader

入口：`Perception > 关卡瓦片 > Shader 与材质管理`。

1. 选择当前场景的 `Level Tilemap Styles` 配置。首次使用可点“在当前场景创建配置”。
2. 勾选要修改的关卡组与图层，点击“勾选层 → URP 2D Lit”使瓦片接收 2D 光照，或点 Unlit 使用原图颜色。也可指定一个 Shader，再点“勾选层更换 Shader”。
3. 要复制整套材质参数，拖入“材质模板”，再点“复制模板到勾选层”。工具为每个图层保存独立材质，不修改原共享模板或其他关卡的材质。
4. 点击某层的材质名称，可在 Inspector 中调这一层的材质参数。材质资产保存在 `Assets/Art/LevelTilemapStyles`；配置保存在场景里，记得保存场景。

正式第一关的地砖、草地已采用 `Perception/Sunlit Courtyard Quiet Lit`，降低原图线条与草斑对比，同时接收真实 Light2D；树冠和外池采用官方 Sprite-Lit。面板的“URP 2D Lit”按钮是官方着色预设，点击后会恢复该层的原图纹理对比。保留简化效果时，在“目标 Shader”选择 Quiet Lit，或复制已有的地砖/草地 Quiet Lit 材质模板。地砖底色 `(0.851, 0.843, 0.745)`、细节 `0.12`、中点 `0.5`；草地底色 `(0.46, 0.58, 0.32)`、细节 `0.04`、中点 `0.24`；两者 Surface Color Mix 均为 `1`。这些参数可继续在每层独立材质上修改，详见 [CourtyardSunlight.md](CourtyardSunlight.md)。

新增关卡：创建空组，在 Hierarchy 选中明确的关卡容器，再点该组的“加入所选容器的未分组 Tilemap”。也可以选一个或多个 Tilemap 单独加入。面板下方列出未分组对象，点击可定位。没有根据坐标、名字或碰撞层推断关卡；跨关共用的 Tilemap 需要先由地图作者拆成独立 Tilemap，才可分别配置。

每个 Tilemap 只允许属于一个组。移出图层或移除组只移除管理关系，不隐藏图层、不清空瓦片、不还原材质。取消“参与批量”或图层勾选同样只停止管理；当前外观保留。需要回退时，先勾选目标，再点“恢复勾选层原材质”。批量更换和管理关系支持 Unity Undo；不自动保存场景、不在运行模式修改资产。

`LevelTilemapStyleRegistry` 位于 `Assets/Scripts/World`，是场景中的纯配置组件，保存组名、明确的 TilemapRenderer 引用、是否管理、初次加入时材质和当前专用材质。没有 Update、Awake 或感官依赖，也不改变 Renderer.enabled、forceRenderingOff、排序、Tilemap 颜色和碰撞。`ApplyConfiguredMaterials()` 是明确调用的重应用接口。

`LevelTilemapStyleWindow` 位于 `Assets/Editor`，负责分组编辑、复制独立材质、Shader 预设、撤销及场景 dirty 标记。`SunlitCourtyardHedgeStyle.Rebuild(scene)` 在生成树冠后调用 `LevelTilemapStyleWindow.ReapplyScene(scene)`，保证保存地图不会把工具选择的 Lit 材质改回旧 Unlit。

其他编辑器脚本可用：

```csharp
var registry = LevelTilemapStyleWindow.GetOrCreateRegistry(scene);
var group = registry.RegisterGroup("level01", "第一关 · 阳光庭院", explicitTilemapRenderers);
LevelTilemapStyleWindow.ApplyToGroup(registry, group, litTemplate, null);
// 地图生成工具重建派生图层后：
LevelTilemapStyleWindow.ReapplyScene(scene);
```

`ApplyToGroup` 只处理指定组中勾选的图层，适合场景接入；`ApplyToManaged` 才会处理所有已勾选组。材质复制和注册都不替代实际 Light2D、2D Renderer 或后处理配置。

`LevelTilemapStyleValidation.Run(outputPath)` 只在临时 Preview Scene 核验组隔离、共享模板保护、Undo/Redo、重应用和取消管理行为，不修改正式地图。通过结果以执行生成的 `ShaderManager_PASS.txt` 为准。
