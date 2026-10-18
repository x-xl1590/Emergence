# 坏结局宽屏扩绘素材来源

用户要求：让坏结局雨景占满画面，向两侧扩图。中央原画及人物仍沿用用户 PSD 的导出 PNG；没有用生成图替换中央山路。

## 原始提示记录状态

当前工作输出目录和两张 PNG 元数据中没有保留可核对的逐字原始 prompt。以下是生成意图与约束的整理摘要，不是逐字转录；不能据此声称完全复现原调用。

- 远景：以原 `BadEnding_FarFactory.png` 为参考，向左右延伸为约 3:1 的透明画布；延续黑灰细钢笔线稿的工厂、岩壁，保留中央构图，不加入人物、雨、文字、边框或纸底。
- 近景：以原 `BadEnding_NearMountain.png` 为参考，同样横向扩绘透明 3:1 画布；延续山路、树木和岩石的原黑灰笔触，不加入人物、雨、文字、边框或纸底。
- 两次使用内置 imagegen 工具，要求透明背景。实际输出均为 2172×724 RGBA。生成结果的中央坡线曾发生偏移，因此当前候选 Unity 实现只显示其侧翼，中央完整保留原图，在左右各 192 源像素范围通过网格 alpha 衔接。没有对生成图做像素加工。

## 文件对应

| 工程资源 | 工具原始输出文件 | SHA-256 |
|---|---|---|
| `Assets/Art/Ending/BadEndingCG/BadEnding_WideFarFactory.png` | `exec-2d9cf4f1-2b95-433d-b9c4-3a6163b2653c.png` | `fb0eed1d0b1c021624245eea8a23dab644a7483ff88a255d748d0d651d09a677` |
| `Assets/Art/Ending/BadEndingCG/BadEnding_WideNearMountain.png` | `exec-c932a524-6147-4648-84ff-08860f03d423.png` | `632600d3611fa33831d242ad50d2d3e59de513d7f43ba047872ba87e95d9fd01` |

工具原始输出目录：`C:/Users/hecai65647/.codex/generated_images/01a12c90-1a3f-7813-a09c-e6140e3c782a/`。

工作副本：`output/BadEndingWideCG_20261018/Generated/`。新增资源保留独立 GUID，不覆盖原远景、近景或人物 PNG。
