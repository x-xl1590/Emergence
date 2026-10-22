> 2026-10-22 主工程已按用户选择接入HECAI-FINAL，但怪物与教学/计时例外以 [当前架构](CurrentArchitecture.md) 和 [接入说明](HecaiFinalIntegration.md) 为准。下文源分支历史验证不等于本次验收；CurrentArchitecture已整理，旧损坏说明仅指源快照。

# 数据、存档与流程架构（按当前源码整理）

本文面向要继续维护《感知 / Perception》的程序同伴。阅读基准为 2026-10-22 本地「分支FX」工作目录的真实 C# 文件；说明当前实现，不把旧设计稿中的目标当作现成功能。本文只新增文档，没有执行旧接线工具、修改游戏脚本或处理已有合并冲突。

## 1. 先认清四种不同的“状态”

1. **Unity 序列化配置**：场景、Prefab 和 ScriptableObject 中的引用、位置、图片、音频、剧情与参数，是每次加载场景的初始状态。
2. **当前场景运行状态**：生命、开关着的感官、箱子位置、压力板占用、天气、蓄力中间进度、字幕队列、对话阶段等，由各组件持有。
3. **本地 JSON 进度**：只保存检查点、已解锁感官及五种永久结果，不是完整世界快照。
4. **进程内跨场景意图和偏好**：`SaveSession` 暂存启动意图/当前槽号；`AudioPreferences` 使用 `PlayerPrefs` 独立保存音量。

本项目没有 SQL 数据库、服务端玩家表、角色背包库，也没有 Unity Entities/DOTS 的 ECS 存档层。下面的 ER 图表示**实际 JSON 数据与 Unity 组件之间的逻辑关系**；`PK/FK` 只是解释身份/引用的标记，没有数据库约束在后台执行。实际持久化类名是 `SaveRepository`、`SaveSession`，不是 `SaveSlotStorage` 或 `GameSession`。

## 2. 存档 ER 图与字段字典

```mermaid
erDiagram
    SAVE_DATA {
        int Version "当前只接受 1"
        int Slot PK "1 到 3"
        string ScenePath FK "Unity 场景资源路径"
        string CheckpointId FK "目标 SaveIdentity.Id"
        string CheckpointName "仅给选槽界面显示"
        string SavedUtc "UTC ISO 8601 字符串"
        int UnlockedSenses "四感官位掩码 0 到 15"
    }
    SAVED_WORLD_OBJECT {
        string Id FK "所在存档中的场景身份"
        bool DoorUnlocked
        bool ChargeCompleted
        bool PickupCollected
        bool CheckpointActivated
        bool DialogueCompleted
    }
    SCENE_ASSET {
        string path PK "场景配置，不在 JSON 内展开"
    }
    SAVE_IDENTITY {
        string Id PK "场景内唯一且非空"
    }
    CHECKPOINT_TRANSFORM {
        Vector3 position "读取场景当前配置"
        Quaternion rotation "定位只使用 Z 轴旋转"
    }
    DOOR {
        bool IsPermanentlyUnlocked
    }
    DUAL_PLATE_CHARGE {
        bool IsCompleted
    }
    SENSE_PICKUP {
        SenseKind Sense
        bool IsCollected
    }
    RESPAWN_POINT_TRIGGER {
        bool IsActivated
    }
    DIALOGUE_TRIGGER {
        bool IsCompleted
    }
    SCENE_ASSET ||--o{ SAVE_DATA : "由 ScenePath 引用"
    SCENE_ASSET ||--o{ SAVE_IDENTITY : "场景中承载"
    SAVE_DATA ||--o{ SAVED_WORLD_OBJECT : "Objects 数组"
    SAVE_IDENTITY ||--o{ SAVE_DATA : "被选为 CheckpointId"
    SAVE_IDENTITY ||--o{ SAVED_WORLD_OBJECT : "由 Id 解析"
    SAVE_IDENTITY ||--o| CHECKPOINT_TRANSFORM : "可作为重生目标"
    SAVE_IDENTITY ||--o| DOOR : "同 GameObject 可选组件"
    SAVE_IDENTITY ||--o| DUAL_PLATE_CHARGE : "同 GameObject 可选组件"
    SAVE_IDENTITY ||--o| SENSE_PICKUP : "同 GameObject 可选组件"
    SAVE_IDENTITY ||--o| RESPAWN_POINT_TRIGGER : "同 GameObject 可选组件"
    SAVE_IDENTITY ||--o| DIALOGUE_TRIGGER : "同 GameObject 可选组件"
```

图中 `CHECKPOINT_TRANSFORM` 是担任检查点的场景 Transform 角色，不是一个新 C# 类型。每个 `SaveIdentity` 的 GameObject 实际都有 Transform，但只有被 `CheckpointId` 选中的身份才用于本次读档定位。一个身份可同时包含多种受支持组件，五个布尔字段不是互斥枚举。`SavedWorldObject` 的逻辑键是在某份存档中的 `Id`；同一个场景身份可出现在多个槽位里。

字段定义来自 [SaveData.cs](../Assets/Scripts/World/SaveData.cs)：

| 字段 | 写入来源 | 读档用途与边界 |
| --- | --- | --- |
| `Version = 1` | 类初始值 | `SaveRepository.ReadFile` 只接受 1，没有迁移器 |
| `Slot` | `SaveToSlot(slot)` | 只接受 1、2、3，内容必须与读取槽号一致 |
| `ScenePath` | `gameObject.scene.path` | 必须等于实际加载后的场景路径；选槽界面也检查 `_gameScene` |
| `CheckpointId` | `CurrentRespawnPoint` 上的 `SaveIdentity.Id` | 必须在本场景身份字典中找到；没有位置字符串回退 |
| `CheckpointName` | 检查点组件的 `name` | UI 显示，不用于定位；改名一般不改变身份 |
| `SavedUtc` | `DateTime.UtcNow.ToString("O")` | 读时需可解析，菜单以 `ToLocalTime()` 显示 |
| `UnlockedSenses` | `(int)_senses.Unlocked` | 合法位：视觉 1、听觉 2、触觉 4、嗅觉 8；恢复后全部关闭 |
| `Objects` | 遍历已登记的场景身份 | 只收录至少一个结果为 true 的记录；其余依赖新载入场景的初始值 |
| `DoorUnlocked` | `Door.IsPermanentlyUnlocked` | 调用 `UnlockPermanently()`；普通压板打开的门不会因此保存 |
| `ChargeCompleted` | `DualPlateCharge.IsCompleted` | 调用 `RestoreCompleted()`；不保存 0～1 的中间蓄力进度 |
| `PickupCollected` | `pickup.IsCollected && senses.IsUnlocked(pickup.Sense)` | 只保存已实际提交能力的拾取结果；调用 `RestoreCollected()` 隐藏拾取物 |
| `CheckpointActivated` | `RespawnPointTrigger.IsActivated` | 调用 `RestoreActivated()`，不再消耗一次性检查点触发 |
| `DialogueCompleted` | `DialogueTrigger.IsCompleted` | 调用 `RestoreCompleted()`，仅恢复区域剧情完成令牌 |

下面只说明文件形状，ID 是占位示例，不能直接当作可载入档案：

```json
{
  "Version": 1,
  "Slot": 1,
  "ScenePath": "Assets/Scenes/GameScenes.unity",
  "CheckpointId": "示例-场景中已存在的稳定ID",
  "CheckpointName": "Player Respawn Point",
  "SavedUtc": "2026-10-22T06:00:00.0000000Z",
  "UnlockedSenses": 3,
  "Objects": [
    {
      "Id": "示例-视觉拾取物的稳定ID",
      "DoorUnlocked": false,
      "ChargeCompleted": false,
      "PickupCollected": true,
      "CheckpointActivated": false,
      "DialogueCompleted": false
    }
  ]
}
```

### 2.1 文件位置、备份与校验

[SaveRepository.cs](../Assets/Scripts/World/SaveRepository.cs) 的默认目录为 `Path.Combine(Application.persistentDataPath, "Saves")`。文件为 `slot-1.json` 到 `slot-3.json`，各自有可选 `.bak` 与写入中的 `.tmp`。`persistentDataPath` 由 Unity 和目标平台决定，不能写死成本工程目录。Editor 隔离检查可通过 `EditorTestDirectory` 改用独立目录。

写入顺序是：创建目录 → 写完整 `.tmp` → 用同一 `ReadFile` 重新解析校验 → 已有正式档时 `File.Replace(temporary, path, path + ".bak")`，否则 `File.Move`。读取先尝试正式档，失败再尝试备份；备份成功时返回“已恢复备份”。`Exists` 只判断正式或备份文件是否存在，**不代表内容有效**。

