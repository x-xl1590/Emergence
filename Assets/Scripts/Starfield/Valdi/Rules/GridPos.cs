using System;

namespace Perception.Starfield.Valdi
{
    /// <summary>Integer coordinates; positive Y points down, as in the authored maps.</summary>
    public struct GridPos : IEquatable<GridPos>
    {
        public readonly int X;
        public readonly int Y;

        public GridPos(int x, int y) { X = x; Y = y; }

        public static readonly GridPos Zero = new GridPos(0, 0);
        public static readonly GridPos Up = new GridPos(0, -1);
        public static readonly GridPos Right = new GridPos(1, 0);
        public static readonly GridPos Down = new GridPos(0, 1);
        public static readonly GridPos Left = new GridPos(-1, 0);
        public static readonly GridPos[] Directions = { Up, Right, Down, Left };

        public bool Equals(GridPos other) { return X == other.X && Y == other.Y; }
        public override bool Equals(object obj) { return obj is GridPos && Equals((GridPos)obj); }
        public override int GetHashCode() { unchecked { return (X * 397) ^ Y; } }
        public override string ToString() { return "(" + X + ", " + Y + ")"; }
        public static GridPos operator +(GridPos a, GridPos b) { return new GridPos(a.X + b.X, a.Y + b.Y); }
        public static GridPos operator -(GridPos a, GridPos b) { return new GridPos(a.X - b.X, a.Y - b.Y); }
        public static bool operator ==(GridPos a, GridPos b) { return a.Equals(b); }
        public static bool operator !=(GridPos a, GridPos b) { return !a.Equals(b); }

        public static bool TryDirection(char letter, out GridPos direction)
        {
            switch (letter)
            {
                case 'U': direction = Up; return true;
                case 'R': direction = Right; return true;
                case 'D': direction = Down; return true;
                case 'L': direction = Left; return true;
                default: direction = Zero; return false;
            }
        }
    }
}
