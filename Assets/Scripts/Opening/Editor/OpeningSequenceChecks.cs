using System;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    /// <summary>无需进入播放模式，菜单可重复验证关键输入边界。</summary>
    public static class OpeningSequenceChecks
    {
        [MenuItem("Perception/验证开场状态")]
        public static void Run()
        {
            foreach (int fps in new[] { 15, 30, 60, 120 })
            {
                float dt = 1f / fps;
                var state = NewState();
                Advance(state, fps * 30, dt, true);
                Check(state.Attempts == 1 && state.AwaitingRelease, "持续长按只能触发一次");

                for (int count = 2; count <= 4; count++)
                {
                    state.Step(dt, false);
                    Advance(state, fps * 6, dt, true);
                    Check(state.Attempts == count, "松开重按应恰好增加一次");
                    if (count < 4)
                    {
                        Check(state.Height == 0f, "前三次应拉回起点");
                        Check(state.Zoom > 5f, "挣扎后应扩大视野");
                    }
                }

                Advance(state, fps * 40, dt, true);
                Check(state.CurrentPhase == OpeningSequenceState.Phase.Settled, "第四次后应完成长距离演出并停稳");
                Check(state.Attempts == 4 && state.BreakProgress == 1f, "挣脱后不能出现第五次约束");
                Check(Mathf.Abs(state.Zoom - 5f) < 0.001f, "镜头应恢复正常尺度");
                Check(Mathf.Abs(state.Height - 150f) < 0.001f, "移动距离应达到 150 单位");

                var partial = NewState();
                Advance(partial, fps * 3, dt, false);
                Advance(partial, Mathf.Max(1, fps / 4), dt, true);
                Advance(partial, fps * 4, dt, false);
                Check(partial.Attempts == 0 && partial.Height == 0f, "未达到约束就松手不应计数");
                Check(NewState().Attempts == 0, "重建状态不应继承上轮次数");
            }
            var rope = new OpeningThreadDynamics(Vector3.zero, new Vector3(-2f, -3f),
                new Vector3(2f, -2f), new Vector3(5f, 4f), 48);
            Vector3 anchor = new Vector3(5f, 4f);
            for (int i = 0; i < 300; i++)
            {
                Vector3 start = Vector3.up * Mathf.Sin(i * 0.025f);
                rope.Step(start, anchor, 1f / 60f, i / 60f, 0.05f, false);
                Check(Vector3.Distance(rope.Points[0], start) < 0.0001f, "菱形端不能脱离");
                Check(Vector3.Distance(rope.Points[48], anchor) < 0.0001f, "圆环端必须固定");
                foreach (Vector3 point in rope.Points)
                    Check(!float.IsNaN(point.x) && point.magnitude < 30f, "拖拽模拟不能发散");
            }
            rope.Step(Vector3.zero, anchor, 1f / 60f, 6f, 0f, true);
            Check(Vector3.Distance(rope.Points[48], anchor) < 0.0001f, "断线后外端仍固定在环上");
            Debug.Log("开场状态验证通过：15/30/60/120 FPS 下长按防重复、提前松开、四次挣脱、镜头复位及新状态重置；分段悬线端点与稳定性通过。");
        }

        private static OpeningSequenceState NewState() => new OpeningSequenceState(5f, 1.5f, 1.6f, 2.5f, 150f);

        private static void Advance(OpeningSequenceState state, int frames, float deltaTime, bool held)
        {
            for (int i = 0; i < frames; i++) state.Step(deltaTime, held);
        }

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException("开场状态验证失败：" + description);
        }
    }
}