文件层校验包括版本、槽号、场景/检查点字符串非空、`Objects` 非 null、感官掩码没有四种以外的位、时间可解析、每条记录和 ID 非空。场景层随后验证每个 ID 仍存在且 true 字段所需组件仍存在。这里没有加密、云同步、任意版本迁移或任意世界对象的通用序列化。

`SaveIdentity._id` 是已序列化的稳定身份；改名和在层级中移动不等于换 ID。删除重建目标、丢 `.meta`、复制对象产生重复 ID，都可能破坏原存档映射。`GameSaveController.Awake` 发现当前场景任何空 ID/重复 ID 会令 `_valid=false`，拒绝保存/恢复。检查点自身也必须带身份。[SaveIdentity.cs](../Assets/Scripts/World/SaveIdentity.cs)

## 3. 存档 UML：谁拥有数据，谁执行场景恢复

```mermaid
classDiagram
    class SaveMenuController {
        -bool _isTitle
        -bool _busy
        +NewGame()
        +ContinueGame()
        +SaveGame()
        +ConfirmOverwrite()
        +ReturnToTitle()
        +HandleBack() bool
    }
    class SaveSession {
        <<static>>
        +int Slot
        +bool HasLaunchRequest
        +SaveData PendingLoad
        +string Notice
        +Launch(slot, data, scenePath) AsyncOperation
        +SelectSlot(slot)
        +FinishLaunch()
        +ReturnToTitle(scenePath)
    }
    class SaveRepository {
        +int SlotCount = 3
        +Local SaveRepository
        +Exists(slot) bool
        +TryRead(slot, out data, out message) bool
        +TryWrite(data, out message) bool
    }
    class GameSaveController {
        -bool _dirty
        -bool _ready
        -bool _valid
        -Dictionary _identities
        +string LastMessage
        +StatusChanged
        +SaveToSlot(slot) bool
        -OnGameplayStarted()
        -Restore(data, out error) bool
    }
    class SaveData {
        +int Version
        +int Slot
        +string ScenePath
        +string CheckpointId
        +int UnlockedSenses
        +SavedWorldObject[] Objects
    }
    class SaveIdentity {
        -string _id
        +string Id
    }
    class LevelFlow {
        +Phase CurrentPhase
        +GameplayStarted
    }
    class PlayerRespawn {
        +Transform CurrentRespawnPoint
        +CheckpointChanged
        +RestoreCheckpoint(destination) bool
    }
    class SenseController {
        +SenseKind Unlocked
        +Changed
        +RestoreUnlocked(unlocked)
    }
    SaveMenuController --> SaveRepository : 读槽位摘要
    SaveMenuController --> SaveSession : 启动与返回标题
    SaveMenuController --> GameSaveController : 手动保存
    SaveSession o-- SaveData : PendingLoad
    SaveRepository ..> SaveData : JsonUtility 读写
    GameSaveController ..> SaveRepository : 写完整快照
    GameSaveController --> SaveIdentity : 场景身份字典
    GameSaveController --> LevelFlow : 订阅 GameplayStarted
    GameSaveController --> PlayerRespawn : 检查点及恢复
    GameSaveController --> SenseController : 解锁结果
```

`SaveSession` 不引用场景中的 GameObject，不是 `DontDestroyOnLoad` 的超级管理器。它只保存槽号、`PendingLoad`、`HasLaunchRequest`、失败通知，在 `SubsystemRegistration` 清静态状态。真正加载后，由新场景的 `LevelFlow` 和 `GameSaveController` 消费该意图。[SaveSession.cs](../Assets/Scripts/World/SaveSession.cs)、[GameSaveController.cs](../Assets/Scripts/World/GameSaveController.cs)

### 3.1 新游戏、继续、另存与自动保存

- **新游戏**：标题的 `NewGame()` 以槽号 0、`data=null` 启动，重载游戏场景，播放完整开场。首次手动保存才绑定 1～3 槽，不立即占用或覆盖旧槽。
- **继续**：先解析选中的槽，场景路径匹配后才 `Launch(slot,data,...)`。`LevelFlow.Awake` 看到 `PendingLoad != null` 会跳过开场；`GameplayStarted` 后恢复。
- **手动保存/另存**：暂停内打开三槽界面；目标槽正式档或备份任一存在都需覆盖确认。成功后 `SaveSession.SelectSlot(slot)`，后续自动保存跟随该槽。
- **自动保存**：监听 `CheckpointChanged`、感官 `Changed` 中的“解锁状态改变”、`Door.PermanentlyUnlocked`、`DualPlateCharge.Completed`、`DialogueTrigger.Completed`。事件仅 `_dirty=true`，`LateUpdate` 合并成完整快照。
- **返回标题**：未绑定槽直接返回；已有槽先 `SaveToSlot`，成功才离开。保存失败保留当前页面和状态。
- **退出程序**：`GameSaveController.OnApplicationQuit` 在 `_ready && Slot>0` 时尝试保存；标题退出按钮另行 `AudioPreferences.Flush()`。强杀进程与系统异常终止不能视为一定触发此回调。

普通切换感官只改变 `Enabled`，不会作为新的持久化进度反复写盘。检查点提交回调先消耗 `RespawnPointTrigger` 的 `_activated`，再发 `CheckpointChanged`，保证一次快照同时包含检查点和触发令牌。拾取动画尚未提交解锁时，即使拾取物临时隐藏，`PickupCollected` 也不会误保存为成功。

```mermaid
sequenceDiagram
    participant R as 玩法组件
    participant S as GameSaveController
    participant SS as SaveSession
    participant J as SaveRepository
    participant FS as 本地文件
    R->>S: CheckpointChanged / PermanentlyUnlocked / Completed / Changed
    S->>S: MarkDirty()
    Note over S: LateUpdate 且 ready、dirty、Slot 不为 0
    S->>SS: 读取当前 Slot
    S->>S: SaveToSlot：采样检查点、解锁与 true 结果
    S->>J: TryWrite(SaveData)
    J->>FS: 写 slot-N.json.tmp
    J->>FS: 重新读取并校验临时文件
    alt 已有正式档
        J->>FS: File.Replace 并保留 .bak
    else 首次写入
        J->>FS: File.Move 成为正式档
    end
    J-->>S: bool + message
    opt 保存成功
        S->>SS: SelectSlot(N)
    end
    S-->>R: StatusChanged(message)
```

实现边界：`LateUpdate` 在调用保存前先清 `_dirty`，失败不会每帧自动重试；之后需新事件、手动保存或正常退出再次尝试。文件可解析也不代表内容与新场景兼容。`Restore` 先检查所有记录，再恢复感官/机关，最后 `RestoreCheckpoint`；若失败会通过 `Notice` 返回标题，保持原档，不会静默跳过已不存在的 ID。

```mermaid
sequenceDiagram
    actor User as 玩家
    participant M as SaveMenuController
    participant R as SaveRepository
    participant S as SaveSession
    participant F as LevelFlow
    participant G as GameSaveController
    participant P as PlayerRespawn
    User->>M: 继续 → 选择槽位
    M->>R: TryRead(slot)
    R-->>M: SaveData 或错误
    M->>S: Launch(slot, data, gameScene)
    S->>S: Time.timeScale=1，AudioListener.pause=false
    Note over S,F: LoadSceneAsync，新场景实例初始化
    F->>S: 读取 HasLaunchRequest / PendingLoad
    F->>F: 跳过前置文字和开场，启用 World / Player
    F-->>G: GameplayStarted
    G->>G: 校验 ScenePath、检查点和全部记录组件
    alt 配置有效
        G->>G: RestoreUnlocked，恢复五种永久结果
        G->>P: RestoreCheckpoint(checkpoint)
        P->>P: 满血、全感官关闭、定位、镜头 Snap
        G->>G: ready=true，dirty=false
        G->>S: FinishLaunch()
    else 配置已变化或身份无效
        G->>S: Notice=错误并 ReturnToTitle
    end
```

## 4. 保留、重置与重新加载的精确区别

