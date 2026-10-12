using System;
using System.Collections.Generic;
using System.Linq;

namespace Perception.Editor
{
    /// <summary>
    /// 只计算树墙外观的八邻接规则，不持有或修改 Tilemap、碰撞或场景对象。
    /// 位序顺时针 N=1、NE=2、E=4、SE=8、S=16、SW=32、W=64、NW=128。
    /// </summary>
    public static class CartoonHedgeTopology
    {
        public enum Block { Full, EdgeTop, EdgeLeft, ConvexTopLeft, ConcaveTopLeft }
        public enum Quadrant { TopLeft, TopRight, BottomLeft, BottomRight }

        public readonly struct Part
        {
            public readonly Block Source;
            public readonly bool FlipX;
            public readonly bool FlipY;
            public Part(Block source, bool flipX, bool flipY) { Source = source; FlipX = flipX; FlipY = flipY; }
        }

        private static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] Dy = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] Canonical = Enumerable.Range(0, 256).Select(Normalize).Distinct().OrderBy(value => value).ToArray();
        public static IReadOnlyList<int> Masks => Array.AsReadOnly(Canonical);

        // 对角只影响真正的内凹角。任一相邻正交方向缺墙时，对角值必须被忽略。
        public static int Normalize(int mask)
        {
            if (mask < 0 || mask > 255) throw new ArgumentOutOfRangeException(nameof(mask));
            if ((mask & 5) != 5) mask &= ~2;
            if ((mask & 20) != 20) mask &= ~8;
            if ((mask & 80) != 80) mask &= ~32;
            if ((mask & 65) != 65) mask &= ~128;
            return mask;
        }

        public static int ReadMask(Func<int, int, bool> hasWall, int x, int y)
        {
            if (hasWall == null) throw new ArgumentNullException(nameof(hasWall));
            int raw = 0;
            for (int i = 0; i < 8; i++) if (hasWall(x + Dx[i], y + Dy[i])) raw |= 1 << i;
            return Normalize(raw);
        }

        /// <summary>五个原始左上象限块经镜像放入四个固定128像素象限；没有缩窄、拉伸或换占格。</summary>
        public static Part Select(int mask, Quadrant quadrant)
        {
            mask = Normalize(mask);
            bool right = quadrant == Quadrant.TopRight || quadrant == Quadrant.BottomRight;
            bool bottom = quadrant == Quadrant.BottomLeft || quadrant == Quadrant.BottomRight;
            if ((int)quadrant < 0 || (int)quadrant > 3) throw new ArgumentOutOfRangeException(nameof(quadrant));
            int vertical = bottom ? 16 : 1, horizontal = right ? 4 : 64;
            int diagonal = bottom ? (right ? 8 : 32) : (right ? 2 : 128);
            bool connectsVertical = (mask & vertical) != 0, connectsHorizontal = (mask & horizontal) != 0;
            Block source = connectsVertical && connectsHorizontal
                ? ((mask & diagonal) != 0 ? Block.Full : Block.ConcaveTopLeft)
                : connectsHorizontal ? Block.EdgeTop : connectsVertical ? Block.EdgeLeft : Block.ConvexTopLeft;
            return new Part(source, right, bottom);
        }

        // 不依赖 Unity，可由离线命令直接执行，防止素材命名/象限协议在导入前悄然偏移。
        public static void ValidateProtocol()
        {
            if (Canonical.Length != 47) throw new InvalidOperationException("规范化邻接集合不是47种。");
            var signatures = new HashSet<string>();
            foreach (int mask in Canonical)
            {
                if (Normalize(mask) != mask) throw new InvalidOperationException("非规范化掩码。");
                var parts = Enumerable.Range(0, 4).Select(index => Select(mask, (Quadrant)index)).ToArray();
                if (!signatures.Add(string.Join(",", parts.Select(part => (int)part.Source))))
                    throw new InvalidOperationException("两种拓扑错误地选择了同一组四象限。");
                for (int i = 0; i < 4; i++)
                    if (parts[i].FlipX != (i % 2 == 1) || parts[i].FlipY != (i >= 2))
                        throw new InvalidOperationException("象限镜像方向错误。");
            }
            for (int raw = 0; raw < 256; raw++)
            {
                int mask = Normalize(raw);
                if ((raw & 85) != (mask & 85)) throw new InvalidOperationException("正交邻接被错误改变。");
                if (Normalize(mask) != mask) throw new InvalidOperationException("规范化不幂等。");
            }
            Require(0, Block.ConvexTopLeft, Block.ConvexTopLeft, Block.ConvexTopLeft, Block.ConvexTopLeft);
            Require(17, Block.EdgeLeft, Block.EdgeLeft, Block.EdgeLeft, Block.EdgeLeft);
            Require(68, Block.EdgeTop, Block.EdgeTop, Block.EdgeTop, Block.EdgeTop);
            Require(20, Block.ConvexTopLeft, Block.EdgeTop, Block.EdgeLeft, Block.ConcaveTopLeft);
            Require(81, Block.ConcaveTopLeft, Block.EdgeLeft, Block.ConcaveTopLeft, Block.EdgeLeft);
            Require(85, Block.ConcaveTopLeft, Block.ConcaveTopLeft, Block.ConcaveTopLeft, Block.ConcaveTopLeft);
            Require(255, Block.Full, Block.Full, Block.Full, Block.Full);
        }

        private static void Require(int mask, params Block[] expected)
        {
            for (int i = 0; i < 4; i++)
                if (Select(mask, (Quadrant)i).Source != expected[i])
                    throw new InvalidOperationException("L/T/窄墙回归用例失败：" + mask + "/" + i);
        }
    }
}
