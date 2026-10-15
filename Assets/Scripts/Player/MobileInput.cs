using UnityEngine;

namespace Perception.Player
{
    /// <summary>触屏命令缓存；沿用原玩家控制器的限制和判定。</summary>
    public static class MobileInput
    {
        public static Vector2 Move { get; set; }
        private static bool _interact;
        public static void Interact() => _interact = true;
        public static bool ConsumeInteract()
        {
            bool value = _interact;
            _interact = false;
            return value;
        }
        public static void Clear() { Move = Vector2.zero; _interact = false; }
    }
}
