using System.Collections.Generic;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>모델과 재질을 한곳에서 꺼낸다. 모델은 art/의 코드로 만든다.</summary>
    public sealed class Art
    {
        private readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

        // 엔진은 셰이더 전역 값이나 선언하지 않은 재질 값에 든 그림을 쓰는 것으로 치지 않는다.
        // 여기서 붙잡지 않으면 장면을 다시 부를 때 지워진다.
        private readonly Texture2D _noise = Picture("noise"), _bumps = Picture("bumps"), _leaves = Picture("leaves");

        public readonly Material Ground, Water, Sky, Building, Pine, Broad, Grass;

        public Art()
        {
            Ground = Load("Ground");
            Water = Load("Water");
            Sky = Load("Sky");
            Building = Load("Building");
            Grass = Load("Grass");
            Pine = Load("Foliage");
            SetLeaves(Pine, 0, new Color(.030f, .060f, .020f), new Color(.075f, .115f, .032f), new Color(.110f, .130f, .040f), .6f);
            Broad = Load("Foliage");
            SetLeaves(Broad, 1, new Color(.070f, .105f, .022f), new Color(.150f, .165f, .038f), new Color(.270f, .165f, .035f), 1f);
            Shader.SetGlobalTexture("_Noise", _noise);
            Shader.SetGlobalTexture("_Bumps", _bumps);
        }

        public static Material Load(string shader) => new Material(Resources.Load<Shader>("Shaders/" + shader)) { name = shader };

        private static Texture2D Picture(string name) => Resources.Load<Texture2D>("Textures/" + name);

        private void SetLeaves(Material m, int side, Color a, Color b, Color c, float sway)
        {
            m.SetTexture("_Leaves", _leaves);
            m.SetFloat("_LeafSide", side);
            // 수식으로 정한 선형 값이라 색 공간 변환 없이 그대로 넘긴다.
            m.SetVector("_LeafA", a);
            m.SetVector("_LeafB", b);
            m.SetVector("_LeafC", c);
            m.SetFloat("_Sway", sway);
        }

        public Mesh Mesh(string name)
        {
            if (_meshes.TryGetValue(name, out Mesh mesh)) return mesh;
            mesh = Resources.Load<GameObject>("Models/" + name).GetComponentInChildren<MeshFilter>().sharedMesh;
            return _meshes[name] = mesh;
        }

        public static Texture2D Glyph(string faction) => Resources.Load<Texture2D>("Banners/" + faction);

        /// <summary>장수의 얼굴. 아직 그리지 않았으면 그림자다 (규칙서 RL-450).</summary>
        public static Texture2D Portrait(string key)
        {
            var face = Resources.Load<Texture2D>("Portraits/" + key);
            return face != null ? face : Resources.Load<Texture2D>("Portraits/general");
        }
    }
}
