using System.Collections.Generic;
using Perception.Audio;
using Perception.Player;
using Perception.Senses;
using Perception.World;
using UnityEngine;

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
        [SerializeField, Min(.01f)] private float _scentDistance = .35f;
        [SerializeField, Min(.01f)] private float _departDistance = .15f;
        [Tooltip("与本狐狸原 SoundEmitter 的半径一致；不依赖墙体阻挡。")]
        [SerializeField, Min(.1f)] private float _warningHearingDistance = 8f;

        private bool _requestWarning, _activeWarning, _heardWholeConversation;
        private int _activeStage, _lastCommitFrame = -1;
        private bool _departureArmed;
        private Vector2 _departureOrigin;
        private int _departureRevision;
        private bool _scentStartedThisVisit;
        private int _scentVisitRevision;
        private bool _legacyMinimumFallPending;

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
        public bool LegacyMinimumFallRestored { get; private set; }
        private bool CanHear => _senses != null && _senses.IsEnabled(SenseKind.Hearing);

        private void Awake()
        {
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
            if (_fox != null)
            {
                _fox.ConversationStarted += OnConversationStarted;
                _fox.ConversationEnded += OnConversationEnded;
            }
            if (_senses != null) _senses.Changed += OnSenseChanged;
            if (_scentClue != null) _scentClue.Completed += ArmDeparture;
            _departureArmed = false;
            _scentStartedThisVisit = false;
            _scentVisitRevision = _respawn != null ? _respawn.PositionRevision : 0;
            StopMetFoxSong();
        }

        private void OnDisable()
        {
            if (_reunionMusic != null) _reunionMusic.Stop();
            if (_fox != null)
            {
                _fox.ConversationStarted -= OnConversationStarted;
                _fox.ConversationEnded -= OnConversationEnded;
            }
            if (_senses != null) _senses.Changed -= OnSenseChanged;
            if (_scentClue != null) _scentClue.Completed -= ArmDeparture;
            _requestWarning = _activeWarning = _heardWholeConversation = false;
            _departureArmed = false;
            _scentStartedThisVisit = false;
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
            if (_activeWarning && (!completed || !_heardWholeConversation || !CanHear)) ArmDeparture();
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
                    Npc("你去哪，这边才是正确的路哦，桀桀桀"),
                    Player("我不会再相信你了"),
                    Npc("去了那边你就再也回不来了。"),
                    Player("....."),
                    Player("（还是不要相信他了）")
                };
                return true;
            }
            switch (FallCount)
            {
                case 0:
                    lines = new[]
                    {
                        Npc("哦，你来过这里。我认识你。老朋友了"),
                        Npc("这片山林太像了，回廊重重，你自然辨不清方向"),
                        Npc("你想知道真相？去中间那条路后面看看吧"),
                        Player("我记住了。")
                    };
                    break;
                case 1:
                    lines = new[]
                    {
                        Npc("哦呀，你怎么还能回来"),
                        Player("你这个骗子", true),
                        Npc("哦呵呵，抱歉抱歉，我刚才记错了，是右边那扇门才对（奸笑）")
                    };
                    break;
                case 2:
                    lines = new[]
                    {
                        Player("你果然又在骗人！你这奸诈的怪狐狸，这次怎么解释！！！", true),
                        Npc("桀桀桀，哎呀哎呀，实在是太——抱歉了，我这脑子，上了年纪总是记不住事，在这守着山林时间长了难免会忘记。"),
                        Npc("去左边的门看看吧，只剩这一个门了，这次绝对绝对不会再出错了"),
                        Player("哼！这次再骗我我就把你做成狐狸地毯！！", true)
                    };
                    break;
                default:
                    lines = new[]
                    {
                        Npc("emm，没想到你真的又信了，我已经笑累了，你回去吧。"),
                        Npc("这里没有出口，只有无限的回廊，我负责守卫的是一片没有出路的山林。你也看到了，三个门都是假的，你还是不要白费力气了。"),
                        Player("开什么玩笑，你这个只会骗人的坏狐狸，居然耍了我三次！！！", true),
                        Player("我再也不会相信你了！", true)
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
            int before = FallCount;
            if (before < 3 && _falls != null && before < _falls.Length && _falls[before] != null)
                _falls[before].MarkCompleted();
            _departureArmed = false;
            _scentStartedThisVisit = false;
        }

        public IEnumerable<string> GetTransferMessages(LevelEnd source, IEnumerable<string> fallback)
        {
            if (!AcceptsBranch(source) || FallCount <= 1) return fallback;
            if (FallCount == 2) return new[]
            {
                "（可恶，又掉下来了，那个狐狸精果然在骗我！）",
                "（不会吧，又要走一次迷宫了吗！）"
            };
            return new[]
            {
                "（呃呃啊啊啊啊！我怎么会在同一个地方摔三次啊！！！）",
                "（这个该死的狐狸我出去扒了他的皮！）",
                "（不会吧，又又又要走一遍！）",
                "（饶了我吧！）"
            };
        }

        private void ArmDeparture()
        {
            if (_player == null) return;
            _departureOrigin = _player.position;
            _departureRevision = _respawn != null ? _respawn.PositionRevision : 0;
            _departureArmed = true;
        }

        private void Update()
        {
            TryRestoreLegacyMinimumFall();
            // 存档在开场结束时恢复，因此不能只在 Awake/OnEnable 读取一次状态。
            StopMetFoxSong();
            if (_flow == null || _fox == null || _player == null || _senses == null ||
                _scentClue == null || _lastWarning == null || _foxFinalDialogue == null) return;
            if (_respawn != null && _scentVisitRevision != _respawn.PositionRevision)
            {
                _scentVisitRevision = _respawn.PositionRevision;
                _scentStartedThisVisit = false;
            }
            float scentDistanceSquared = _trueScentPath != null ?
                (_trueScentPath.ClosestPoint(_player.position) - (Vector2)_player.position).sqrMagnitude : float.PositiveInfinity;
            // 取消独白后必须真的离开气味线再回来；普通暂停、关感官均不重置本次访问。
            float leaveDistance = _scentDistance + .1f;
            if (scentDistanceSquared > leaveDistance * leaveDistance) _scentStartedThisVisit = false;
            if (_scentClue.IsCompleted && !_departureArmed) ArmDeparture();
            if (_respawn != null && (_respawn.IsRespawning || _respawn.IsTransitioning ||
                (_departureArmed && _departureRevision != _respawn.PositionRevision)))
            {
                ArmDeparture();
                return;
            }
            if (_flow.IsPlaying || Time.timeScale <= 0f || !_fox.isActiveAndEnabled || !_player.gameObject.activeInHierarchy) return;
            if (!_scentClue.IsCompleted)
            {
                if (_scentStartedThisVisit || FallCount < 3 || !_foxFinalDialogue.IsCompleted || !_senses.IsEnabled(SenseKind.Smell) ||
                    _trueScentPath == null || !_trueScentPath.isActiveAndEnabled) return;
                if (scentDistanceSquared > _scentDistance * _scentDistance) return;
                // 这是感官线索独白，关闭视觉时也能阅读；文字由原会话系统逐字呈现并保存完成状态。
                if (_flow.TryBeginRegion(_scentClue, new[]
                {
                    Player("（是和刚才一样的脚印，并且通向了远处的围墙，这只狐狸又在骗我。）")
                }, null, false)) _scentStartedThisVisit = true;
                return;
            }
            if (_lastWarning.IsCompleted || !_departureArmed || !CanHear ||
                Vector2.Distance(_player.position, _departureOrigin) < _departDistance ||
                Vector2.Distance(_player.position, _fox.transform.position) > _warningHearingDistance) return;
            _requestWarning = true;
            if (!_flow.TryBeginNpc(_fox)) _requestWarning = false;
        }
    }
}
