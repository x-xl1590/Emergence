using System;
using Perception.World;
using UnityEditor;
using UnityEngine;

namespace Perception.EditorTests
{
    public static class ReferenceFlightChecks
    {
        [MenuItem("Perception/符号演出/验证离环与镜头轨迹")]
        public static void Run()
        {
            float previousHeight = 0f;
            for (int i = 0; i <= 5200; i++)
            {
                float t = i * .01f;
                var pose = new ReferenceFlightPose(t, 8.3f, 3f, .18f);
                Require(pose.Height >= previousHeight - .0001f, "飞行发生倒退");
                if (t <= 4f) Require(Mathf.Abs(pose.Zoom - 8.3f) < .0001f, "离环前提前变焦");
                if (pose.Height <= 8.43f + .2f) Require(Mathf.Abs(pose.Zoom - 8.3f) < .0001f, "菱形未完全出环即拉远");
                previousHeight = pose.Height;
            }
            foreach (float knot in new[] { 4f, 12f, 13f, 38f, 39f })
            {
                var a = new ReferenceFlightPose(knot - .001f, 8.3f, 3f, .18f);
                var b = new ReferenceFlightPose(knot, 8.3f, 3f, .18f);
                var c = new ReferenceFlightPose(knot + .001f, 8.3f, 3f, .18f);
                Require(Mathf.Abs((b.Height - a.Height) - (c.Height - b.Height)) < .0001f, "阶段交界速度不连续");
            }
            var end = new ReferenceFlightPose(52f, 8.3f, 3f, .18f);
            Require(Mathf.Abs(end.Zoom - 3f) < .0001f && Mathf.Abs(end.Height-end.CameraHeight) < .0001f, "结束镜头未恢复");
            Require(Mathf.Abs(end.Height - 180f) < .001f, "结束高度不正确");
            Debug.Log("REFERENCE_FLIGHT_CHECKS_PASS: no zoom before departure; monotonic flight; continuous segment velocity; normal framing restored at 52s.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
