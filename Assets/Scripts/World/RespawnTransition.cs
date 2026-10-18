using UnityEngine;
using Perception.Level03;

namespace Perception.World
{
    /// <summary>挂在目标重生点上的切换演出配置；是否触发由关卡传送/检查点流程决定。</summary>
    [DisallowMultipleComponent]
    public sealed class RespawnTransition : MonoBehaviour
    {
        [Tooltip("是否启用过渡，默认关闭。勾选后用于前往此点的关卡切换或首次检查点激活；死亡、重试和读档不播放。")]
        [SerializeField] private bool _playTransition = false;
        [Tooltip("演出背景图片。留空使用纯黑；图片保持比例，未覆盖的区域仍为黑色。")]
        [SerializeField] private Sprite _background;
        [Tooltip("金色打字机文案，逐句播放；手动换行同样留有间隔。留空只显示背景。")]
        [SerializeField, TextArea(2, 6)] private string[] _messages = new string[0];
        [SerializeField, Min(0f)] private float _fadeInSeconds = .6f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = .6f;
        [Tooltip("每句打完后的停留秒数；没有文字时为背景完全显示后的停留秒数。")]
        [SerializeField, Min(0f)] private float _holdSeconds = 2f;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 16f;
        [Tooltip("上一句消失到下一句开始的间隔，同时用于手动换行停顿。")]
        [SerializeField, Min(0f)] private float _messageGapSeconds = .8f;

        [Tooltip("可选：第二关进入第三关的狐狸吟唱演出；第一关到第二关的雪行 CG 使用目标点上的 Level02SnowEntranceSequence。")]
        [SerializeField] private Chapter03EntranceSequence _chapter03Entrance;
        public Chapter03EntranceSequence Chapter03Entrance => _chapter03Entrance;

        public bool PlayTransition => _playTransition;
        public Sprite Background => _background;
        public string[] Messages => _messages;
        public float FadeInSeconds => Mathf.Max(0f, _fadeInSeconds);
        public float FadeOutSeconds => Mathf.Max(0f, _fadeOutSeconds);
        public float HoldSeconds => Mathf.Max(0f, _holdSeconds);
        public float CharactersPerSecond => Mathf.Max(1f, _charactersPerSecond);
        public float MessageGapSeconds => Mathf.Max(0f, _messageGapSeconds);
    }
}
