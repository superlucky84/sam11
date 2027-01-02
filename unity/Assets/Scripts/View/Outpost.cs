using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>길목 하나의 모델. 관문은 골짜기를 막고 서고, 항구는 물을 본다 (RQ-38, DC-46). 모델은 art/post.py로 만든다.</summary>
    public sealed class Outpost
    {
        /// <summary>전장에 선 관문의 배율. 성벽이 관문의 세 칸과 그 옆의 비탈까지 뻗는 크기다.</summary>
        public const float InField = 1.7f;

        private const float FarFrom = 1700;

        private readonly Transform _root;
        private readonly GameObject _near, _far;
        /// <summary>전장의 관문이면 참. 전국 지도로 물러나는 동안 다른 길목과 같은 크기로 커진다.</summary>
        private readonly bool _home;
        /// <summary>전장의 항구가 물과 만나는 강둑. 크기가 바뀌어도 여기에 붙어 있다.</summary>
        private readonly Vector3? _bank;
        /// <summary>항구 모델의 가운데에서 강둑까지 (art/post.py의 SHORE)와, 마당에서 물까지의 높이(DEEP)</summary>
        private const float Shore = 9.1f, Drop = .665f;

        public WorldPost Post { get; }

        /// <summary>전국 지도의 길목</summary>
        public Outpost(WorldMap map, WorldPost post, Continent land, Art art, Transform parent)
            : this(map, post, land.Place(post.At), Front(post), art, parent, false) { }

        /// <summary>전장의 관문</summary>
        /// <param name="front">앞이 보는 방향 (북쪽이 0)</param>
        public Outpost(WorldMap map, WorldPost post, Vector3 at, float front, Art art, Transform parent) : this(map, post, at, front, art, parent, true) { }

        /// <summary>전장의 항구</summary>
        public Outpost(WorldMap map, WorldPost post, Ground.Quay quay, Art art, Transform parent)
            : this(map, post, quay.Bank, Mathf.Atan2(quay.Out.x, quay.Out.z) * Mathf.Rad2Deg, art, parent, true, "_field") => _bank = quay.Bank;

        private Outpost(WorldMap map, WorldPost post, Vector3 at, float front, Art art, Transform parent, bool home, string near = "")
        {
            _home = home;
            Post = post;
            _root = new GameObject(post.Name).transform;
            _root.SetParent(parent, false);
            // 모델의 앞은 성의 정문과 같아서, 돌리지 않으면 남쪽을 본다.
            _root.SetPositionAndRotation(at, Quaternion.Euler(0, 90 + front - 180, 0));
            string model = "post_" + Model(map, post);
            _near = Part(art.Mesh(model + near), true);
            _far = Part(art.Mesh(model + "_far"), false);

            GameObject Part(Mesh mesh, bool shadow)
            {
                var part = new GameObject(mesh.name);
                part.transform.SetParent(_root, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = art.Building;
                if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
                return part;
            }
        }

        /// <summary>앞이 보는 방향 (북쪽이 0). 관문은 딸린 도시의 바깥쪽을, 항구는 물 쪽을 본다.</summary>
        public static float Front(WorldPost post)
        {
            if (post.Kind == PostKind.Port) return (float)post.Turn;
            double turn = post.Turn * Mathf.Deg2Rad;
            bool outward = System.Math.Sin(turn) * (post.At.X - post.City.At.X) + System.Math.Cos(turn) * (post.At.Z - post.City.At.Z) > 0;
            return (float)post.Turn + (outward ? 0 : 180);
        }

        /// <summary>서쪽 산의 관문은 막돌로 쌓고, 장강의 항구는 흰 벽이다.</summary>
        public static string Model(WorldMap map, WorldPost post) => post.Kind == PostKind.Pass
            ? post.City.Style == "mountain" || post.City.Style == "frontier" ? "pass_2" : "pass_1"
            : map.Nearest(post.At, out _, out _).Name == "장강" ? "port_2" : "port_1";

        public void Follow(float distance)
        {
            float scale = _home ? Castle.Near(InField, distance) : Castle.Scale(distance);
            _root.localScale = Vector3.one * scale;
            if (_bank.HasValue)
                _root.position = _bank.Value - _root.right * (Shore * scale) + Vector3.up * (Ground.WaterLevel + Drop * scale);
            bool near = distance < FarFrom;
            if (_near.activeSelf == near && _far.activeSelf != near) return;
            _near.SetActive(near);
            _far.SetActive(!near);
        }
    }
}