| 数据 | 普通死亡/暂停菜单重试 | 同场景过关/返回 | 退出后继续档案 | 新游戏 |
| --- | --- | --- | --- | --- |
| 玩家生命 | `Revive` 满血并开启保护 | 保留 | 满血并开启保护 | 场景初始化 |
| 已解锁感官 | 保留 | 保留 | 恢复 `UnlockedSenses` | 场景初始配置 |
| 已开启感官 | 全部关闭 | 保留 | 全部关闭 | 场景初始配置 |
| 玩家位置 | 当前检查点 | 目标落点，并成为检查点 | 当前场景中保存 ID 对应点的位置 | 原出生点/开场 |
| 旧版 `EnemyBrain` | 缓存的同场景初始姿态；`DarknessWatcher` 自行复位 | 不整体重置 | 场景重新创建 | 场景重新创建 |
| 箱子位置、普通压板、普通门信号 | 不复位整个世界 | 保留 | 场景初始状态 | 场景初始状态 |
| 永久门、蓄力完成 | 保留 | 保留 | 恢复 true 结果 | 场景初始状态 |
| 未完成蓄力进度 | 死亡清零 | 随真实板/区域规则继续 | 不保存，重新开始 | 零 |
| 拾取物已收集 | 保留 | 保留 | 恢复且隐藏 | 场景初始状态 |
| 已激活一次性检查点 | 保留 | 保留 | `CheckpointActivated` 恢复 | 未激活 |
| 已完整完成的区域对白 | 保留 | 保留 | `DialogueCompleted` 恢复 | 未完成 |
| 密码四位输入 | 终端实例仍在，保留 | 终端实例仍在，保留 | 不保存，重新创建 | 重新创建 |
| 弹丸/发射器 | 重生流程不统一清屏、不统一停止发射 | 按所属关卡激活规则 | 不保存已有弹丸 | 新场景状态 |
| 嗅觉动态轨迹 | 不整体清空，位移会断线 | 传送断开采样 | 不保存 | 新场景状态 |
| `RespawnHint` 死亡计数、`ScreenTextTrigger._played` | 本场景实例保留 | 本场景实例保留 | 无 JSON 字段，不恢复 | 重置 |
| 音量设置 | 保留 | 保留 | 独立 PlayerPrefs | 保留 |

这里的“永久”指该组件实例本局保持、且支持的结果可由 JSON 恢复；不是向 Prefab 或场景资产写回运行时变量。`DialogueCompleted` 只覆盖挂 `DialogueTrigger` 的区域令牌，不等于自动保存所有 NPC 会话、章节自定义脚本和结局阶段。[Door.cs](../Assets/Scripts/World/Door.cs)、[DualPlateCharge.cs](../Assets/Scripts/World/DualPlateCharge.cs)、[PasswordTerminal.cs](../Assets/Scripts/World/PasswordTerminal.cs)、[RespawnHint.cs](../Assets/Scripts/World/RespawnHint.cs)

## 5. 重生、检查点与关卡传送

五个主关卡的普通来回是同一个大地图场景内移动，`LevelEnd` 引用目标 Transform，并请求同一套 `PlayerRespawn`。重生、换检查点、位移循环和关卡传送是不同 API，不应互相代替。

| API | 检查点改变 | 立即移动 | 生命/感官 | 可选过渡 |
| --- | --- | --- | --- | --- |
| `TrySetRespawnPoint(player,destination)` | 是 | 否 | 保留 | 无，同步入口 |
| `TryActivateCheckpoint(player,destination,committed)` | 是 | 否 | 保留 | `RespawnTransition` 可用时播放 |
| `TryTransfer(player,destination,source)` | 是 | 是，在提交时 | 保留 | 可播放目标点过渡/章节序列 |
| `TryRelocate(player,destination)` | 否 | 是 | 保留，连速度也保留 | 无，用于矩形循环等 |
| `RestoreCheckpoint(destination)` | 是 | 是 | 满血、感官全关 | 不播死亡或检查点过渡 |
| `TryRetry()` | 否 | 经死亡事件回当前点 | 满血、感官全关 | 复用死亡链，过滤死亡旁白/声音 |

`CanChangeCheckpoint` 检查组件启用、玩家身份、存活、刚体模拟、目标同场景且不是玩家子物体，以及同帧传送保护。`LevelEnd`/`RespawnPointTrigger` 同时检查碰撞体此刻真实重叠，防止旧位置残留的 Trigger 回调产生连锁传送。落点内的出口记录到 `_arrivalEnds`；必须真正离开再进入才允许返回。

```mermaid
classDiagram
    class PlayerRespawn {
        +bool IsRespawning
        +bool IsTransitioning
        +bool IsRetrying
        +int PositionRevision
        +CheckpointChanged
        +TryRetry() bool
        +TryTransfer(player, destination, source) bool
        +TryActivateCheckpoint(player, destination, committed) bool
        +TryRelocate(player, destination) bool
        +RestoreCheckpoint(destination) bool
        -CommitCheckpoint(destination, committed)
        -CommitTransfer(destination)
        -CompleteRespawn()
    }
    class Health {
        +int CurrentHealth
        +bool IsDead
        +DamageSource LastDamageSource
        +Damaged
        +Died
        +Revived
        +TryApplyDamage(amount, protectionSeconds, source) bool
        +TryEndLife() bool
        +Revive(protectionSeconds)
    }
    class LevelEnd
    class RespawnPointTrigger {
        +bool IsActivated
        +RestoreActivated()
    }
    class RespawnTransition {
        +bool PlayTransition
        +string[] Messages
        +Sprite Background
    }
    class CheckpointTransitionPresenter {
        +bool IsReady
        +Cover(config) IEnumerator
        +ShowMessages(config, messages) IEnumerator
        +Reveal(config) IEnumerator
        +Clear()
    }
    class CheckpointTransferSequence {
        <<abstract>>
        +CanPlay(source) bool
        +bool FinishedNormally
        +OnStarted(source)
        +PlayBeforeCommit(source) IEnumerator
        +OnCommitted(source)
        +ResolveMessages(source, fallback)
        +Clear()
    }
    class ICheckpointTransferStory {
        <<interface>>
        +OnTransferCommitted(source)
        +GetTransferMessages(source, fallback)
    }
    class DeathTextRelay {
        +bool BlocksRespawn
        +bool IsBlackScreenActive
    }
    LevelEnd --> PlayerRespawn : TryTransfer
    RespawnPointTrigger --> PlayerRespawn : TryActivateCheckpoint
    PlayerRespawn --> Health : Died / Revive
    PlayerRespawn --> RespawnTransition : 目标点配置
    PlayerRespawn --> CheckpointTransitionPresenter : 过渡表现
    PlayerRespawn --> CheckpointTransferSequence : 可选前置演出
    CheckpointTransferSequence --> ICheckpointTransferStory : 仅成功落地通知
    PlayerRespawn --> DeathTextRelay : 等待 BlocksRespawn
    DeathTextRelay --> Health : 按真实死因显示
```

### 5.1 一次真正死亡的时序

```mermaid
sequenceDiagram
    participant Danger as 怪物/弹丸/区域
    participant H as Health
    participant P as PlayerRespawn
    participant D as DeathTextRelay
    participant S as SenseController
    participant C as PlayerCameraFollow
    participant Feedback as 伤害表现监听器
    Danger->>H: TryApplyDamage(amount, protection, source)
    H->>H: 检查暂停、无敌、重复死亡，实际扣血
    H-->>Feedback: Damaged(actualDamage, source)
    H-->>P: Died
    P->>P: IsRespawning=true，关闭玩家控制/刚体模拟
    P->>S: 关闭所有已解锁感官
    P->>P: 冻结登记的旧版怪物，启动 WaitAndRespawn
    H-->>D: 同一 Died 事件
    opt 指定死因且黑场 UI 可用
        D->>D: 持有暂停，BlocksRespawn=true，播放黑场文字
        D->>D: 文字完整结束，BlocksRespawn=false
    end
    P->>P: 死亡延迟结束且不被文字阻挡
    P->>P: Teleport 到检查点，PositionRevision++
    P->>P: 回置缓存怪物，断开嗅觉采样
    P->>H: Revive(protectionSeconds)
    P->>C: SnapToTarget()
    P->>P: 恢复模拟、控制，IsRespawning=false
    opt 黑场演出仍持有画面
        D->>D: 显露场景并恢复进入前时间/音频状态
    end
```

`Died` 的订阅者顺序受组件订阅先后影响，上图分开画出两条消费者职责，不意味着 `Health` 在内部显式指定某个监听器。`GameplayAudioDirector` 用执行顺序 -90 先订阅，以便在重生关闭听觉前采样当次死亡声音许可。`Damaged` 先于 `Died`，主动 `TryEndLife` 不产生 `Damaged`。

普通死亡不统一设置 `Time.timeScale=0`；玩家与旧版怪物暂时停用，箱子/弹幕仍可继续模拟。指定死因 `Projectile`、`StoneAngel`、`SnowGuard`、`SnowLost` 的 `DeathTextRelay` 可以另外持有黑场暂停；因此这几种死亡延迟用 `WaitForSecondsRealtime`，其余用缩放时间。主动重试的 `IsRetrying` 只在同步 `TryEndLife`/`Died` 调用期间置 true，让声音和字幕监听器识别并过滤表现。[PlayerRespawn.cs](../Assets/Scripts/Player/PlayerRespawn.cs)、[Health.cs](../Assets/Scripts/World/Health.cs)、[DeathTextRelay.cs](../Assets/Scripts/UI/DeathTextRelay.cs)

