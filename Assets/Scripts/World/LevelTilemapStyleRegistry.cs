using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.World
{
    /// <summary>保存同一场景内各关卡的瓦片材质归属；不控制感官、显隐或碰撞。</summary>
    [DisallowMultipleComponent]
    public sealed class LevelTilemapStyleRegistry : MonoBehaviour
    {
        [Serializable]
        public sealed class TilemapEntry
        {
            [SerializeField] private TilemapRenderer _renderer;
            [SerializeField] private bool _managed = true;
            [SerializeField] private Material _originalMaterial;
            [SerializeField] private Material _overrideMaterial;

            public TilemapRenderer Renderer => _renderer;
            public bool Managed { get => _managed; set => _managed = value; }
            public Material OriginalMaterial => _originalMaterial;
            public Material OverrideMaterial { get => _overrideMaterial; set => _overrideMaterial = value; }

            public TilemapEntry(TilemapRenderer renderer)
            {
                _renderer = renderer;
                _originalMaterial = renderer != null ? renderer.sharedMaterial : null;
            }
        }

        [Serializable]
        public sealed class LevelGroup
        {
            [SerializeField] private string _key;
            [SerializeField] private string _displayName;
            [SerializeField] private bool _managed = true;
            [SerializeField] private List<TilemapEntry> _tilemaps = new List<TilemapEntry>();

            public string Key => _key;
            public string DisplayName { get => _displayName; set => _displayName = value; }
            public bool Managed { get => _managed; set => _managed = value; }
            public List<TilemapEntry> Tilemaps => _tilemaps;

            public LevelGroup(string key, string displayName)
            {
                _key = key;
                _displayName = displayName;
            }
        }

        [SerializeField] private List<LevelGroup> _groups = new List<LevelGroup>();
        public List<LevelGroup> Groups => _groups;

        // 一个 Tilemap 只属于一组；新增组不抢占用户已有归属，也不凭位置猜关卡。
        public LevelGroup RegisterGroup(string key, string displayName, IEnumerable<TilemapRenderer> renderers)
        {
            LevelGroup group = _groups.Find(item => item.Key == key);
            if (group == null)
            {
                group = new LevelGroup(key, displayName);
                _groups.Add(group);
            }
            if (renderers == null) return group;
            foreach (TilemapRenderer renderer in renderers)
            {
                if (renderer == null || Contains(renderer)) continue;
                group.Tilemaps.Add(new TilemapEntry(renderer));
            }
            return group;
        }

        public bool Contains(TilemapRenderer renderer)
        {
            return _groups.Exists(group => group.Tilemaps.Exists(entry => entry.Renderer == renderer));
        }

        // 重建派生树冠后调用本方法，恢复用户在工具中保存的每关材质配置。
        // Renderer.enabled、forceRenderingOff、Tilemap 色值与 Sorting Order 均由原系统维护。
        public int ApplyConfiguredMaterials()
        {
            int changed = 0;
            foreach (LevelGroup group in _groups)
            {
                if (!group.Managed) continue;
                foreach (TilemapEntry entry in group.Tilemaps)
                {
                    if (!entry.Managed || entry.Renderer == null || entry.OverrideMaterial == null) continue;
                    if (entry.Renderer.sharedMaterial == entry.OverrideMaterial) continue;
                    entry.Renderer.sharedMaterial = entry.OverrideMaterial;
                    changed++;
                }
            }
            return changed;
        }
    }
}
