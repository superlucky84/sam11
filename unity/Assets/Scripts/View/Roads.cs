using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>
    /// 멀리서 보는 길과 뱃길 (RL-808). 멀수록 넓게 그려 언제나 같은 굵기로 보인다. 가까이서는 땅에 낸 흙길이 보이므로 지운다.
    /// </summary>
    public sealed class Roads
    {
        private const float From = 700, Full = 1300;

        private readonly Passage _ways;
        private readonly Continent _land;
        private readonly MeshRenderer _all, _chosen;
        private bool _choosing;

        public Roads(Passage ways, Continent land, Transform parent)
        {
            _ways = ways;
            _land = land;
            _all = Layer("길", new Color(.88f, .72f, .42f, .9f), 1, 0);
            _chosen = Layer("고른 길", new Color(1f, .70f, .16f, 1), 2.7f, 1);
            _all.GetComponent<MeshFilter>().sharedMesh = Ribbons(ways.Roads);

            MeshRenderer Layer(string name, Color tint, float wide, int order)
            {
                var layer = new GameObject(name);
                layer.transform.SetParent(parent, false);
                layer.AddComponent<MeshFilter>();
                var renderer = layer.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Art.Load("Road");
                renderer.sharedMaterial.SetColor("_Tint", tint);
                renderer.sharedMaterial.SetFloat("_Wide", wide);
                renderer.sharedMaterial.renderQueue += order;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return renderer;
            }
        }

        /// <summary>그 길들만 밝게 보여 준다. 비었으면 모두 같게 그린다.</summary>
        public void Choose(IEnumerable<Road> roads)
        {
            List<Road> chosen = roads.ToList();
            MeshFilter filter = _chosen.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = chosen.Count == 0 ? null : Ribbons(chosen);
            _choosing = chosen.Count > 0;
        }

        public void Follow(float distance)
        {
            float shown = Mathf.InverseLerp(From, Full, distance);
            _all.enabled = shown > 0;
            _chosen.enabled = _choosing;
            _all.sharedMaterial.SetFloat("_Shown", shown * (_choosing ? .55f : 1));
            _chosen.sharedMaterial.SetFloat("_Shown", 1);
            // 배로 가는 곳은 끊어진 선으로 그린다. 토막의 길이는 멀수록 길다.
            float dash = Mathf.Pow(2, Mathf.Round(Mathf.Log(Mathf.Max(200, distance) * .014f, 2)));
            _all.sharedMaterial.SetFloat("_Dash", dash);
            _chosen.sharedMaterial.SetFloat("_Dash", dash);
        }

        private Mesh Ribbons(IReadOnlyList<Road> roads)
        {
            var points = new List<Vector3>();
            var sides = new List<Vector3>();
            var along = new List<Vector3>();
            var corners = new List<int>();
            foreach (Road road in roads)
            {
                Vector3[] line = road.Route.Line.Select(p =>
                {
                    Vector3 at = _land.Place(p);
                    at.y = Mathf.Max(at.y, Ground.WaterLevel);
                    return at;
                }).ToArray();
                // 가파른 곳에서도 톱니처럼 들쭉날쭉하지 않게 높이를 고른다.
                float[] high = line.Select((_, i) => Enumerable.Range(-2, 5).Max(k => line[Mathf.Clamp(i + k, 0, line.Length - 1)].y)).ToArray();
                for (int i = 0; i < line.Length; i++) line[i].y = Enumerable.Range(-2, 5).Average(k => high[Mathf.Clamp(i + k, 0, line.Length - 1)]);
                float gone = 0;
                for (int i = 0; i < line.Length; i++)
                {
                    Vector3 way = line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)], side = new Vector3(way.z, 0, -way.x).normalized;
                    if (i > 0) gone += Vector3.Distance(line[i - 1], line[i]);
                    float water = _ways.ByBoat(road.Route.Line[i]) ? 1 : 0;
                    foreach (int s in new[] { -1, 1 })
                    {
                        points.Add(line[i]);
                        sides.Add(side * s);
                        along.Add(new Vector3(s, gone, water));
                    }
                    if (i == 0) continue;
                    int n = points.Count;
                    corners.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 });
                }
            }
            var mesh = new Mesh { name = "길", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetNormals(sides);
            mesh.SetUVs(0, along);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
