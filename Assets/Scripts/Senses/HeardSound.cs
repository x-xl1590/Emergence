using Perception.World;
using UnityEngine;

namespace Perception.Senses
{
    public readonly struct HeardSound
    {
        public readonly SoundEvent Sound;
        public readonly Vector2 Direction;
        public readonly float Distance, Strength;
        public HeardSound(SoundEvent sound, Vector2 direction, float distance, float strength)
        {
            Sound = sound; Direction = direction; Distance = distance; Strength = strength;
        }
    }
}
