using System.Collections.Generic;
using Perception.World;
using UnityEngine;

namespace Perception.Level04
{
    /// <summary>第四关无伤花瓣，仅表现与运动；没有碰撞体或伤害入口。</summary>
    public sealed class Level04PetalDrift : MonoBehaviour
    {
        [SerializeField] private WorldVisualGroup _world;
        [SerializeField] private Sprite[] _sprites;
        [SerializeField] private Material _material;
        [SerializeField] private Vector2 _area = new Vector2(29f, 2.5f);
        [SerializeField] private float _interval = 0.16f;
        private sealed class Petal
        {
            public SpriteRenderer Image;
            public Vector3 Origin;
            public float Age;
            public float Phase;
        }
        private readonly List<Petal> _petals = new List<Petal>();
        private float _timer;

        private void Update()
        {
            if (Time.timeScale <= 0f || _world == null || _sprites == null || _sprites.Length == 0) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f && _petals.Count < 48)
            {
                _timer = Mathf.Max(0.05f, _interval);
                var go = new GameObject("Level04 Harmless Petal", typeof(SpriteRenderer));
                go.transform.SetParent(transform, false);
                var image = go.GetComponent<SpriteRenderer>();
                image.sprite = _sprites[Random.Range(0, _sprites.Length)];
                image.sharedMaterial = _material;
                image.sortingOrder = 7;
                float size = Random.Range(0.08f, 0.13f);
                image.transform.localScale = Vector3.one * size / Mathf.Max(image.sprite.bounds.size.x, image.sprite.bounds.size.y);
                var origin = new Vector3(Random.Range(-_area.x / 2f, _area.x / 2f), _area.y / 2f, 0f);
                go.transform.localPosition = origin;
                _world.Register(image);
                _petals.Add(new Petal { Image = image, Origin = origin, Phase = Random.Range(0f, 6.28f) });
            }
            for (int i = _petals.Count - 1; i >= 0; i--)
            {
                var p = _petals[i];
                p.Age += Time.deltaTime;
                p.Image.transform.localPosition = p.Origin + new Vector3(Mathf.Sin(p.Age * 1.5f + p.Phase) * 0.2f, -p.Age * 0.4f, 0f);
                p.Image.transform.localRotation = Quaternion.Euler(0, 0, p.Phase * 57f + p.Age * 30f);
                if (p.Age * 0.4f > _area.y)
                {
                    _world.Unregister(p.Image);
                    Destroy(p.Image.gameObject);
                    _petals.RemoveAt(i);
                }
            }
        }
        private void OnDestroy()
        {
            if (_world != null) foreach (var p in _petals) _world.Unregister(p.Image);
        }
    }
}