### 5.2 有章节演出的传送时序

```mermaid
sequenceDiagram
    participant E as LevelEnd
    participant P as PlayerRespawn
    participant U as CheckpointTransitionPresenter
    participant Q as CheckpointTransferSequence
    participant Story as ICheckpointTransferStory
    participant Save as GameSaveController
    E->>P: TryTransfer(player, destination, this)
    P->>P: 占入口 IsTransitioning，停止移动，持有暂停
    P->>Q: OnStarted(source)，仅已接受时
    P->>U: Cover(settings)
    P->>Q: PlayBeforeCommit(source)，如配置可用
    P->>P: 复查对象、存活、FinishedNormally、CanPlay
    alt 完整成功
        P->>P: CommitTransfer：检查点、位置、镜头与触觉刷新
        P-->>Save: CheckpointChanged
        P->>Q: OnCommitted(source)
        Q->>Story: OnTransferCommitted(source)
        P->>Q: ResolveMessages(source, fallback)
        P->>U: ShowMessages → Reveal
    else 中途失效或取消
        Note over P,Story: 不提交传送，不通知成功落地
    end
    P->>P: EndCheckpointTransition：Clear 并恢复原暂停状态
```

`CheckpointTransferSequence` 的具体关卡子类与 `ICheckpointTransferStory` 实现由关卡文档说明。这里的抽象只让原 `PlayerRespawn` 保持暂停、提交和清理职责。`RespawnTransition.Chapter03Entrance` 是仍存在的可选兼容入口；源码存在并不证明当前场景仍接入该过场，最新项目规范已移除二至三入口狐狸演出。

`PositionRevision` 在重生、传送、普通瞬移时递增；动画、脚步等消费者可据此拒绝把瞬移距离当成步行。`Teleport` 同步 Rigidbody2D/Transform，清速度并 `ScentTrailEmitter.BreakTrail()`；`TryRelocate` 另外还原进入前线速度/角速度。`OnDisable` 停协程、归还过渡占用并完成必要重生，避免留下冻结状态。

## 6. 暂停所有权与输入门控

当前代码没有一个全局 `PauseService` 或嵌套令牌栈。不同流程采用“进入前快照 → 持有 → 退出恢复”的模式，结合 `Time.timeScale > 0` 和流程自身状态避免普通入口叠加。因此新增界面必须沿用已有入口，不能自己在任意回调里把 `Time.timeScale` 写成 1。

| 持有者/表现组件 | 何时暂停与恢复 | 时间推进/输入入口 |
| --- | --- | --- |
| `PauseMenuController` | `Open` 保存原 timeScale/Listener 状态，`Resume` 恢复；禁用时 Resume | Esc 统一分配；保存/设置面板不再自行争夺暂停 |
| `PasswordPanel` | `Open` 成功后 timeScale=0、Listener 暂停，`Close`/死亡/禁用归还 | 暂停中读 Enter、数字拖动/滚轮；数据留在终端 |
| `DialogueFlow` | `AcquirePause` 暂停，完整结束或 `Cancel` 归还；只隐藏 Canvas | 自己在暂停中读 E；`Advance` 同帧只接受一次 |
| `SenseUnlockFlow` | 成功接管首次拾取演出后暂停；完成、失败、死亡、禁用归还 | 表现用未缩放时间，玩家普通感官按钮不可插入 |
| `PlayerRespawn` 检查点过渡 | `TryBeginCheckpointTransition` 持有，`EndCheckpointTransition` 归还 | 前置演出/遮幕/字幕用未缩放时间；原流程独占提交 |
| `DeathTextRelay` 黑场 | 指定死因且可播放文字时持有；完成重生后的显露或禁用归还 | `BlocksRespawn` 协调字幕与原重生协程 |
| `OpeningPrelude` | 只设置 `PreludeBlocked`，没有全局暂停 | `unscaledDeltaTime` 推黑幕/前置文字；开场控制器被门控 |
| `ScreenTextPresenter` | 不持有暂停、不管理玩家组件 | `unscaledDeltaTime`，所以普通字幕可跨暂停/重生继续 |
| `CheckpointTransitionPresenter` | 只画背景与文字 | 用 generation 令牌取消旧协程；暂停归 PlayerRespawn |
| `AudioSettingsPanel` | 无暂停所有权 | 标题或暂停菜单决定当前世界状态 |

### 6.1 Esc 的真实优先级

[PauseMenuController.cs](../Assets/Scripts/UI/PauseMenuController.cs) 执行顺序为 -300。`HandleEscape()` 按以下次序分配：

1. 已开暂停菜单时，让 `SaveMenuController.HandleBack` 先取消覆盖确认、关闭设置、关闭槽位面板。
2. 暂停菜单已开且没有子面板可退时 `Resume()`。
3. 密码面板已开时 `PasswordPanel.Close()`。
4. **仅 timeScale>0 的旧会话**会调用 `InteractionController.EndConversation()`。
5. 尝试 `Open()`；`CanOpen` 要求玩家可切感官、存活、没有密码/对话。

需要按当前代码理解一个细节：已接入 `DialogueFlow` 的新会话把 timeScale 置 0，`NpcDialogueView.Close()` 在 `_flow != null` 时也不取消。它们要求用 E/点击逐句读完；Esc 不会强行跳过这类剧情。旧规范中“Esc 先结束对话”的早期概括不能代替这一实际条件。死亡、禁用和外部 `Cancel()` 仍会清理并归还暂停。

### 6.2 键盘、HUD 与手机最终走同一玩家规则

```mermaid
flowchart LR
    Keys[Input Manager / WASD / Shift / E] --> Reader[PlayerInputReader.ReadFrame]
    Joy[MobileJoystick] -->|SetVirtualMove| Reader
    Action[MobileContextActionButton] -->|QueueInteract / SetVirtualSprint| Reader
    Reader --> Controller[PlayerController.Update]
    HUD[SenseToggleButton.Toggle] -->|TryToggleSense| Controller
    Controller -->|CanToggleSenses| Senses[SenseController.TryToggle]
    Controller -->|HandleInput| Interaction[InteractionController]
    Controller -->|CanReceiveMovementInput| Motor[ActorMotor2D]
    Motor --> Physics[Rigidbody2D / FixedUpdate]
    Interaction --> Dialogue[DialogueFlow]
    Interaction --> Password[PasswordPanel]
    MobileView[MobileControlsView] -->|焦点/暂停/安全区/释放手势| Joy
    MobileView --> Action
```

- `PlayerInputReader.CanReadInput` 要求自身启用、有焦点且 timeScale>0；每帧混合键盘和虚拟方向，交互队列消费一次。
- `PlayerController.CanReceiveMovementInput` 再排除对话；`CanToggleSenses` 要求 `_allowSenseSwitching`、玩家/输入/感官组件有效且 timeScale>0。结局可关闭感官切换许可。
- 感官 HUD 只显示已解锁且当前可用的子按钮；控制器留在常驻槽位，才能在恢复后重新显示。[SenseToggleButton.cs](../Assets/Scripts/UI/SenseToggleButton.cs)
- 手机动作键有 `None/Interact/Sprint/Cancelled` 手势：按下时若有真实交互候选只排队交互，否则按住疾跑；跑进范围只停止疾跑，必须松开重按才触发交互。
- 暂停、对话、死亡、失焦、App 后台、禁用会释放虚拟方向/疾跑/排队交互；恢复时不恢复旧手指状态。`MobileControlsView` 适配 `Screen.safeArea`，不直接移动玩家。

## 7. 字幕、对白和首次解锁的分层

### 7.1 文字不是同一套状态机

| 模块 | 数据来源 | 显示与完成语义 |
| --- | --- | --- |
| `ScreenTextPresenter` | `Show(text,priority)` | 普通 priority=0 排队；高优先级先 Clear；默认整句出现，按阅读时长停留/淡出 |
| `ScreenTextCue` | Inspector 单条文字 | `TryPlay()` 或 `TryPlayQuoted()`；只转交 Presenter |
| `ScreenTextTrigger` | `ScreenTextCue` 引用 | 实际第一次进入触发；`_once/_played` 仅本场景运行时令牌 |
| `DialogueFlow` | NPC 的 `DialogueLine[]` 或 `DialogueTrigger` 的区域独白 | 暂停、镜头、逐句推进；完整结束才 `region.MarkCompleted()` |
| `NpcDialogueView` | Flow 主动调用 `ShowLine` | TMP 逐字，用未缩放时间；E/点击先补完本句，再推进下一句 |
| `SingingNpcPromptView` | `InteractionController` 已选候选 | 指定 NPC 上方短提示，不决定可交互资格 |
| `SmellHintPresenter` | 最近的可见 `ScentMarker` | 淡文字、无输入捕获、无暂停；切线索先淡出旧句 |

