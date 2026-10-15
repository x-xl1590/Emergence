using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>任一支路完成即可进入终局，不强制玩家把两条路线都走一遍。</summary>
    public sealed class StarfieldFinalGate : MonoBehaviour
    {
        public StarfieldOneWayGate[] Routes;
        public Collider2D Barrier;
        public SpriteRenderer Image;
        public bool IsOpen { get; private set; }
        private void FixedUpdate()
        {
            if (IsOpen) return;
            foreach (var route in Routes)
                if (route != null && route.IsOpen)
                {
                    IsOpen=true; Barrier.enabled=false;
                    if(Image != null)Image.color=new Color(.75f,.8f,.95f,.12f);
                    return;
                }
        }
    }
}
