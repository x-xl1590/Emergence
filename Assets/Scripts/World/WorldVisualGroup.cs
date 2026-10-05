using System.Collections.Generic;
using UnityEngine;

namespace Perception.World
{
    /// <summary>仅隐藏渲染，不影响 Collider、AI、机关及其他对象生命周期。</summary>
    public sealed class WorldVisualGroup : MonoBehaviour
    {
        [SerializeField] private Renderer[] _renderers = new Renderer[0];
        private readonly HashSet<Renderer> _runtimeRenderers = new HashSet<Renderer>();
        public bool IsVisible { get; private set; }

        // 动态弹丸与碎散图形注册时立即继承当前可见性，闭眼生成也不会闪现一帧。
        public void Register(Renderer item)
        {
            if (item == null) return;
            _runtimeRenderers.Add(item);
            item.forceRenderingOff = !IsVisible;
        }

        public void Unregister(Renderer item)
        {
            if (!ReferenceEquals(item, null)) _runtimeRenderers.Remove(item);
        }

        public void SetVisible(bool visible)
        {
            IsVisible = visible;
            foreach (Renderer item in _renderers)
            {
                if (item != null) item.forceRenderingOff = !visible;
            }
            foreach (var item in _runtimeRenderers)
                if (item != null) item.forceRenderingOff = !visible;
        }
    }
}
