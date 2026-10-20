# 关卡调色板索引

在 Tile Palette 左上选择调色板；Active Tilemap 另选目标画布。每组从左到右排列、最多 8 列，组间留一空行。行号从最上方第 1 行开始。

## L01_庭院

位置：`Assets/Art/Tiles/LevelPalettes/L01_庭院.prefab`

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～1 | `L01_地面` | 1 |
| 3～4 | `L01_草地` | 9 |
| 6～7 | `L01_树冠` | 13 |
| 9～10 | `L01_水面` | 13 |
| 12～12 | `L01_补充地面` | 1 |

2026-10-20 草地与树冠恢复：按用户确认的旧参考图，`L01_草地` 与 `L01_树冠` 分别沿用 `Level01_GrassWorldLit`、`Level01_CanopyWorldLit` 材质及原 GUID，均恢复原 `Perception/Level01/Canopy World Lit` Shader（GUID `a67302d97e7f19c4eaf87f525353406e`）。原 `Level01_GrassSurface4.png` 与 `Level01_CanopySurface4.png` 分别提供世界坐标连续的四帧 RGB，均保持 `_SurfaceFPS=4`、`_WorldRepeat=1.5`；各 Tile Sprite 的 Alpha 仍定义边缘，原2D光照与视觉显隐保留。调色板缩略图仍是所选Sprite，草地与树冠的最终颜色/动画需在游戏相机中确认，不要为匹配缩略图再次切换成 Sprite-Lit。树冠仍使用其独立原材质，仅恢复Shader引用；水面保持原世界纹理材质及参数不变。

只恢复草地与树冠材质的Shader引用，并修原Shader UniversalForward/DEBUG_DISPLAY中 `v.positionOS` → `attributes.positionOS` 的变量名；不改原图、Tile/调色板排布、18165个草地格或3497个树冠格、Tile Anchor、PPU/Grid、碰撞或灯光，也不换成其它旧场景的布局。草地与树冠分别通过原生 GPU Play 四帧变化与两轮重复周期检查。Android真机未测试。

## L02_雪地

位置：`Assets/Art/Tiles/LevelPalettes/L02_雪地.prefab`

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～1 | `L02_雪地` | 1 |
| 3～3 | `L02_道路` | 8 |
| 5～6 | `L02_雪地边缘` | 12 |
| 8～9 | `L02_树篱外观` | 12 |
| 11～11 | `L02_补充地面` | 1 |

## L03_洞穴

位置：`Assets/Art/Tiles/LevelPalettes/L03_洞穴.prefab`

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～1 | `L03_洞穴地面` | 2 |
| 3～4 | `L03_岩壁外观` | 13 |

## L04_浅色庭园

位置：`Assets/Art/Tiles/LevelPalettes/L04_浅色庭园.prefab`

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～1 | `L04_浅色地面` | 4 |
| 3～3 | `L04_植被地块` | 1 |

## ALL_共用碰撞

位置：`Assets/Art/Tiles/LevelPalettes/ALL_共用碰撞.prefab`

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～1 | `ALL_碰撞墙_全关卡` | 3 |

## L05_星夜

位置：`Assets/Art/Tiles/LevelPalettes/L05_星夜.prefab`。本调色板每行 4 列，第 5 行为空行。

| 行 | 对应画布 | 素材数量 |
| --- | --- | --- |
| 1～4 | `L05_地面` | 16 |
| 6～9 | `L05_墙体外观` | 15 |

两组图片复制自原第五关烘焙图集，保留像素与过滤方式，按 256×256 切片、PPU 1024 配合 0.25 网格。地面为一整张重复纹理的 4×4 拼图，可在场景中用取样工具选取相邻图块继续铺设；墙体包含原有直边与内外角，需要手动选块，不是 Rule Tile。

Active Tilemap 必须另选对应外观画布。所有新增 Tile 的 Collider Type 为 None；改变通路仍需独立编辑 `ALL_碰撞墙_全关卡`。现有调色板不会被生成菜单覆盖。

