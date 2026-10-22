#if UNITY_EDITOR
using System;
using UnityEngine;

namespace Perception.Configuration.EditorTools.Tests
{
    [Flags]
    public enum FixtureSenses { None = 0, Vision = 1, Hearing = 2, Touch = 4, Smell = 8, All = 15 }

    // 仅用于隔离 Editor 验证；不挂原场景，不进入游戏程序集。
    public sealed class DesignerConfigFixture : ScriptableObject
    {
        [Min(1f)] public float _speed = 2f;
        [Range(0f, 1f)] public float _gain = .5f;
        public bool _enabled = true;
        public string _text = "原第一行\r\n原第二行";
        public FixtureSenses _flags = FixtureSenses.Vision;
        public FixtureSenses[] _flagsArray = { FixtureSenses.Hearing };
        public Vector3 _vector = new Vector3(1f, 2f, 3f);
        public AudioClip _clip;
    }
}
#endif
