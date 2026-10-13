using UnityEngine;
using UnityEngine.Tilemaps;

namespace Perception.World
{
    /// <summary>统一零偏移的逐帧瓦片，草、叶与水各用四帧，不随机错开相邻切片。</summary>
    public sealed class CartoonAnimatedTile : Tile
    {
        [SerializeField] private Sprite[] _frames = new Sprite[0];
        [SerializeField] private float _framesPerSecond = 4f;

        public void Configure(Sprite[] frames, float framesPerSecond)
        {
            _frames = frames;
            _framesPerSecond = framesPerSecond;
            if (_frames != null && _frames.Length > 0) sprite = _frames[0];
        }

        public override bool GetTileAnimationData(Vector3Int position, ITilemap tilemap, ref TileAnimationData tileAnimationData)
        {
            if (_frames == null || _frames.Length < 2) return false;
            tileAnimationData.animatedSprites = _frames;
            tileAnimationData.animationSpeed = _framesPerSecond;
            tileAnimationData.animationStartTime = 0f;
            return true;
        }
    }
}
