using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>길목 하나의 모델. 관문은 골짜기를 막고 서고, 항구는 물을 본다 (RQ-38, DC-46). 모델은 art/post.py로 만든다.</summary>
    public sealed class Outpost
    {
        private const float FarFrom = 1700;

        private readonly Transform _root;
        private readonly GameObject _near, _far;

        public WorldPost Post { get; }

        public Outpost(WorldMap map, WorldPost post, Continent land, Art art, Transform parent)
        {
            Post = post;
            _root = new GameObject(post.Name).transform;
            _root.SetParent(parent, false);
            // 모델의 앞은 성의 정문과 같아서, 돌리지 않으면 남쪽을 본다.
            _root.SetPositionAndRotation(land.Place(post.At), Quaternion.Euler(0, 90 + Front(post) - 180, 0));
            string model = "post_" + Model(map, post);
            _near = Part(art.Mesh(model), true);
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
            _root.localScale = Vector3.one * Castle.Scale(distance);
            bool near = distance < FarFrom;
            if (_near.activeSelf == near && _far.activeSelf != near) return;
            _near.SetActive(near);
            _far.SetActive(!near);
        }
    }
}