`ScreenTextPresenter` 公开事件为 `MessageBegan(string,int)`、`MessageEnded(int,bool)`、`CharacterRevealed(char,int)`。`bool completed` 区分自然结束与被 Clear；`HasPendingMessages` 包含播放中和待播队列，不能只看 `IsShowing` 判定所有字幕已结束。默认 `_revealWholeMessage=true` 时不会发逐字音效事件；`ConfigureWholeLineFade` 可让整句淡入/停留/淡出。

`NarrativeQuotation.Wrap` 保留全角括号包围的内心独白，去掉外层英文双引号后补中文引号，已有中文引号不重复；它不全局改按钮、机器诊断或漫画内文字。[ScreenTextPresenter.cs](../Assets/Scripts/UI/ScreenTextPresenter.cs)、[DialogueFlow.cs](../Assets/Scripts/World/DialogueFlow.cs)、[NpcDialogueView.cs](../Assets/Scripts/UI/NpcDialogueView.cs)、[NarrativeQuotation.cs](../Assets/Scripts/UI/NarrativeQuotation.cs)

### 7.2 首次解锁 UML 与提交时机

```mermaid
classDiagram
    class SensePickup {
        +SenseKind Sense
        +bool IsCollected
        +string[] UnlockMessages
        +RestoreCollected()
        +RestoreAfterCanceledUnlock()
    }
    class SenseUnlockFlow {
        +bool IsPresenting
        +TryBegin(pickup, kind, enableOnPickup) bool
        -Commit()
        -RollBack()
        -RestorePause()
    }
    class SenseUnlockPresentation {
        +Step CurrentStep
        +bool IsPlaying
        +bool FinishedNormally
        +RevealWorld
        +SymbolDrawingStarted
        +SymbolDrawingCompleted
        +Started
        +Completed
        +Play(index, messages) bool
        +PlayReverse(index) bool
        +Cancel()
        +Evaluate(index, elapsed)
    }
    class Level01VisionCgSequence
    class SymbolStrokeReveal {
        +SetProgress(progress, opacity)
    }
    class SenseController
    SensePickup --> SenseUnlockFlow : 请求首次拾取
    SenseUnlockFlow --> SenseUnlockPresentation : 开始与完成
    SenseUnlockFlow --> SenseController : 唯一提交能力
    SenseUnlockFlow --> SensePickup : 未提交取消则回滚
    SenseUnlockPresentation --> SymbolStrokeReveal : 纯笔画表现
    SenseUnlockPresentation --> Level01VisionCgSequence : 可选视觉 CG
    SenseUnlockPresentation ..> SenseUnlockFlow : RevealWorld / Completed
```

演出步骤为 `Blackout → Text → Symbol → Awakening`，首次视觉可切到 `VisionCg`；可编辑时间线可选择跳过旧拾取前奏或视觉符号。`SenseUnlockPresentation` 临时禁用 Canvas 的显示与明确的纯表现 overlay，不停用其底下的流程脚本。`SenseUnlockFlow` 持有待提交拾取和暂停，在 `RevealWorld` 或正常完成回退点 `Commit()`，只解锁本次感官，并按拾取配置开启它；失败且未提交会让原拾取物恢复。

注意符号数组顺序是 **视觉、听觉、嗅觉、触觉**（index 0～3），与数字键 **1 视觉、2 听觉、3 触觉、4 嗅觉** 以及 `SenseKind` 位值顺序不同。`PlayReverse` 供结局放弃能力时复用符号倒放，不自行提交解锁，不播放正向觉醒，也不会发送正向符号开始/绘满反馈。[SenseUnlockFlow.cs](../Assets/Scripts/World/SenseUnlockFlow.cs)、[SenseUnlockPresentation.cs](../Assets/Scripts/UI/SenseUnlockPresentation.cs)

## 8. 开场体系与真正的玩法交接

开场相关大部分类型虽位于 `Assets/Scripts/Opening`，命名空间仍为 `Perception.World`；按目录找类时不要误以为一定是 `Perception.Opening`。

```mermaid
stateDiagram-v2
    [*] --> FadeIn
    FadeIn --> Waiting: 淡入时间结束
    Waiting --> Rising: 已松开且再次按住 W/屏幕
    Rising --> Waiting: 未达限高就松开，回到起点
    Rising --> Recoil: 达限高且少于 4 次
    Recoil --> Waiting: 弹簧回落收敛
    Rising --> Breaking: 第 4 次达到限高
    Breaking --> Ascending: 断线完成
    Ascending --> Returning: 旧路径飞行后半程
    Returning --> Settled: 旧路径终点
    Settled --> [*]
```

这是纯计算类 `OpeningSequenceState` 的阶段图。正式配置若 `_useReferenceFlight=true`，`OpeningSequenceController` 在第一次进入 `Ascending` 后改由 `ReferenceFlightPose` 的 52 秒确定性轨迹驱动，不能把旧路径的 28 秒/150 单位误认成当前所有配置。参考轨迹终点为 180 单位，4 秒先离环、后续拉远/巡航/收近，最后速度与靠墙衔接。`OpeningSequenceState.Step` 把单次 dt 限在 0.25 秒内并细分为 1/120 秒，避免不同帧率下回弹差异过大。

```mermaid
flowchart TD
    Launch[新游戏或继续意图] --> LF[LevelFlow.Awake]
    LF -->|新游戏| Prelude[OpeningPrelude.Prepare true]
    Prelude --> Diagnostic[诊断文字 → 独白 → 黑幕淡出]
    Diagnostic --> Opening[解除 PreludeBlocked]
    Opening --> State[OpeningSequenceController / 四次挣脱]
    State --> Flight[参考飞行或旧路径]
    Flight --> Ready[IsReadyForHandoff]
    LF -->|继续存档 / Skip Opening| Skip[SkipToGameplay]
    Ready --> Handoff[ReleaseTo / 启用 World 与 Player / 镜头跟随]
    Handoff --> Wall[自动 ApproachWall]
    Wall --> Contact[ContactPause 或 6 秒超时]
    Contact --> Play[Playing / 启用 PlayerController]
    Skip --> Play
    Play --> Event[GameplayStarted / GameSaveController 恢复]
```

`LevelFlow` 的 `Opening/ApproachWall/ContactPause/Playing` 与 `OpeningSequenceState` 的八个阶段是两层状态机，名字相近但职责不同。`LevelFlow.Awake` 暂时禁用整个 World 与玩家对象，开场终点按场景中玩家出生点对齐；它不搬动关卡布局。交接时先启用对象，再锁定镜头跟随偏移，随后自动靠原墙，撞到指定墙或超时才启用玩家控制。[LevelFlow.cs](../Assets/Scripts/World/LevelFlow.cs)

`OpeningPrelude` 有独立诊断/叙述 Presenter、黑幕与一个复用的底部提示。等普通字幕队列完全空闲后再等 `_hintDelay`（默认 2 秒）显示 W；实际开始挣脱后隐藏。同一底部标签用于首次视觉关/开教学，继续存档不补播已有能力教学。`Prepare` 发现前置文字或父对象被禁用时会跳过阻挡，避免永久卡开场；项目要求常驻 `50_UI 界面` 开启。

`OpeningTextCues.Entry` 依实际 `Moment` 或 `ReferenceFlightTime` 单次触发，前置黑幕未解除不播放旧开场字幕；跳过开场不闪出字幕。`OpeningSuspendedDiamond` 只生成菱形/双环/五条抽象悬线，`OpeningThreadDynamics` 只模拟表现用线段，均不代表五种实际感官。`OpeningSymbolSequence`、`FlightGuideVisual` 按外部时间画世界空间图形，不改变感官解锁或镜头规则。

`DialogueCameraSequence` 属于对话镜头复用设施：单目标 Timeline 到 hold 点读对白后返程；双目标完整巡看返回后才读对白。世界暂停时用 `DirectorUpdateMode.Manual` 和未缩放时间求值；结束恢复原镜头姿态/视野及原跟随启用状态。`.Preview.cs` 是同一 partial 类的 Editor 预览扩展，不是另一套运行时镜头；保存/退预览时恢复相机。

## 9. 音频体系：世界发声、玩家听见与非空间反馈

