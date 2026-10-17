using System.Collections.Generic;
using Perception.Player;
using Perception.World;
using UnityEngine;
using UnityEngine.Tilemaps;
namespace Perception.Starfield
{
    /// <summary>冰台只管理脚下支撑和走过后的淡出；旧迹仍由原 ScentTrail 系统记录。</summary>
    public sealed class StarfieldIceMemory : MonoBehaviour
    {
        public PlayerController Player;
        public Tilemap Ice;
        public Tilemap Floor;
        public Rect Area;
        public float FadeDelay = 1.4f;
        private readonly Dictionary<Vector3Int, float> _visited = new Dictionary<Vector3Int, float>();
        private readonly List<Vector3Int> _faded = new List<Vector3Int>();
        private Health _health;
        private void Start() => _health = Player.GetComponent<Health>();
        private void Update()
        {
            if (Time.deltaTime <= 0f || !Player.isActiveAndEnabled || _health.IsDead) return;
            Vector2 point = Player.transform.position;
            if (Area.Contains(point))
            {
                var cell = Floor.WorldToCell(point);
                if (!Floor.HasTile(cell) && !Ice.HasTile(Ice.WorldToCell(point)))
                { _health.TryEndLife(Health.DamageSource.Fall); return; }
                var iceCell = Ice.WorldToCell(point);
                if (Ice.HasTile(iceCell) && !_visited.ContainsKey(iceCell)) _visited.Add(iceCell, Time.time);
            }
            _faded.Clear();
            foreach (var item in _visited)
            {
                float alpha = 1f - Mathf.Clamp01((Time.time - item.Value - FadeDelay) / 1.2f);
                Ice.SetTileFlags(item.Key, TileFlags.None);
                Ice.SetColor(item.Key, new Color(.65f, .86f, 1f, alpha));
                if (alpha <= 0f) _faded.Add(item.Key);
            }
            // 不删除 Tile：透明冰仍然承重，也能按原有轨迹返回。
            foreach (var cell in _faded) _visited[cell] = float.NegativeInfinity;
        }
    }
}
