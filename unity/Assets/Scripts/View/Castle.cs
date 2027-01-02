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

        /// <summary>전장의 성</summary>
        public Castle(WorldCity city, Vector3 at, Art art, Transform parent) : this(city, at, 0, art, parent, true) { }

        /// <summary>전국 지도의 성. 가까운 강이 있으면 강 쪽으로 한 면을 맞춘다.</summary>
        public Castle(WorldMap map, WorldCity city, Continent land, Art art, Transform parent)
            : this(city, land.Place(city.At), Facing(map, city), art, parent, false)
        {
            _outside = Part("성 밖", Surround(art.Mesh("out_" + Outskirts(map, city)), land), art, _root);
            _outside.transform.localScale = Vector3.one;
        }

        private Castle(WorldCity city, Vector3 at, float turn, Art art, Transform parent, bool home)
        {
            _home = home;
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

        /// <summary>정문이 남쪽에서 벗어나는 각도. 물가의 성은 정문이 강을 보고, 다른 성은 가장 가까운 면을 강둑에 맞춘다.</summary>
        public static float Facing(WorldMap map, WorldCity city)
        {
            if (!ByRiver(map, city, out WorldPoint bank)) return 0;
            float turn = Vector3.SignedAngle(Vector3.back, new Vector3((float)(bank.X - city.At.X), 0, (float)(bank.Z - city.At.Z)), Vector3.up);
            return city.Style == "river" ? turn : Mathf.DeltaAngle(0, turn - Mathf.Round(turn / 90) * 90);
        }

        private static bool ByRiver(WorldMap map, WorldCity city, out WorldPoint bank)
        {
            WorldBand river = map.Nearest(city.At, out bank);
            return river != null && city.At.DistanceTo(bank) - river.HalfWidth < 170;
        }

        /// <summary>성 밖 모델의 이름. 물가의 성이라도 곁에 강이 없으면 나루 대신 길과 논을 둔다.</summary>
        public static string Outskirts(WorldMap map, WorldCity city) => city.Style == "river" && !ByRiver(map, city, out _) ? "delta" : city.Style;

        /// <summary>그 거리에서 전국 지도의 성을 키우는 배율</summary>
        public static float Scale(float distance) => Mathf.Clamp(distance / 900, Grown, 6);

        public float ScaleAt(float distance) => _home ? Mathf.Lerp(1, Scale(distance), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(CameraRig.Wide, 1150, distance))) : Scale(distance);

        public void Follow(float distance)
        {
            _root.localScale = Vector3.one * ScaleAt(distance);
            _near.enabled = distance < FarFrom;
            _far.enabled = !_near.enabled;
            if (_outside != null) _outside.enabled = distance < OutsideUntil;
        }

        /// <summary>
        /// 성 밖의 밭, 집, 나무를 땅의 높이에 맞춘다. 물에 걸친 덩어리는 빼고, 나루는 물가에만, 배는 물 위에만 둔다.
        /// </summary>
        private Mesh Surround(Mesh source, Continent land)
        {
            Vector3[] points = source.vertices;
            var codes = new List<Vector2>();
            source.GetUVs(1, codes);
            var wet = new Dictionary<int, (int Wet, int Deep, int All)>();
            var centre = new Dictionary<int, Vector3>();
            var ground = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = _root.TransformPoint(points[i]);
                ground[i] = land.Height(p.x, p.z);
                int patch = Mathf.RoundToInt(codes[i].y);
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
            var kept = new HashSet<int>(wet.Where(w => w.Key >= Boat ? w.Value.Deep == w.Value.All
                : w.Key >= Dock ? w.Value.Wet * 5 > w.Value.All * 2 : w.Value.Wet == 0 && !Across(centre[w.Key] / w.Value.All)).Select(w => w.Key));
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