音频的关键分界是：**世界声音事件仍存在**，玩家是否听见由听觉表现门控；音乐/菜单/演出反馈通过独立播放器处理。不能把 `SfxManager` 当作整个感知声场，也不能因关闭听觉而停掉发射、唱歌或机关规则。

```mermaid
classDiagram
    class AudioCue {
        +string Id
        +AudioClip Clip
        +float Volume
        +bool Loop
        +float StartSeconds
        +float EndSeconds
        +float MinimumInterval
        +int Priority
    }
    class MusicLibrary {
        <<ScriptableObject>>
        +Resolve(id) AudioCue
    }
    class SfxLibrary {
        <<ScriptableObject>>
        +Resolve(id) AudioCue
    }
    class MusicManager {
        +string CurrentCueId
        +float MixGain
        +bool PlaybackSuppressed
        +bool IgnoreListenerPauseForDialogue
        +Play(id, fadeSeconds, ignoreListenerPause) bool
        +Stop(fadeSeconds)
    }
    class SfxManager {
        +int ActiveVoiceCount
        +bool PlaybackSuppressed
        +PlayOneShot(id, owner, hearingAllowed, ignoreListenerPause) bool
        +PlayLoop(id, owner, hearingAllowed, ignoreListenerPause) bool
        +StopOwner(owner)
        +StopAll()
    }
    class GameplayAudioDirector {
        +bool IsChapterAudioSuppressed
        +bool CanHear
        +RequestMusic(owner, cue, priority, requiresHearing, ignorePause) bool
        +ReleaseMusic(owner)
    }
    class WorldAudioRelay
    class SoundEmitter
    class SoundField
    class HearingPresenter
    class AudioPreferences {
        <<static>>
        +float Music
        +float Effects
        +Changed
        +MusicVolume(authoredGain) float
        +EffectsVolume(authoredGain, mobileCeiling) float
        +Flush()
    }
    MusicLibrary o-- AudioCue
    SfxLibrary o-- AudioCue
    MusicManager --> MusicLibrary
    SfxManager --> SfxLibrary
    GameplayAudioDirector --> MusicManager : 章节与状态选曲
    GameplayAudioDirector --> SfxManager : 真实事件短音
    WorldAudioRelay --> SoundEmitter : 箱子/蓄力/怪物真实状态
    SoundEmitter --> SoundField : 发布空间声事件
    HearingPresenter --> SoundField : 读取可听到的声源
    HearingPresenter --> AudioPreferences : 音效增益
    MusicManager --> AudioPreferences : 音乐增益
    SfxManager --> AudioPreferences : 音效增益
```

`AudioCue` 是可序列化配置，不是播放中的声部：编号、普通/可选手机 Clip、局部音量、循环、片段起终点、同 owner 同编号最小间隔、Unity 优先级。两个库按稳定字符串 `Resolve(id)`；更换音频素材不必改玩法规则。

- `MusicManager` 明确接线两个不同 AudioSource 做交叉淡化，拥有者决定选曲；`MixGain` 做对话压低，不覆盖用户音量。`IgnoreListenerPauseForDialogue` 只让配乐在会话暂停期间继续。
- `SfxManager` 使用有上限的声部池（默认 12，可配 1～32），按 owner/编号去重循环并限流。Unity 优先级数值越小越重要；满池时只抢同等或更低重要性的旧声部，同优先级选最早开始的。owner 被销毁会回收声部。
- `AudioCuePlayback` 只负责片段起止与循环，不读感官/关卡。暂停 Listener 且当前声部不忽略暂停时保留播放状态，不误判成播放完。
- `GameplayAudioDirector.RoomMusicBinding` 按明确检查点及额外检查点引用判断所属关卡，再读取真实感官状态选曲；外部音乐请求按优先级选择，不改变玩法状态。
- **开场和第一关静音**：`IsChapterAudioSuppressed` 用开场/原房间映射识别；设置两个管理器 `PlaybackSuppressed`、停止旧声并拒绝新请求，不能通过改用户滑条实现。标题覆盖层有自己的选曲条件。当前无法匹配检查点时默认 room 0，因此新检查点须登记映射。
- 首次获得符号音由 `SenseUnlockAudioFeedback` 订阅真实 `SymbolDrawingStarted/Completed`，开始充能，绘满叮一次；可以忽略 Listener 暂停/未获听觉，但**仍受管理器章节静音和用户音效滑条约束**。只有实际成功接管声音的本次演出才消费旧获得音效，防止双响。
- 世界实体、NPC 唱歌等空间音由 `SoundEmitter/SoundField/HearingPresenter` 走感知通道；`WorldAudioRelay` 根据真实刚体位移、蓄力和追逐变化发声，不因玩家关听觉就重播“开始”或“发现”。

### 9.1 音量和平台偏好 ER

```mermaid
erDiagram
    PLAYER_PREFS {
        float Perception_Audio_Music "实际 key 为 Perception.Audio.Music"
        float Perception_Audio_Effects "实际 key 为 Perception.Audio.Effects"
    }
    AUDIO_PREFERENCES {
        float Music "0 到 1，默认 0.5"
        float Effects "0 到 1，默认 0.5"
        bool UsesMobileMix
    }
    AUDIO_SOURCE {
        float volume "最终播放增益"
        bool ignoreListenerPause
    }
    PLAYER_PREFS ||--|| AUDIO_PREFERENCES : "Load / Set / Flush"
    AUDIO_PREFERENCES ||--o{ AUDIO_SOURCE : "播放器应用增益"
```

`AudioPreferences` 与三个进度槽没有归属关系，读档/新游戏不恢复另一份音量。普通平台先 clamp 素材基准音量再乘用户滑条；移动混音先把音乐基准增益乘 3.5、音效乘 2.5 并受上限限制，再乘用户滑条，距离/包络/淡化/对话压低由外层乘入。`AudioVolumeSource` 用于普通场景 AudioSource 分类，动态听觉声部在自己的表现组件中应用增益。`AudioSettingsPanel.Close` 与标题退出会 `Flush()`。[AudioPreferences.cs](../Assets/Scripts/UI/AudioPreferences.cs)

## 10. 维护时从哪里进入

| 要改的行为 | 应首先看 | 必须一起核对 |
| --- | --- | --- |
| 新游戏/继续/选槽/覆盖确认 | `SaveMenuController` | `_gameScene/_titleScene`、三槽按钮和标签、常驻控制器根 |
| JSON 增加一种永久结果 | `SaveData`、`GameSaveController` | 抓取、场景校验、恢复、脏事件、版本兼容、稳定 ID |
| 新检查点/复制可保存机关 | `SaveIdentity`、`PlayerRespawn` | ID 非空且唯一、目标同场景、音乐/发射器所属关卡映射 |
| 死亡/重试定位 | `Health`、`PlayerRespawn` | `Died/Revived` 消费者、黑场等待、箱子不复位语义 |
| 传送前漫画或落地剧情 | `CheckpointTransferSequence`、`ICheckpointTransferStory` | 只有成功落地后消费剧情次数；取消必须 Clear |
| 新对话/字幕 | `DialogueFlow` 或 `ScreenTextPresenter` | 先判断是否需要暂停/输入推进，勿把两套完成语义混用 |
| 感官首次 CG | `SenseUnlockFlow/Presentation` | 原 Flow 独占提交/暂停；视听触嗅索引与键位顺序不同 |
| 手机按钮 | `MobileControlsView/ContextActionButton/Joystick` | 只提交 PlayerInputReader，恢复后必须重新触摸 |
| 更换音频/选曲 | `AudioCue`、库、各反馈组件 | owner 清理、听觉许可、章节静音、Listener 暂停与用户滑条 |

不要禁用整个 `50_UI 界面` 或把常驻流程放进开场被禁用的 World 根；隐藏 UI 使用具体面板、Canvas 或 CanvasGroup。不要在自定义演出中另起第二套移动/生命/存档，也不要为“回档”重新覆盖整个场景文件。

## 11. 已审读脚本清单与职责索引

下表覆盖本次分工的 **UI、Audio、Opening 目录全部 C# 文件（含 Editor）**，以及表中列明的 World/Player/Senses 依赖。运行时文件按实际字段、方法、事件及清理分支阅读；Editor 文件按工具入口、写入范围和检查条件阅读。未在此列出的其它 World/AI/关卡/结局脚本不属于本篇逐文件覆盖范围，由同套架构文档的相应章节说明。

### 11.1 World / Player / Senses 的流程依赖

