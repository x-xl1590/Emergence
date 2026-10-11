# 第一关池塘瓦片裁片水花

2026-10-10。只在唯一主场景 `Assets/Scenes/PerceptionWatcher.unity` 的第一关池塘水面接线。

## 裁片来源

直接从本关两张池塘瓦片 `0C74A137CA3456B31EF6908C55E1EF5F.png`、`58D3821E64E2681DBE0453F2D2A12F97.png` 裁出 6 块长短水纹。裁片保持原图 RGB 像素，只去掉平色池底的透明度，保留原来的浅青色、圆头和柔边；没有重画圆环或水滴。

图集：`Assets/Art/PoolcoreLevel01/WaterSplashes/WaterTileSplash.png`。`crop-manifest.json` 记录原图 SHA256、原图裁剪框以及图集中的矩形；两张原瓦片及其导入配置保留。新图集单独切为 6 个 Sprite，320 PPU、Full Rect、无压缩、无 Mipmap。

## 场景接线与表现

`Player` 上的独立 `PlayerWaterSplash` 负责表现，沿用已接好的实际位移采样。`Water Tiles` 明确引用 `World/Room Grid/Poolcore Level 01/02 Shallow Water - Visual Only`；只有脚点和裁片处于这张水面 Tilemap 的瓦片范围内才绘制。其它关卡没有接入该水面，继续铺或擦除第一关这一层会同步改变触发范围。

移动约 0.18 世界单位产生一次脚步水花，原图裁片向侧后方漂移、放大，再于约 0.68 秒内消失；小裁片短促弹起形成飞溅。脚点是原刚体中心向下 0.055 单位。绘制使用同一张图集、一个动态 Mesh 和一个独立材质副本，最多保留 16 次脚步；每个四边形通过 UV 直接采样原图裁片。

其余引用为现有 Rigidbody2D、ActorMotor2D、PlayerController、LevelFlow 上的 PlayerRespawn，以及 WorldVisualGroup。停步或干地不持续发射，PositionRevision 变化时断开采样，避免传送/重生补出长拖尾。OnEnable 注册 Renderer，LateUpdate 更新实际脚步和裁片动画，OnDisable 清空和注销，OnDestroy 释放资源。闭眼通过 forceRenderingOff 隐藏，效果仍正常衰减。

## 调整和试玩

在 `Player > Player Water Splash` 调 `Step Distance`（密度）、`Lifetime`（消退时间）、`Ripple Radius`（裁片散开范围）、`Foam Color`（白色保留原图颜色）。`Water Sprites` 已按顺序接好 6 个图集裁片。

编辑器菜单 `Perception > 池塘踩水 > 验证并试玩` 临时跳开场、开视觉并放到第一关水面，WASD/方向键移动，1 切换视觉。退出 Play 后正式出生点、相机、初始感官、开场配置恢复。验收时临时停止追逐者，避免推挤干扰水花检查；正式试玩自动恢复原 AI。

本轮备份、裁片来源图、实机截图、动图和验证记录在工作区 `output/池塘瓦片裁片水花_20261010`。验证范围为真实 Play Mode。
