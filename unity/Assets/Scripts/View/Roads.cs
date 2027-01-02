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
        private readonly MeshRenderer _all, _chosen, _march, _threat, _supply, _broken;
        private bool _choosing, _marching, _threatened, _supplied, _cut, _wide;

        public Roads(Passage ways, Continent land, Transform parent)
        {
            _ways = ways;
            _land = land;
            _all = Layer("길", new Color(.88f, .72f, .42f, .9f), 1, 0);
            _chosen = Layer("고른 길", new Color(1f, .70f, .16f, 1), 2.7f, 1);
            _march = Layer("행군", new Color(.45f, .82f, 1f, 1), 2.1f, 2);
            _threat = Layer("다가오는 길", new Color(1f, .36f, .26f, 1), 2.1f, 2);
            _supply = Layer("보급로", new Color(.30f, .88f, .46f, 1), 3.1f, 3);
            _broken = Layer("끊긴 보급로", new Color(1f, .24f, .18f, 1), 3.1f, 3);
            foreach (MeshRenderer line in new[] { _supply, _broken }) line.sharedMaterial.SetFloat("_Own", 1);
            _supply.sharedMaterial.SetFloat("_Flow", .55f);
            _all.GetComponent<MeshFilter>().sharedMesh = Ribbons(ways.Roads.Select(r => r.Route.Line));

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
        public void Choose(IEnumerable<Route> routes) => _choosing = Draw(_chosen, routes.Select(r => r.Line));

        /// <summary>길 위의 내 부대가 앞으로 갈 길과, 내 땅으로 다가오는 남의 부대가 올 길을 보여 준다.</summary>
        public void March(IEnumerable<IReadOnlyList<WorldPoint>> lines, IEnumerable<IReadOnlyList<WorldPoint>> threats)
        {
            _marching = Draw(_march, lines);
            _threatened = Draw(_threat, threats);
            Show(_wide);
        }

        /// <summary>근거지에서 부대까지의 보급로. 막힌 곳부터는 붉게 그린다 (규칙서 RL-461). 둘 다 비었으면 지운다.</summary>
        public void Supply(IReadOnlyList<WorldPoint> linked, IReadOnlyList<WorldPoint> broken)
        {
            _supplied = Draw(_supply, new[] { linked });
            _cut = Draw(_broken, new[] { broken });
            Show(_wide);
        }

        /// <summary>행군하는 길은 전국 지도에서만 보인다. 전장에서는 땅을 가린다.</summary>
        public void Show(bool wide)
        {
            _wide = wide;
            _march.enabled = _marching && wide;
            _threat.enabled = _threatened && wide;
            _supply.enabled = _supplied && wide;
            _broken.enabled = _cut && wide;
        }

        private bool Draw(MeshRenderer layer, IEnumerable<IReadOnlyList<WorldPoint>> lines)
        {
            List<IReadOnlyList<WorldPoint>> drawn = lines.Where(l => l.Count > 1).ToList();
            MeshFilter filter = layer.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = drawn.Count == 0 ? null : Ribbons(drawn);
            return drawn.Count > 0;
        }

        public void Follow(float distance)
        {
            float shown = Mathf.InverseLerp(From, Full, distance);
            _all.enabled = shown > 0;
            _chosen.enabled = _choosing;
            _all.sharedMaterial.SetFloat("_Shown", shown * (_supplied || _cut ? .3f : _choosing ? .55f : 1));
            _chosen.sharedMaterial.SetFloat("_Shown", 1);
            _march.sharedMaterial.SetFloat("_Shown", 1);
            _threat.sharedMaterial.SetFloat("_Shown", 1);
            // 배로 가는 곳은 끊어진 선으로 그린다. 토막의 길이는 멀수록 길다.
            float dash = Mathf.Pow(2, Mathf.Round(Mathf.Log(Mathf.Max(200, distance) * .014f, 2)));
            _all.sharedMaterial.SetFloat("_Dash", dash);
            _chosen.sharedMaterial.SetFloat("_Dash", dash);
            _march.sharedMaterial.SetFloat("_Dash", dash);
            _threat.sharedMaterial.SetFloat("_Dash", dash);
            foreach (MeshRenderer line in new[] { _supply, _broken })
            {
                line.sharedMaterial.SetFloat("_Shown", 1);
                line.sharedMaterial.SetFloat("_Dash", dash);
            }
        }

        private Mesh Ribbons(IEnumerable<IReadOnlyList<WorldPoint>> lines)
        {
            var points = new List<Vector3>();
            var sides = new List<Vector3>();
            var along = new List<Vector3>();
            var corners = new List<int>();
            foreach (IReadOnlyList<WorldPoint> route in lines)
            {
                Vector3[] line = route.Select(p =>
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
                    float water = _ways.ByBoat(route[i]) ? 1 : 0;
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
