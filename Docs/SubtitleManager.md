# 字幕管理工具

在 Unity 顶部选择 **Tools → 渐生 → 字幕管理**，或 **Perception → 字幕管理**。

1. 点击“载入游戏场景”，追加打开标题、主关卡和结局。原来打开的场景与未保存内容会保留。
2. 搜索一句话、对象名、组件名或 `L01` 等层级名称；也可按开场、CG、NPC、死亡提示、结局等分类筛选。
3. 选择左边一组字幕，在右边直接修改。支持原始换行与 TMP 富文本；NPC 对白可以修改说话人。普通句子列表可添加、删除、上下移动。
4. 修改立即作用于当前编辑场景，支持 **Ctrl+Z**。点击“保存选中场景”写入工程；它和 Unity 保存场景一样，也会保存该场景的其他未保存编辑。保存前磁盘副本自动放在工程的 `Logs/SubtitleManager/Backups`。
5. 编辑结束点“返回原场景”，根据 Unity 提示处理未保存内容，再进入 Play 试玩。批量载入时多个游戏场景同时打开，不适合直接开始试玩。

“定位对象”会选中原组件所在对象，Inspector 里仍可查看触发条件、立绘、音频、摄像机等接线。“字幕速度与停留”只显示本组件及直接关联的 ScreenTextPresenter 参数；共享播放器会影响使用它的其他字幕，CG 运行中临时设置的速度仍服从原演出。NPC 通用打字速度位于原 `NpcDialogueView`。

“导出当前列表 CSV”导出当前筛选结果及其场景、对象路径、组件、字段，供整理审阅。CSV 保留换行和引号，并把公式形状的文字按纯文本导出。导出表不回写工程，修改请使用管理窗口。

## 索引与编辑边界

- 自动索引已载入场景中的项目组件，以及当前 Prefab Mode 的项目组件；包含禁用对象、禁用组件、留空字段与空句子列表。Prefab Mode 的保存仍使用 Unity 自带保存流程。
- 使用原组件序列化字段，不另存一套字幕数据库，不修改剧情触发条件。窗口读取 `TextArea` / `Multiline` 字段、对白结构，以及名称/章节标题等少量明确字段；音频 ID、存档 ID 与资源名称不作为字幕。
- 主工程中原来写在代码里的雪人三次提示、听觉拾取独白、狐狸剧情/坠落台词与吟唱已开放为序列化字段。原始文字、说话人、立绘选择、剧情分支及存档条件保持原样。旧场景未写入的新字段使用脚本内相同默认值。
- NPC 存在剧情覆盖和备用对白。工具会提示优先级；禁用的剧情记录对象也可能由代码主动调用，所以不自动删除“看起来没用”的文字。
- 结局与吟唱等依赖固定位置的列表只改文字，保持原数量和顺序。普通对白移动时完整移动一句，原说话人和立绘随句子一起移动。
- 文字留空后的行为取决于原组件：有的跳过，有的回退默认提示。若要停用整段演出，仍需查看原组件配置。
- 运行中窗口仅查看；没有在运行时新增 UI 或每帧扫描。

## 实现位置与职责

`Assets/Scripts/UI/Editor/SubtitleManagerWindow.cs` 是编辑器窗口，处理筛选、原字段编辑、Undo、定位、场景载入/恢复和保存。

`Assets/Scripts/UI/Editor/SubtitleCatalog.cs` 负责字段索引、分类、说明、CSV 导出和磁盘备份。只使用 UnityEditor 的 SerializedObject / SerializedProperty，目录在 Editor 下，不进入游戏构建。OnEnable 订阅 Undo 和层级变化，OnDisable 成对退订；没有新增运行时组件，也不需要场景接线。

```mermaid
classDiagram
SubtitleManagerWindow --> SubtitleCatalog : 读取索引与导出
SubtitleManagerWindow --> SerializedObject : 编辑原组件并记录撤销
SubtitleCatalog --> MonoBehaviour : 只读序列化字幕字段
SubtitleManagerWindow --> EditorSceneManager : 追加载入与保存
```

现有游戏的 ScreenTextPresenter、DialogueFlow、CG、NPC 和结局流程继续负责播放。两份工程安装相同工具；限定整合的“渐生”拷贝只索引自己已有内容，不添加主工程新增剧情。已交付的游戏压缩包和旧工程压缩包保留原样。
