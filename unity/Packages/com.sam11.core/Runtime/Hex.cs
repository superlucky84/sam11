using System;
using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>뾰족한 쪽이 위인 헥스의 축 좌표</summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.Q + b.Q, a.R + b.R);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.Q - b.Q, a.R - b.R);
        public static HexCoord operator *(HexCoord a, int factor) => new HexCoord(a.Q * factor, a.R * factor);
        public static bool operator ==(HexCoord a, HexCoord b) => a.Equals(b);
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Q * 397) ^ R);
        public override string ToString() => $"{Q},{R}";
    }

    public static class Hex
    {
        /// <summary>동쪽부터 시계 반대 방향: 동, 북동, 북서, 서, 남서, 남동</summary>
        public static readonly IReadOnlyList<HexCoord> Directions = new[]
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1),
        };

        private static readonly double Sqrt3 = Math.Sqrt(3);

        public static int Distance(HexCoord a, HexCoord b)
        {
            int dq = a.Q - b.Q;
            int dr = a.R - b.R;
            return Math.Max(Math.Abs(dq), Math.Max(Math.Abs(dr), Math.Abs(dq + dr)));
        }

        public static HexCoord Neighbor(HexCoord coord, int direction) => coord + Directions[direction];

        /// <summary>바로 옆 칸이면 방향(0~5), 아니면 -1</summary>
        public static int DirectionIndex(HexCoord from, HexCoord to)
        {
            HexCoord delta = to - from;
            for (int i = 0; i < 6; i++)
                if (Directions[i] == delta) return i;
            return -1;
        }

        public static List<HexCoord> Ring(HexCoord center, int radius)
        {
            var result = new List<HexCoord>();
            if (radius < 0) return result;
            if (radius == 0)
            {
                result.Add(center);
                return result;
            }
            HexCoord current = center + Directions[4] * radius;
            for (int dir = 0; dir < 6; dir++)
            for (int i = 0; i < radius; i++)
            {
                result.Add(current);
                current += Directions[dir];
            }
            return result;
        }

        /// <summary>가운데부터 바깥으로, 반지름 안의 모든 칸</summary>
        public static List<HexCoord> Spiral(HexCoord center, int maxRadius)
        {
            var result = new List<HexCoord>();
            for (int r = 0; r <= maxRadius; r++) result.AddRange(Ring(center, r));
            return result;
        }

        /// <summary>직사각형 지도의 열과 행 → 축 좌표 (홀수 행이 오른쪽으로 반 칸 밀린다)</summary>
        public static HexCoord FromOffset(int col, int row) => new HexCoord(col - (row - (row & 1)) / 2, row);

        public static (int Col, int Row) ToOffset(HexCoord c) => (c.Q + (c.R - (c.R & 1)) / 2, c.R);

        /// <summary>칸 중심의 평면 좌표. 화면에서는 y를 지도의 남쪽 방향으로 쓴다.</summary>
        public static (double X, double Y) ToPlane(HexCoord c, double size) =>
            (size * (Sqrt3 * c.Q + Sqrt3 / 2 * c.R), size * 1.5 * c.R);

        public static HexCoord FromPlane(double x, double y, double size)
        {
            double fq = (Sqrt3 / 3 * x - y / 3) / size;
            double fr = 2.0 / 3 * y / size;
            return Round(fq, fr);
        }

        private static HexCoord Round(double fq, double fr)
        {
            double fs = -fq - fr;
            double q = Math.Floor(fq + 0.5);
            double r = Math.Floor(fr + 0.5);
            double s = Math.Floor(fs + 0.5);
            double dq = Math.Abs(q - fq);
            double dr = Math.Abs(r - fr);
            double ds = Math.Abs(s - fs);
            if (dq > dr && dq > ds) q = -r - s;
            else if (dr > ds) r = -q - s;
            return new HexCoord((int)q, (int)r);
        }
    }
}
