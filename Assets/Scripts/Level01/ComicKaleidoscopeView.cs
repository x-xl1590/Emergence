using UnityEngine;
using UnityEngine.UI;

namespace Perception.Level01
{
    /// <summary>固定画格内的五段镜像演出；合成原画扇区，不旋转或移动画框。</summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class ComicKaleidoscopeView : MonoBehaviour
    {
        private RenderTexture _source;
        private Material _material;
        private RawImage _image;
        public float Elapsed { get; private set; }
        public int CurrentStyle => Mathf.Clamp(Mathf.FloorToInt((Elapsed - 5f) / 2.3f), 0, 4);

        public void Initialize(Texture2D[] panels, Shader shader)
        {
            _image = GetComponent<RawImage>();
            _image.raycastTarget = false;
            _source = new RenderTexture(1080, 557, 0, RenderTextureFormat.ARGB32);
            _source.name = "Comic kaleidoscope original composite";
            _source.wrapMode = TextureWrapMode.Mirror;
            _source.Create();
            _material = new Material(shader) { name = "Comic kaleidoscope instance" };
            var previous = RenderTexture.active;
            RenderTexture.active = _source;
            GL.Clear(false, true, Color.clear);
            for (int i = 5; i < 13; i++) Graphics.Blit(panels[i], _source, _material, 1);
            RenderTexture.active = previous;
            _image.texture = _source;
            _image.material = _material;
            SetElapsed(0);
        }

        // 只有父漫画序列的非缩放 Tick 可以改变演出时间。
        public void SetElapsed(float elapsed)
        {
            Elapsed = Mathf.Max(0, elapsed);
            if (_material != null) _material.SetFloat("_Elapsed", Elapsed);
        }

        private void OnDestroy()
        {
            if (_source != null) { _source.Release(); Destroy(_source); }
            if (_material != null) Destroy(_material);
        }
    }
}