| 源码 | 当前职责/关键入口 |
| --- | --- |
| [SaveData.cs](../Assets/Scripts/World/SaveData.cs) | `SaveData/SavedWorldObject` 两个 JSON DTO |
| [SaveIdentity.cs](../Assets/Scripts/World/SaveIdentity.cs) | 稳定 `_id`，只读 `Id` |
| [SaveRepository.cs](../Assets/Scripts/World/SaveRepository.cs) | 三槽文件、临时写校验、备份回退 |
| [SaveSession.cs](../Assets/Scripts/World/SaveSession.cs) | 静态启动意图、当前槽、场景载入/返回 |
| [GameSaveController.cs](../Assets/Scripts/World/GameSaveController.cs) | 身份表、事件脏标记、完整快照、恢复 |
| [LevelFlow.cs](../Assets/Scripts/World/LevelFlow.cs) | 开场到靠墙到玩家接管、`GameplayStarted` |
| [LevelEnd.cs](../Assets/Scripts/World/LevelEnd.cs) | 出口实际重叠后请求 `TryTransfer` |
| [RespawnPointTrigger.cs](../Assets/Scripts/World/RespawnPointTrigger.cs) | 一次性改检查点，真正提交后才消耗 |
| [RespawnTransition.cs](../Assets/Scripts/World/RespawnTransition.cs) | 目标点过渡背景/文案/时长配置 |
| [CheckpointTransferSequence.cs](../Assets/Scripts/World/CheckpointTransferSequence.cs) | 可选前置演出抽象与 `ICheckpointTransferStory` |
| [RespawnHint.cs](../Assets/Scripts/World/RespawnHint.cs) | 检查点死亡计数与提示条件，计数不落盘 |
| [Health.cs](../Assets/Scripts/World/Health.cs) | 伤害/保护/真实死因、`Damaged/Died/Revived` |
| [Door.cs](../Assets/Scripts/World/Door.cs) | 普通信号、防夹、永久解锁的区别 |
| [DualPlateCharge.cs](../Assets/Scripts/World/DualPlateCharge.cs) | 双板授权、触觉蓄力、完成事件与死亡清零 |
| [PasswordTerminal.cs](../Assets/Scripts/World/PasswordTerminal.cs) | 本局四位输入与永久门校验 |
| [SensePickup.cs](../Assets/Scripts/World/SensePickup.cs) | 首次拾取请求、隐藏、未提交取消回滚 |
| [SenseUnlockFlow.cs](../Assets/Scripts/World/SenseUnlockFlow.cs) | 拾取演出的暂停与能力提交 |
| [DialogueFlow.cs](../Assets/Scripts/World/DialogueFlow.cs) | NPC/区域会话、暂停、镜头与完整完成 |
| [DialogueTrigger.cs](../Assets/Scripts/World/DialogueTrigger.cs) | 区域占用、视觉条件、一次访问启动锁、持久完成 |
| [ScreenTextTrigger.cs](../Assets/Scripts/World/ScreenTextTrigger.cs) | 普通区域字幕触发、多碰撞体去重 |
| [SoundField.cs](../Assets/Scripts/World/SoundField.cs) | 有容量/寿命上限的空间声音事件，独立于玩家听觉开关 |
| [SoundEmitter.cs](../Assets/Scripts/World/SoundEmitter.cs) | 实体发布/移动/停止声音事件，缺 Clip 仍保留方向信息 |
| [PlayerRespawn.cs](../Assets/Scripts/Player/PlayerRespawn.cs) | 重生、恢复、传送、循环位移、过渡所有权 |
| [PlayerController.cs](../Assets/Scripts/Player/PlayerController.cs) | 最终移动/感官/交互规则入口与失效清理 |
| [PlayerInputReader.cs](../Assets/Scripts/Player/PlayerInputReader.cs) | 旧 Input Manager + 手机虚拟意图 |
| [InteractionController.cs](../Assets/Scripts/Player/InteractionController.cs) | 就近 NPC/终端选择、遮挡与统一交互 |
| [SenseController.cs](../Assets/Scripts/Senses/SenseController.cs) | 单一感官状态入口、恢复关闭所有已解锁能力 |
| [SenseKind.cs](../Assets/Scripts/Senses/SenseKind.cs) | 四感官 flags 定义 |

### 11.2 UI 全目录

| 源码 | 当前职责/关键入口 |
| --- | --- |
| [AudioPreferences.cs](../Assets/Scripts/UI/AudioPreferences.cs) | PlayerPrefs 两种音量、手机混音校准、Changed |
| [AudioSettingsPanel.cs](../Assets/Scripts/UI/AudioSettingsPanel.cs) | Slider → 偏好，不持有暂停 |
| [AudioVolumeSource.cs](../Assets/Scripts/UI/AudioVolumeSource.cs) | 普通 AudioSource 音乐/音效分类与增益 |
| [ChargeProgressPresenter.cs](../Assets/Scripts/UI/ChargeProgressPresenter.cs) | OnGUI 显示真实 `Progress`，不依赖视觉 |
| [CheckpointTransitionPresenter.cs](../Assets/Scripts/UI/CheckpointTransitionPresenter.cs) | 遮幕/背景/专用字幕，generation 清理旧协程 |
| [CreditsPanel.cs](../Assets/Scripts/UI/CreditsPanel.cs) | 标题制作名单、动态 ScrollRect/安全区/返回焦点 |
| [DeathTextRelay.cs](../Assets/Scripts/UI/DeathTextRelay.cs) | 真实死因文案、普通字幕抢占/特殊黑场重生阻挡 |
| [GameTypography.cs](../Assets/Scripts/UI/GameTypography.cs) | 仅对显式传入的 NPC 正文/姓名施加得意体纯黑材质 |
| [MobileContextActionButton.cs](../Assets/Scripts/UI/MobileContextActionButton.cs) | 同键交互/疾跑手势，进入范围取消旧疾跑 |
| [MobileControlsView.cs](../Assets/Scripts/UI/MobileControlsView.cs) | 平台可见、焦点/暂停门控、安全区、统一释放 |
| [MobileJoystick.cs](../Assets/Scripts/UI/MobileJoystick.cs) | 独占一根手指，死区，提交虚拟方向 |
| [NarrativeQuotation.cs](../Assets/Scripts/UI/NarrativeQuotation.cs) | 旁白中文引号、内心独白括号保留 |
| [NpcDialogueView.cs](../Assets/Scripts/UI/NpcDialogueView.cs) | 立绘、姓名、逐字、继续提示和只读交互提示 |
| [PasswordDigitSlot.cs](../Assets/Scripts/UI/PasswordDigitSlot.cs) | BeginDrag/Drag/EndDrag/Scroll → 面板改数字 |
| [PasswordPanel.cs](../Assets/Scripts/UI/PasswordPanel.cs) | 模态暂停、终端引用、确认与 Opened/Closed 事件 |
| [PauseMenuController.cs](../Assets/Scripts/UI/PauseMenuController.cs) | Esc 优先级、暂停/继续/原流程重试 |
| [ProjectileHitPresenter.cs](../Assets/Scripts/UI/ProjectileHitPresenter.cs) | 真实弹丸伤害红闪/角色染色，保留旧浮字引用仅供清理，不再显示浮字 |
| [SaveMenuController.cs](../Assets/Scripts/UI/SaveMenuController.cs) | 标题/暂停三槽与覆盖确认、异步载入反馈 |
| [ScreenTextCue.cs](../Assets/Scripts/UI/ScreenTextCue.cs) | Inspector 单条提示与可选引号 |
| [ScreenTextPresenter.cs](../Assets/Scripts/UI/ScreenTextPresenter.cs) | 普通队列、优先级、整句/逐字/整句淡入三种显示 |
| [SenseToggleButton.cs](../Assets/Scripts/UI/SenseToggleButton.cs) | 感官状态到 Button Sprite Swap；点击走玩家门控 |
| [SenseUnlockPresentation.cs](../Assets/Scripts/UI/SenseUnlockPresentation.cs) | 首次黑场/字幕/符号/觉醒/视觉 CG 编排，反向符号复用 |
| [SingingNpcPromptView.cs](../Assets/Scripts/UI/SingingNpcPromptView.cs) | 指定 NPC 上方提示位置、淡入淡出，不改变候选 |
| [SmellHintPresenter.cs](../Assets/Scripts/UI/SmellHintPresenter.cs) | 最近气味标记淡文字，OnGUI，无暂停 |
| [SymbolStrokeReveal.cs](../Assets/Scripts/UI/SymbolStrokeReveal.cs) | time map + MaterialPropertyBlock 独立笔画进度，无材质复制 |
| [Editor/SmileyPixelOutlineSetup.cs](../Assets/Scripts/UI/Editor/SmileyPixelOutlineSetup.cs) | 字体图集/材质工具；保留旧类名，当前 OutlinePixels=0；不保存场景 |

### 11.3 Audio 全目录

