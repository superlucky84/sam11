using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>
    /// 성 하나 (RQ-35, DC-43). 성 안은 가까이에서 쓸 모델과 멀리에서 쓸 모델이 있고, 성 밖은 전국 지도에서만 그린다.
    /// 모델은 art/city.py로 만든다.
    /// </summary>
    public sealed class Castle
    {
        /// <summary>전국 지도에서 성을 키우는 배율. 전장의 성은 발자국 일곱 칸에 맞춘 1배다.</summary>
        public const float Grown = 3.3f;
        /// <summary>성 안의 반지름 (1배일 때)</summary>
        public const float Radius = 19;

        private const float FarFrom = 1900, OutsideUntil = 2600;
        private const int Dock = 500, Boat = 600;

        private readonly Transform _root;
        private readonly MeshRenderer _near, _far, _outside;
        /// <summary>전장의 성이면 참. 전장에서는 1배이고, 전국 지도로 물러나는 동안 다른 성과 같은 크기로 커진다.</summary>
        private readonly bool _home;
        /// <summary>전장에서 선 자리와 전국 지도에서 선 자리. 강둑의 성은 전장에서 물에 더 가깝다.</summary>
        private readonly Vector3 _at, _rest;
        /// <summary>다른 거점의 전장 안에 있으면 참. 싸움을 보는 동안에는 감추고, 물러나면 전장의 성과 함께 커진다.</summary>
        private readonly bool _inField;

        /// <summary>전장의 성</summary>
        /// <param name="rest">전국 지도에서 선 자리</param>
        /// <param name="turn">정문이 보는 방향. 0이면 남쪽이다.</param>
        public Castle(WorldCity city, Vector3 at, Vector3 rest, float turn, Art art, Transform parent) : this(city, at, turn, art, parent, true) => _rest = rest;

        /// <summary>전국 지도의 성. 가까운 강이 있으면 강 쪽으로 한 면을 맞춘다.</summary>
        /// <param name="lots">시설을 짓는 땅. 그곳에 있던 성 밖의 그림은 걷어 낸다. 없으면 null</param>
        public Castle(WorldMap map, WorldCity city, Continent land, Art art, Transform parent, CityLand lots)
            : this(city, land.Place(city.At), (float)map.Facing(city), art, parent, false)
        {
            _inField = land.InField(city.At);
            _outside = Part("성 밖", Surround(art.Mesh("out_" + Outskirts(map, city)), land, lots), art, _root);
            _outside.transform.localScale = Vector3.one;
        }

        private Castle(WorldCity city, Vector3 at, float turn, Art art, Transform parent, bool home)
        {
            _home = home;
            _at = _rest = at;
            _root = new GameObject(city.Name).transform;
            _root.SetParent(parent, false);
            // 모델의 정문은 모델의 오른쪽에 있다. turn이 0이면 남쪽을 본다.
            _root.SetPositionAndRotation(at, Quaternion.Euler(0, 90 + turn, 0));
            _near = Part("성", art.Mesh("city_" + city.Castle), art, _root);
            _far = Part("먼 성", art.Mesh($"city_{city.Castle}_far"), art, _root);
            _far.shadowCastingMode = ShadowCastingMode.Off;
            _root.localScale = Vector3.one * (home ? 1 : Grown);
        }

        private static MeshRenderer Part(string name, Mesh mesh, Art art, Transform root)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.Building;
            return renderer;
        }

        /// <summary>성 밖 모델의 이름. 물가의 성이라도 곁에 강이 없으면 나루 대신 길과 논을 둔다.</summary>
        public static string Outskirts(WorldMap map, WorldCity city) => city.Style == "river" && !map.ByRiver(city, out _) ? "delta" : city.Style;

        /// <summary>그 거리에서 전국 지도의 성을 키우는 배율</summary>
        public static float Scale(float distance) => Mathf.Clamp(distance / 900, Grown, 7.5f);

        /// <summary>전장에 선 거점의 배율. 전장에서는 field이고, 물러나는 동안 전국 지도의 크기로 커진다.</summary>
        public static float Near(float field, float distance) => Mathf.Lerp(field, Scale(distance), Leaving(distance));

        /// <summary>전장에서 전국 지도로 얼마나 물러났는지 (0~1)</summary>
        private static float Leaving(float distance) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(CameraRig.Wide, FieldUntil, distance));

        /// <summary>이보다 멀면 전장이 아니라 전국 지도를 보는 것이다.</summary>
        public const float FieldUntil = 1150;

        public float ScaleAt(float distance) => _home || _inField ? Near(1, distance) : Scale(distance);

        public void Follow(float distance)
        {
            bool shown = !_inField || distance > CameraRig.Wide;
            if (_root.gameObject.activeSelf != shown) _root.gameObject.SetActive(shown);
            if (_home) _root.position = Vector3.Lerp(_at, _rest, Leaving(distance));
            _root.localScale = Vector3.one * ScaleAt(distance);
            _near.enabled = distance < FarFrom;
            _far.enabled = !_near.enabled;
            if (_outside != null) _outside.enabled = distance < OutsideUntil && (!_inField || distance > FieldUntil);
        }

        /// <summary>
        /// 성 밖의 밭, 집, 나무를 땅의 높이에 맞춘다. 물에 걸친 덩어리는 빼고, 나루는 물가에만, 배는 물 위에만 둔다.
        /// </summary>
        private Mesh Surround(Mesh source, Continent land, CityLand lots)
        {
            Vector3[] points = source.vertices;
            var codes = new List<Vector2>();
            source.GetUVs(1, codes);
            var wet = new Dictionary<int, (int Wet, int Deep, int All)>();
            var centre = new Dictionary<int, Vector3>();
            var ground = new float[points.Length];
            var cleared = new HashSet<int>();
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = _root.TransformPoint(points[i]);
                ground[i] = land.Height(p.x, p.z);
                int patch = Mathf.RoundToInt(codes[i].y);
                if (lots?.At(land.ToMap(p)) != null) cleared.Add(patch);
                wet.TryGetValue(patch, out (int Wet, int Deep, int All) n);
                wet[patch] = (n.Wet + (ground[i] < Ground.WaterLevel + .3f ? 1 : 0), n.Deep + (ground[i] < Ground.WaterLevel - 1.2f ? 1 : 0), n.All + 1);
                centre.TryGetValue(patch, out Vector3 sum);
                centre[patch] = sum + p;
            }
            // 성과 그 자리 사이에 강이 있으면 길도 밭도 이어지지 않는다.
            bool Across(Vector3 to)
            {
                for (float t = .5f; t < 1; t += .05f)
                {
                    Vector3 p = Vector3.Lerp(_root.position, to, t);
                    if (land.Height(p.x, p.z) < Ground.WaterLevel) return true;
                }
                return false;
            }
            var kept = new HashSet<int>(wet.Where(w => !cleared.Contains(w.Key) && (w.Key >= Boat ? w.Value.Deep == w.Value.All
                : w.Key >= Dock ? w.Value.Wet * 5 > w.Value.All * 2 : w.Value.Wet == 0 && !Across(centre[w.Key] / w.Value.All))).Select(w => w.Key));
            float scale = _root.localScale.y, level = _root.position.y;
            for (int i = 0; i < points.Length; i++)
            {
                int patch = Mathf.RoundToInt(codes[i].y);
                if (patch < Dock) points[i].y += (ground[i] - level) / scale;
                else if (patch >= Boat) points[i].y += (Ground.WaterLevel - level) / scale;
            }
            int[] corners = source.triangles;
            var used = new List<int>(corners.Length);
            for (int i = 0; i < corners.Length; i += 3)
            {
                if (!kept.Contains(Mathf.RoundToInt(codes[corners[i]].y))) continue;
                used.Add(corners[i]);
                used.Add(corners[i + 1]);
                used.Add(corners[i + 2]);
            }
            var mesh = Object.Instantiate(source);
            mesh.name = _root.name + " 밖";
            mesh.vertices = points;
            mesh.triangles = used.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
