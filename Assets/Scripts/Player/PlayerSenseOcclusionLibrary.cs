using System;
using Perception.Senses;
using UnityEngine;

namespace Perception.Player
{
    /// <summary>只保存原画像素中的遮挡素材与四向锚点，不保存运行中的感官状态。</summary>
    [CreateAssetMenu(menuName = "Perception/人物感官遮挡库", fileName = "PlayerSenseOcclusionLibrary")]
    public sealed class PlayerSenseOcclusionLibrary : ScriptableObject
    {
        [Tooltip("下、上、左、右，每个方向四张；必须与人物 Animator 使用同一 Sprite 引用。")]
        public Sprite[] characterFrames = new Sprite[16];

        [Tooltip("人物原画单格尺寸，锚点均使用该尺寸下的左上角像素坐标。")]
        public Vector2 characterCellSize = new Vector2(1024f, 1408f);

        [Tooltip("五个独立部位：左右耳、面罩、左右手套。")]
        public Part[] parts = Array.Empty<Part>();

        [Serializable]
        public sealed class Part
        {
            public string id;
            public SenseKind sense;

            [Tooltip("同一部位八张特效 Sprite；完整循环为 0.8 秒。")]
            public Sprite[] frames = new Sprite[8];

            [Tooltip("遮挡素材原始像素尺寸；与方向 artExtent 相除得到局部缩放。")]
            public Vector2 baseArtExtent = new Vector2(128f, 128f);

            [Tooltip("顺序为下、上、左、右；每方向各有四个步态锚点。")]
            public Placement[] directions = new Placement[4];
        }

        [Serializable]
        public sealed class Placement
        {
            public bool visible = true;
            public Vector2 artExtent = new Vector2(128f, 128f);

            [Tooltip("四个步态中的部位中心，使用人物原画左上角像素坐标。")]
            public Vector2[] centers = new Vector2[4];

            [Tooltip("四个步态的 Z 旋转角度，逆时针为正。")]
            public float[] angles = new float[4];

            public bool mirrorX;
            public int sortingOffset = 1;
        }
    }
}