| 源码 | 当前职责/关键入口 |
| --- | --- |
| [AudioCue.cs](../Assets/Scripts/Audio/AudioCue.cs) | 单条配置、可选手机 Clip、循环/片段/优先级/节流 |
| [AudioCueEndpoint.cs](../Assets/Scripts/Audio/AudioCueEndpoint.cs) | 显式 UnityEvent/动画事件接口，不猜测剧情触发 |
| [AudioCuePlayback.cs](../Assets/Scripts/Audio/AudioCuePlayback.cs) | 内部 Begin/Tick，素材片段播放，无玩法状态 |
| [EndingAudioDirector.cs](../Assets/Scripts/Audio/EndingAudioDirector.cs) | 只读 EndingBattle 阶段/结果，战斗听觉门控、演出可忽略暂停、视频让出混音 |
| [GameplayAudioDirector.cs](../Assets/Scripts/Audio/GameplayAudioDirector.cs) | 章节静音、房间选曲、外部音乐 owner 请求、伤害/死亡/感官反馈 |
| [HearingRiskAudioFeedback.cs](../Assets/Scripts/Audio/HearingRiskAudioFeedback.cs) | 真实临界负荷每次暴露只警告一次，恢复到零才重置 |
| [MusicLibrary.cs](../Assets/Scripts/Audio/MusicLibrary.cs) | ScriptableObject 音乐编号库 |
| [MusicManager.cs](../Assets/Scripts/Audio/MusicManager.cs) | 两声部音乐播放/交叉淡化、MixGain、Listener 暂停例外 |
| [NpcDialogueAudioFeedback.cs](../Assets/Scripts/Audio/NpcDialogueAudioFeedback.cs) | 明确 NPC 绑定的引子/逐句/循环反馈，LineRevision 防重播 |
| [PasswordAudioFeedback.cs](../Assets/Scripts/Audio/PasswordAudioFeedback.cs) | 订阅 Opened/ConfirmationAttempted/Closed；成功只留确认声 |
| [PlayerFootstepAudio.cs](../Assets/Scripts/Audio/PlayerFootstepAudio.cs) | 实际距离采样/最小间隔、明确台阶入口、PositionRevision 断采样 |
| [ProjectileEmissionAudio.cs](../Assets/Scripts/Audio/ProjectileEmissionAudio.cs) | 实际 `Emitted` 后按距离和整组冷却发声 |
| [SenseUnlockAudioFeedback.cs](../Assets/Scripts/Audio/SenseUnlockAudioFeedback.cs) | 正向符号开始/绘满音、owner 清理、旧获得音消费锁 |
| [SfxLibrary.cs](../Assets/Scripts/Audio/SfxLibrary.cs) | ScriptableObject 音效编号库 |
| [SfxManager.cs](../Assets/Scripts/Audio/SfxManager.cs) | 有界声部池、owner 循环与节流、优先级抢占 |
| [SmellRevealAudio.cs](../Assets/Scripts/Audio/SmellRevealAudio.cs) | 真实 BecameVisible 触发，一次轻呼气/后续路径音，2.5 秒限流 |
| [UiAudioFeedback.cs](../Assets/Scripts/Audio/UiAudioFeedback.cs) | 普通按钮单一反馈通道，感官按钮不挂以免双响 |
| [WatcherActivationAudio.cs](../Assets/Scripts/Audio/WatcherActivationAudio.cs) | 真实石天使 ActivationChanged → 空间苏醒声/临时音乐请求 |
| [WeatherAudioFeedback.cs](../Assets/Scripts/Audio/WeatherAudioFeedback.cs) | 指定关卡真实天气切换及雨/雪循环，离区清 owner |
| [WorldAudioRelay.cs](../Assets/Scripts/Audio/WorldAudioRelay.cs) | 真实箱子位移、双板蓄力、怪物发现/脚步 → 空间 SoundEmitter |

### 11.4 Opening 全目录（含编辑器扩展）

| 源码 | 当前职责/适用范围 |
| --- | --- |
| [DialogueCameraSequence.cs](../Assets/Scripts/Opening/DialogueCameraSequence.cs) | 单/双目标 Timeline 对话镜头，手动未缩放时钟，归还镜头 |
| [DialogueCameraSequence.Preview.cs](../Assets/Scripts/Opening/DialogueCameraSequence.Preview.cs) | 同一 partial 类的 Editor 预览，场景保存前恢复相机 |
| [FlightGuideVisual.cs](../Assets/Scripts/Opening/FlightGuideVisual.cs) | 世界纵向线、椭圆联系与到达环的纯表现 |
| [OpeningPrelude.cs](../Assets/Scripts/Opening/OpeningPrelude.cs) | 诊断/独白/黑幕、开场阻挡、W 与首次视觉教学 |
| [OpeningSequenceController.cs](../Assets/Scripts/Opening/OpeningSequenceController.cs) | W/触屏输入、状态推进、参考飞行、出生点对齐与移交 |
| [OpeningSequenceState.cs](../Assets/Scripts/Opening/OpeningSequenceState.cs) | 纯状态积分、松开防连发、四次挣脱与旧飞行 |
| [OpeningSuspendedDiamond.cs](../Assets/Scripts/Opening/OpeningSuspendedDiamond.cs) | ExecuteAlways 临时几何表现，销毁清理，原菱形样式移交 |
| [OpeningSymbolSequence.cs](../Assets/Scripts/Opening/OpeningSymbolSequence.cs) | 外部时间驱动四枚世界符号显示，不解锁能力 |
| [OpeningTextCues.cs](../Assets/Scripts/Opening/OpeningTextCues.cs) | 实际演出 Moment 到 ScreenTextCue，Entry 单次触发 |
| [OpeningThreadDynamics.cs](../Assets/Scripts/Opening/OpeningThreadDynamics.cs) | 纯表现悬线的惯性、段长/柔性弯曲约束 |
| [ReferenceFlightPose.cs](../Assets/Scripts/Opening/ReferenceFlightPose.cs) | readonly struct 参考轨迹，52 秒/180 单位，不写场景 |
| [SymbolPresentationSandbox.cs](../Assets/Scripts/Opening/SymbolPresentationSandbox.cs) | 独立测试场景的符号/飞行预览，不是正式输入/拾取入口 |
| [Editor/DialogueCameraSequenceEditor.cs](../Assets/Scripts/Opening/Editor/DialogueCameraSequenceEditor.cs) | 选中组件 Inspector 目标/Timeline 绑定诊断，显式修复按钮 |
| [Editor/OpeningFramingChecks.cs](../Assets/Scripts/Opening/Editor/OpeningFramingChecks.cs) | 临时对象验证镜头变化不改变开场世界几何 |
| [Editor/OpeningIntegrationSetup.cs](../Assets/Scripts/Opening/Editor/OpeningIntegrationSetup.cs) | **历史接线工具**，仍写死旧 `PerceptionWatcher.unity`；不能当当前上手步骤直接运行 |
| [Editor/OpeningPreludeChecks.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeChecks.cs) | Play Mode 前置阻挡/字幕/教学/字体检查入口，会保存场景，本文未执行 |
| [Editor/OpeningPreludeSetup.cs](../Assets/Scripts/Opening/Editor/OpeningPreludeSetup.cs) | 一次性接入前置画布/原字幕样式，已有实例时拒绝重复 |
| [Editor/OpeningSequenceChecks.cs](../Assets/Scripts/Opening/Editor/OpeningSequenceChecks.cs) | 15/30/60/120 FPS 状态及悬线端点/稳定性检查 |
| [Editor/ReferenceFlightChecks.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightChecks.cs) | 离环前不变焦、参考轨迹单调/连续、52 秒终点检查 |
| [Editor/ReferenceFlightSceneBuilder.cs](../Assets/Scripts/Opening/Editor/ReferenceFlightSceneBuilder.cs) | 从测试场景复制生成唯一新文件，不是正式关卡构建 |
| [Editor/SymbolPresentationSceneBuilder.cs](../Assets/Scripts/Opening/Editor/SymbolPresentationSceneBuilder.cs) | 新建独立符号预览场景、time-map 导入配置，会写资产 |

## 12. 本篇证据与验证边界

本文以真实脚本控制流、成员名、事件订阅和序列化字段为证据，链接均指向同工程源码。没有为写文档而播放游戏、改 Inspector、运行菜单检查、编译或打包；列出已有检查工具不代表它们在此轮通过。可选引用是否仍在特定场景接入，应以当前场景 YAML/Unity Inspector 及同套场景清单核对。已有损坏的 `Docs/CurrentArchitecture.md` 没有被本文覆盖；后续功能变更请同步修改相关图和字段表。
