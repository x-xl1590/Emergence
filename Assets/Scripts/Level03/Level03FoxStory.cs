using System.Collections.Generic;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Perception.Level03
{
    /// <summary>第三章狐狸的剧情阶段。只读取既有完成记录，传送、对话与存档仍由原系统执行。</summary>
    [DisallowMultipleComponent]
    public sealed class Level03FoxStory : NpcDialogueOverride, ICheckpointTransferStory
    {
        [SerializeField] private SingingNpc _fox;
        [SerializeField] private DialogueFlow _flow;
        [SerializeField] private Transform _player;
        [SerializeField] private SenseController _senses;
        [SerializeField] private PlayerRespawn _respawn;
        [Tooltip("等待原读档完整结束后才提交旧档最低坠落次数兼容。")]
        [SerializeField] private LevelFlow _worldFlow;
        [SerializeField] private SoundEmitter _song;
        [Tooltip("首次掉洞后再次与狐狸交谈的配乐入口；复用原 Director/MusicManager，结束或取消时释放。") ]
        [SerializeField] private AudioCueEndpoint _reunionMusic;
        [Tooltip("引用原有真气味路径，不复制或重排路径点。")]
        [SerializeField] private ScentMarker _trueScentPath;
        [SerializeField] private Sprite _angryPortrait;
        [SerializeField] private LevelEnd[] _falseBranches = new LevelEnd[3];
        [Tooltip("三个带独立 SaveIdentity 的 DialogueTrigger，按第一次至第三次排列。只禁用 Collider，组件保持启用。")]
        [SerializeField] private DialogueTrigger[] _falls = new DialogueTrigger[3];
        [SerializeField] private DialogueTrigger _metFox;
        [SerializeField] private DialogueTrigger _foxFinalDialogue;
        [SerializeField] private DialogueTrigger _scentClue;
        [SerializeField] private DialogueTrigger _lastWarning;
        [Tooltip("最后叫住玩家的会话实际开始后记录；房间配乐读取该原存档令牌，跨工厂入口继续播放。")]
        [SerializeField] private DialogueTrigger _departureMusicStarted;
        [SerializeField, Min(.01f)] private float _scentDistance = .35f;
        // 仅保留旧场景的序列化兼容；正确路径事件不再要求额外走一步或靠近狐狸。
        [SerializeField, HideInInspector] private float _departDistance = .15f;
        [SerializeField, HideInInspector] private float _warningHearingDistance = 8f;
        [Tooltip("第二次起掉洞：原黑幕完全揭开后，再等这段可游玩时间，通过原对话框显示本次内心独白。")]
        [SerializeField, Min(0f)] private float _fallDialogueDelay = .15f;

        // 字幕管理读取这些原文；分支、说话人、立绘和存档规则仍沿用下方原流程。
        [Tooltip("狐狸离开警告 · 第 1 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine01 = "你去哪，这边才是正确的路哦，桀桀桀";
        [Tooltip("狐狸离开警告 · 第 2 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine02 = "我不会再相信你了";
        [Tooltip("狐狸离开警告 · 第 3 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine03 = "去了那边你就再也回不来了。";
        [Tooltip("狐狸离开警告 · 第 4 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine04 = ".....";
        [Tooltip("狐狸离开警告 · 第 5 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine05 = "（还是不要相信他了）";
        [Tooltip("狐狸首次见面 · 第 1 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine06 = "哦，你来过这里。我认识你。老朋友了";
        [Tooltip("狐狸首次见面 · 第 2 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine07 = "这片山林太像了，回廊重重，你自然辨不清方向";
        [Tooltip("狐狸首次见面 · 第 3 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine08 = "你想知道真相？去中间那条路后面看看吧";
        [Tooltip("狐狸首次见面 · 第 4 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine09 = "我记住了。";
        [Tooltip("狐狸第一次坠落后 · 第 1 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine10 = "你这个骗子";
        [Tooltip("狐狸第一次坠落后 · 第 2 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine11 = "哦呵呵，抱歉抱歉，我刚才记错了，是右边那扇门才对（奸笑）";
        [Tooltip("狐狸第二次坠落后 · 第 1 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine12 = "你果然又在骗人！你这奸诈的怪狐狸，这次怎么解释！！！";
        [Tooltip("狐狸第二次坠落后 · 第 2 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine13 = "桀桀桀，哎呀哎呀，实在是太——抱歉了，我这脑子，上了年纪总是记不住事，在这守着山林时间长了难免会忘记。";
        [Tooltip("狐狸第二次坠落后 · 第 3 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine14 = "去左边的门看看吧，只剩这一个门了，这次绝对绝对不会再出错了";
        [Tooltip("狐狸第二次坠落后 · 第 4 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine15 = "哼！这次再骗我我就把你做成狐狸地毯！！";
        [Tooltip("狐狸第三次坠落后 · 第 1 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine16 = "emm，没想到你真的又信了，我已经笑累了，你回去吧。";
        [Tooltip("狐狸第三次坠落后 · 第 2 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine17 = "这里没有出口，只有无限的回廊，我负责守卫的是一片没有出路的山林。你也看到了，三个门都是假的，你还是不要白费力气了。";
        [Tooltip("狐狸第三次坠落后 · 第 3 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine18 = "开什么玩笑，你这个只会骗人的坏狐狸，居然耍了我三次！！！";
        [Tooltip("狐狸第三次坠落后 · 第 4 句")]
        [SerializeField, TextArea(2, 6)] private string _storyLine19 = "我再也不会相信你了！";
        [Tooltip("狐狸气味线索独白")]
        [SerializeField, TextArea(2, 6)] private string _storyLine20 = "（是和刚才一样的脚印，并且通向了远处的围墙，这只狐狸又在骗我。）";
        [Tooltip("第二次坠落旁白 1")]
        [SerializeField, TextArea(2, 6)] private string _fallLine01 = "（可恶，又掉下来了，那个狐狸精果然在骗我！）";
        [Tooltip("第二次坠落旁白 2")]
        [SerializeField, TextArea(2, 6)] private string _fallLine02 = "（不会吧，又要走一次迷宫了吗！）";
        [Tooltip("第三次坠落旁白 3")]
        [SerializeField, TextArea(2, 6)] private string _fallLine03 = "（呃呃啊啊啊啊！我怎么会在同一个地方摔三次啊！！！）";
        [Tooltip("第三次坠落旁白 4")]
        [SerializeField, TextArea(2, 6)] private string _fallLine04 = "（这个该死的狐狸我出去扒了他的皮！）";
        [Tooltip("第三次坠落旁白 5")]
        [SerializeField, TextArea(2, 6)] private string _fallLine05 = "（不会吧，又又又要走一遍！）";
        [Tooltip("第三次坠落旁白 6")]
        [SerializeField, TextArea(2, 6)] private string _fallLine06 = "（饶了我吧！）";

        private bool _requestWarning, _activeWarning, _heardWholeConversation;
        private int _activeStage, _lastCommitFrame = -1;
        private bool _scentStartedThisVisit, _warningStartedThisVisit;
        private int _scentVisitRevision;
        private bool _legacyMinimumFallPending;
        private Health _health;
        private bool _fallDialoguePending, _ownsFallDialogue, _fallWaitingForReveal;
        private float _fallDialogueElapsed;
        private int _fallArrivalRevision;
        private Transform _fallArrivalCheckpoint;
        private DialogueTrigger _fallDialogueToken;
        private DialogueLine[] _fallDialogueLines;

        public bool WaitingForFallDialogue => _fallDialoguePending;
        public bool OwnsFallDialogue => _ownsFallDialogue;

        public int FallCount
        {
            get
            {
                int count = 0;
                if (_falls != null)
                    for (int i = 0; i < Mathf.Min(3, _falls.Length); i++)
                        if (_falls[i] != null && _falls[i].IsCompleted) count = i + 1;
                return count;
            }
        }
        public bool HasMetFox => _metFox != null && _metFox.IsCompleted;
        /// <summary>只读原告别音乐令牌；吟唱让位，不新增存档或改变剧情进度。</summary>
        public bool DepartureMusicStarted => _departureMusicStarted != null && _departureMusicStarted.IsCompleted;
        public bool LegacyMinimumFallRestored { get; private set; }
        private bool CanHear => _senses != null && _senses.IsEnabled(SenseKind.Hearing);

        private void Awake()
        {
            _health = _player != null ? _player.GetComponent<Health>() : null;
            // 仅只读缓存跨场景载入意图。原 GameSaveController 还未完成 Restore，不能在此写剧情状态。
            SaveData data = SaveSession.PendingLoad;
            if (data == null || data.Objects == null || data.ScenePath != gameObject.scene.path ||
                (data.UnlockedSenses & (int)SenseKind.Smell) == 0 || _falls == null || _falls.Length != 3) return;
            var records = new[] { _falls[0], _falls[1], _falls[2], _metFox, _foxFinalDialogue, _scentClue, _lastWarning };
            var ids = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (DialogueTrigger record in records)
            {
                if (record == null || !record.TryGetComponent<SaveIdentity>(out var identity) ||
                    string.IsNullOrEmpty(identity.Id) || !ids.Add(identity.Id)) return;
            }
            // 任一本章记录已经存在就是新剧情档，绝不从感官补写其缺失阶段。
            foreach (SavedWorldObject record in data.Objects)
                if (record != null && ids.Contains(record.Id)) return;
            _legacyMinimumFallPending = true;
        }

        private void TryRestoreLegacyMinimumFall()
        {
            if (!_legacyMinimumFallPending || _worldFlow == null || !_worldFlow.isActiveAndEnabled ||
                _worldFlow.CurrentPhase != LevelFlow.Phase.Playing || SaveSession.PendingLoad != null ||
                _respawn == null || _respawn.IsRespawning || _respawn.IsTransitioning) return;
            _legacyMinimumFallPending = false;
            // 嗅觉唯一拾取点在洞底，只能证明至少一次；绝不推断第二/三次、交互或对白历史。
            if (FallCount != 0 || _senses == null || !_senses.IsUnlocked(SenseKind.Smell) ||
                _falls == null || _falls.Length == 0 || _falls[0] == null) return;
            _falls[0].MarkCompleted();
            LegacyMinimumFallRestored = true;
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += CancelFallDialogue;
                _health.Revived += CancelFallDialogue;
            }
            if (_fox != null)
            {
                _fox.ConversationStarted += OnConversationStarted;
                _fox.ConversationEnded += OnConversationEnded;
            }
            if (_senses != null) _senses.Changed += OnSenseChanged;
            _scentStartedThisVisit = _warningStartedThisVisit = false;
            _scentVisitRevision = _respawn != null ? _respawn.PositionRevision : 0;
            StopMetFoxSong();
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= CancelFallDialogue;
                _health.Revived -= CancelFallDialogue;
            }
            CancelFallDialogue();
            if (_reunionMusic != null) _reunionMusic.Stop();
            if (_fox != null)
            {
                _fox.ConversationStarted -= OnConversationStarted;
                _fox.ConversationEnded -= OnConversationEnded;
            }
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            _requestWarning = _activeWarning = _heardWholeConversation = false;
            _scentStartedThisVisit = _warningStartedThisVisit = false;
        }

        private void StopMetFoxSong()
        {
            // 禁用的是本 NPC 的持续声源，不是 NPC。Begin/EndConversation 不会重新启动禁用声源。
            if (!HasMetFox || _song == null || !_song.enabled) return;
            _song.Stop();
            _song.enabled = false;
        }

        private void OnConversationStarted()
        {
            _activeStage = FallCount;
            _activeWarning = _requestWarning;
            _heardWholeConversation = CanHear;
            // 最新剧情从最后一次叫住开始换曲；取消会话也不回退已经开始的音乐阶段。
            if (_activeWarning && CanHear && _departureMusicStarted != null) _departureMusicStarted.MarkCompleted();
            // 只由本次会话开始请求一次；逐句对白与笑声仍走各自原流程。
            if (_reunionMusic != null)
            {
                _reunionMusic.Stop();
                if (_activeStage == 1 && !_activeWarning && CanHear) _reunionMusic.Play();
            }
            if (_metFox != null) _metFox.MarkCompleted();
            StopMetFoxSong();
        }

        private void OnSenseChanged(SenseChange change)
        {
            // 听觉被外部关闭会使原 DialogueFlow 改为省略号；不能算作完整听过最终对话。
            if (change.Kind == SenseKind.Hearing && !change.IsEnabled) _heardWholeConversation = false;
        }

        private void OnConversationEnded(bool completed)
        {
            if (_reunionMusic != null) _reunionMusic.Stop();
            if (completed && _heardWholeConversation && CanHear)
            {
                if (_activeWarning)
                {
                    if (_lastWarning != null) _lastWarning.MarkCompleted();
                }
                else if (_activeStage >= 3 && _foxFinalDialogue != null) _foxFinalDialogue.MarkCompleted();
            }
            // 未完成的警告保持本次访问锁；离开原路径再进入才允许重试。
            _requestWarning = _activeWarning = _heardWholeConversation = false;
        }

        public override bool TryGetDialogue(SenseController senses, out DialogueLine[] lines)
        {
            lines = null;
            if (!isActiveAndEnabled || _fox == null) return false;
            if (_requestWarning || _activeWarning)
            {
                lines = new[]
                {
                    Npc(_storyLine01),
                    Player(_storyLine02),
                    Npc(_storyLine03),
                    Player(_storyLine04),
                    Player(_storyLine05)
                };
                return true;
            }
            switch (FallCount)
            {
                case 0:
                    lines = new[]
                    {
                        Npc(_storyLine06),
                        Npc(_storyLine07),
                        Npc(_storyLine08),
                        Player(_storyLine09)
                    };
                    break;
                case 1:
                    lines = new[]
                    {
                        Player(_storyLine10, true),
                        Npc(_storyLine11)
                    };
                    break;
                case 2:
                    lines = new[]
                    {
                        Player(_storyLine12, true),
                        Npc(_storyLine13),
                        Npc(_storyLine14),
                        Player(_storyLine15, true)
                    };
                    break;
                default:
                    lines = new[]
                    {
                        Npc(_storyLine16),
                        Npc(_storyLine17),
                        Player(_storyLine18, true),
                        Player(_storyLine19, true)
                    };
                    break;
            }
            return true;
        }

        private static DialogueLine Npc(string text) => new DialogueLine(DialogueSpeaker.Npc, text);
        private DialogueLine Player(string text, bool angry = false) =>
            new DialogueLine(DialogueSpeaker.Player, text, angry ? _angryPortrait : null);

        public bool AcceptsBranch(LevelEnd source)
        {
            if (source == null || _falseBranches == null) return false;
            foreach (var branch in _falseBranches) if (branch == source) return true;
            return false;
        }

        public void OnTransferCommitted(LevelEnd source)
        {
            if (!isActiveAndEnabled || !AcceptsBranch(source) || _lastCommitFrame == Time.frameCount) return;
            _lastCommitFrame = Time.frameCount;
            CancelFallDialogue();
            int before = FallCount;
            if (before < 3 && _falls != null && before < _falls.Length && _falls[before] != null)
                _falls[before].MarkCompleted();
            _scentStartedThisVisit = _warningStartedThisVisit = false;
            if (FallCount >= 2 && _respawn != null)
            {
                // 已落地才登记本次表现；原 _falls 仍只负责真实完成次数与存档。
                _fallDialoguePending = true;
                _fallWaitingForReveal = true;
                _fallArrivalCheckpoint = _respawn.CurrentRespawnPoint;
                _fallArrivalRevision = _respawn.PositionRevision;
                _fallDialogueLines = GetFallDialogue(FallCount);
            }
        }

        public IEnumerable<string> GetTransferMessages(LevelEnd source, IEnumerable<string> fallback)
        {
            // 第一次保留原黑幕台词；第二次起让黑幕先结束，独白改由下方待播流程接入原 DialogueFlow。
            return !AcceptsBranch(source) || FallCount <= 1 ? fallback : System.Array.Empty<string>();
        }

        private DialogueLine[] GetFallDialogue(int count)
        {
            if (count == 2) return new[]
            {
                Player(_fallLine01),
                Player(_fallLine02)
            };
            return new[]
            {
                Player(_fallLine03),
                Player(_fallLine04),
                Player(_fallLine05),
                Player(_fallLine06)
            };
        }

        private void UpdateFallDialogue()
        {
            if (!_fallDialoguePending && !_ownsFallDialogue) return;
            // 死亡、读档、再次传送或组件失效都取消这次表现；不据存档里的次数补播。
            if (_respawn == null || !_respawn.isActiveAndEnabled || _player == null || !_player.gameObject.activeInHierarchy ||
                _health == null || !_health.isActiveAndEnabled || _health.IsDead || _flow == null || !_flow.isActiveAndEnabled ||
                SaveSession.PendingLoad != null || _respawn.IsRespawning ||
                _respawn.CurrentRespawnPoint != _fallArrivalCheckpoint || _respawn.PositionRevision != _fallArrivalRevision ||
                (!_fallWaitingForReveal && _respawn.IsTransitioning))
            { CancelFallDialogue(); return; }
            if (_ownsFallDialogue)
            {
                // 正常完成由临时令牌通知；取消或被其它会话接替时，只清理本次令牌。
                if (_fallDialogueToken == null || !_flow.IsPlaying || _flow.ConversationNpc != null ||
                    (_flow.IsReading && !IsFallDialogueLine(_flow.CurrentLineText))) CancelFallDialogue();
                return;
            }
            if (_respawn.IsTransitioning) return;
            _fallWaitingForReveal = false;
            // PlayerRespawn 先让原过渡完全 Reveal/Clear，之后才归还时间与操作。
            if (Time.timeScale <= 0f || AudioListener.pause || _flow.IsPlaying ||
                (_worldFlow != null && _worldFlow.CurrentPhase != LevelFlow.Phase.Playing))
            { _fallDialogueElapsed = 0f; return; }
            _fallDialogueElapsed += Time.deltaTime;
            if (_fallDialogueElapsed < Mathf.Max(0f, _fallDialogueDelay)) return;
            if (_fallDialogueToken == null) CreateFallDialogueToken();
            if (_flow.TryBeginRegion(_fallDialogueToken, _fallDialogueLines, null, false))
            {
                _fallDialoguePending = false;
                _ownsFallDialogue = true;
            }
        }

        private bool IsFallDialogueLine(string text)
        {
            if (_fallDialogueLines != null)
                foreach (var line in _fallDialogueLines) if (line.Text == text) return true;
            return false;
        }

        private void CreateFallDialogueToken()
        {
            // 不复用已经完成的 _falls，也不写 SaveIdentity。原 Flow 只需要本次尚未完成的区域令牌。
            var go = new GameObject("Level03 Fall Monologue (Runtime)");
            go.SetActive(false);
            go.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(go, gameObject.scene);
            go.transform.SetParent(transform, false);
            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.enabled = false;
            _fallDialogueToken = go.AddComponent<DialogueTrigger>();
            _fallDialogueToken.Completed += CancelFallDialogue;
            go.SetActive(true);
        }

        private void CancelFallDialogue()
        {
            _fallDialoguePending = _ownsFallDialogue = _fallWaitingForReveal = false;
            _fallDialogueElapsed = 0f;
            _fallArrivalCheckpoint = null;
            _fallDialogueLines = null;
            var token = _fallDialogueToken;
            _fallDialogueToken = null;
            if (token == null) return;
            token.Completed -= CancelFallDialogue;
            // Flow 检查自己持有的 region 是否有效后归还暂停，避免直接 Cancel 误伤其它剧情。
            token.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(token.gameObject);
            else DestroyImmediate(token.gameObject);
        }

        private void Update()
        {
            TryRestoreLegacyMinimumFall();
            // 老存档已听完最后警告时恢复同一音乐阶段；读档本身不重播对白。
            if (_departureMusicStarted != null && !_departureMusicStarted.IsCompleted &&
                _lastWarning != null && _lastWarning.IsCompleted && SaveSession.PendingLoad == null &&
                _worldFlow != null && _worldFlow.CurrentPhase == LevelFlow.Phase.Playing &&
                _respawn != null && !_respawn.IsTransitioning && !_respawn.IsRespawning)
                _departureMusicStarted.MarkCompleted();
            // 存档在开场结束时恢复，因此不能只在 Awake/OnEnable 读取一次状态。
            StopMetFoxSong();
            UpdateFallDialogue();
            if (_fallDialoguePending || _ownsFallDialogue) return;
            if (_flow == null || _fox == null || _player == null || _senses == null ||
                _scentClue == null || _lastWarning == null || _trueScentPath == null) return;
            if (_respawn != null && _scentVisitRevision != _respawn.PositionRevision)
            {
                _scentVisitRevision = _respawn.PositionRevision;
                _scentStartedThisVisit = _warningStartedThisVisit = false;
            }
            float scentDistanceSquared =
                (_trueScentPath.ClosestPoint(_player.position) - (Vector2)_player.position).sqrMagnitude;
            // 取消任一阶段后必须真的离开气味线再回来；普通暂停、关感官均不重置访问。
            float leaveDistance = _scentDistance + .1f;
            if (scentDistanceSquared > leaveDistance * leaveDistance)
                _scentStartedThisVisit = _warningStartedThisVisit = false;
            if (_flow.IsPlaying || Time.timeScale <= 0f || AudioListener.pause || SaveSession.PendingLoad != null ||
                !_fox.isActiveAndEnabled || !_player.gameObject.activeInHierarchy ||
                (_health != null && _health.IsDead) ||
                (_respawn != null && (_respawn.IsRespawning || _respawn.IsTransitioning)) ||
                (_worldFlow != null && _worldFlow.CurrentPhase != LevelFlow.Phase.Playing)) return;
            // 正确路径本身就是触发区域。识别仍需要嗅觉，不再要求坠落次数或先听完第三次狐狸对白。
            if (!_senses.IsEnabled(SenseKind.Smell) || !_trueScentPath.isActiveAndEnabled ||
                scentDistanceSquared > _scentDistance * _scentDistance || _lastWarning.IsCompleted) return;
            if (!_scentClue.IsCompleted)
            {
                if (_scentStartedThisVisit) return;
                // 这是感官线索独白，关闭视觉时也能阅读；文字由原会话系统逐字呈现并保存完成状态。
                if (_flow.TryBeginRegion(_scentClue, new[]
                {
                    Player(_storyLine20)
                }, null, false)) _scentStartedThisVisit = true;
                return;
            }
            // 独白完成后站在路径上即可接原叫住对白；听觉恢复后再尝试，不借用狐狸空间声场半径。
            if (_warningStartedThisVisit || !CanHear) return;
            _requestWarning = true;
            if (_flow.TryBeginNpc(_fox)) _warningStartedThisVisit = true;
            else _requestWarning = false;
        }

        private void OnDestroy() => CancelFallDialogue();
    }
}
