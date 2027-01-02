using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>Shore는 배를 대고 내릴 수 있는 모래톱, Port는 항구가 차지한 칸이다 (규칙서 RL-411). Trail은 아는 세력의 지도에만 있다 (RL-424).</summary>
    public enum Terrain { Plain, Forest, Mountain, River, Ford, Road, City, Gate, Plot, Shore, Port, Trail }

    /// <summary>병과. 충차(Ram)와 정란(Belfry)은 공성 병기다 (규칙서 RL-404).</summary>
    public enum Branch { Sword, Spear, Halberd, Bow, Cavalry, Ram, Belfry }

    public sealed class HexMap
    {
        private readonly Dictionary<HexCoord, Terrain> _tiles = new Dictionary<HexCoord, Terrain>();
        private readonly List<HexCoord> _coords = new List<HexCoord>();

        public int Width { get; }
        public int Height { get; }

        /// <summary>넣은 순서가 늘 같은 칸 목록. 규칙에서 칸을 훑을 때는 이 목록을 쓴다.</summary>
        public IReadOnlyList<HexCoord> Coords => _coords;

        public HexMap(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public void Set(HexCoord coord, Terrain terrain)
        {
            if (!_tiles.ContainsKey(coord)) _coords.Add(coord);
            _tiles[coord] = terrain;
        }

        /// <summary>몇 칸의 지형만 다른 지도</summary>
        internal HexMap With(IEnumerable<HexCoord> cells, Terrain terrain)
        {
            var map = new HexMap(Width, Height);
            foreach (HexCoord c in _coords) map.Set(c, _tiles[c]);
            foreach (HexCoord c in cells) map.Set(c, terrain);
            return map;
        }

        public bool Contains(HexCoord coord) => _tiles.ContainsKey(coord);

        public bool TryGet(HexCoord coord, out Terrain terrain) => _tiles.TryGetValue(coord, out terrain);

        public Terrain this[HexCoord coord] => _tiles[coord];
    }
}
