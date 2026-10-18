using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>目标点的可选传送演出；PlayerRespawn 仍管理暂停、提交与清理，不依赖具体关卡。</summary>
    public abstract class CheckpointTransferSequence : MonoBehaviour
    {
        [Tooltip("可选的本关剧情组件，必须实现 ICheckpointTransferStory；由它管理次数与当次落地文字。")]
        [SerializeField] private MonoBehaviour _story;

        public abstract bool CanPlay(LevelEnd source);
        public abstract bool FinishedNormally { get; }

        /// <summary>入口确认接受并占用过渡后、黑幕覆盖前调用一次；不得在 CanPlay 查询时播放反馈。</summary>
        public virtual void OnStarted(LevelEnd source) { }
        public abstract IEnumerator PlayBeforeCommit(LevelEnd source);
        public abstract void Clear();

        /// <summary>只在原 CommitTransfer 成功完成后调用一次；取消、死亡和读档不调用。</summary>
        public void OnCommitted(LevelEnd source)
        {
            if (!isActiveAndEnabled || !FinishedNormally || !CanPlay(source)) return;
            if (!TryGetStory(out var story)) return;
            try { story.OnTransferCommitted(source); }
            catch (Exception error) { Debug.LogException(error, _story); }
        }

        /// <summary>读取成功落地之后的当次文字，不写回 RespawnTransition 的共享配置。</summary>
        public IEnumerable<string> ResolveMessages(LevelEnd source, IEnumerable<string> fallback)
        {
            if (!TryGetStory(out var story)) return fallback;
            try
            {
                var messages = story.GetTransferMessages(source, fallback);
                // 当次只取一份快照，避免后续剧情状态变化或惰性枚举中断过渡清理。
                return messages == null ? fallback : new List<string>(messages);
            }
            catch (Exception error)
            {
                Debug.LogException(error, _story);
                return fallback;
            }
        }

        protected bool TryGetStory(out ICheckpointTransferStory story)
        {
            story = _story as ICheckpointTransferStory;
            return _story != null && _story.isActiveAndEnabled && _story.gameObject.scene == gameObject.scene && story != null;
        }
    }

    /// <summary>可选的本关剧情接点；实现方负责次数与文案，演出组件不保存剧情状态。</summary>
    public interface ICheckpointTransferStory
    {
        void OnTransferCommitted(LevelEnd source);
        IEnumerable<string> GetTransferMessages(LevelEnd source, IEnumerable<string> fallback);
    }
}
