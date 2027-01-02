using System.Linq;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View
{
    /// <summary>Plan은 진행하면 자동 부대가 갈 칸이다.</summary>
    public enum Mark : byte { None, Move, Select, Target, Hover, Plan }

    /// <summary>칸마다 표시할 것을 땅과 물의 셰이더에 넘긴다.</summary>
    public sealed class HexPaint
    {
        private readonly Texture2D _texture;
        private readonly Color32[] _pixels;
        private readonly int _width, _height;
        private bool _dirty = true;

        /// <param name="river">전장의 물. 배로 다니는 전장에서만 칸을 그린다.</param>
        public HexPaint(HexMap map, Material ground, Material river)
        {
            bool boats = map.Coords.Any(c => map[c] == Terrain.Port);
            _width = map.Width;
            _height = map.Height;
            _pixels = new Color32[_width * _height];
            foreach (HexCoord c in map.Coords)
            {
                (int col, int row) = Hex.ToOffset(c);
                bool lines = map[c] != Terrain.Mountain && map[c] != Terrain.City && map[c] != Terrain.Port && (boats || map[c] != Terrain.River);
                _pixels[row * _width + col] = new Color32(0, 0, (byte)(lines ? 255 : 0), 0);
            }
            _texture = new Texture2D(_width, _height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            foreach (Material material in boats ? new[] { ground, river } : new[] { ground })
            {
                material.SetTexture("_HexPaint", _texture);
                material.SetVector("_HexSize", new Vector4(Field.HexSize, _width, _height, Ground.WaterLevel));
            }
            Apply();
        }

        public void Clear()
        {
            for (int i = 0; i < _pixels.Length; i++) _pixels[i].r = _pixels[i].a = 0;
            _dirty = true;
        }

        /// <summary>한 가지 표시만 지운다.</summary>
        public void Clear(Mark mark)
        {
            for (int i = 0; i < _pixels.Length; i++)
                if (_pixels[i].r == (byte)mark) _pixels[i].r = 0;
            _dirty = true;
        }

        public void Set(HexCoord c, Mark mark)
        {
            (int col, int row) = Hex.ToOffset(c);
            if (col < 0 || row < 0 || col >= _width || row >= _height) return;
            _pixels[row * _width + col].r = (byte)mark;
            _dirty = true;
        }

        /// <summary>산이라 그리지 않던 칸의 선을 그린다. 아는 산길에 쓴다 (규칙서 RL-424).</summary>
        public void Open(HexCoord c)
        {
            (int col, int row) = Hex.ToOffset(c);
            _pixels[row * _width + col].b = 255;
            _dirty = true;
        }

        /// <summary>적 성이나 탑의 화살이 닿는 칸. 다른 표시와 겹쳐 보인다 (규칙서 RL-403, RL-417).</summary>
        public void Warn(HexCoord c)
        {
            (int col, int row) = Hex.ToOffset(c);
            if (col < 0 || row < 0 || col >= _width || row >= _height) return;
            _pixels[row * _width + col].a = 255;
            _dirty = true;
        }

        public void Apply()
        {
            if (!_dirty) return;
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            _dirty = false;
        }
    }
}
