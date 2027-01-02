using System.Collections.Generic;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>땅 하나를 어떻게 돋보이게 할지</summary>
    public enum Glow { None, Hover, Linked, Chosen }

    /// <summary>
    /// 내 도시 하나의 성 밖 땅과 시설 (RQ-36, DC-44). 시설의 모델은 art/facility.py로 만들고, 땅의 높낮이에 맞춰 놓는다.
    /// </summary>
    public sealed class Estate
    {
        /// <summary>시설을 그리는 가장 먼 거리와, 땅의 테두리가 보이는 거리</summary>
        private const float Until = 2600, RingUntil = 1500;
        private static readonly int Tint = Shader.PropertyToID("_Tint"), Fill = Shader.PropertyToID("_Fill");

        private sealed class Lot
        {
            public Site Site;
            public Vector3 At;
            public MeshRenderer Ring;
            public GameObject Model;
            /// <summary>지금 놓인 모델의 이름</summary>
            public string Shown;
            public Glow Glow;
        }

        private readonly NationCity _city;
        private readonly Continent _land;
        private readonly Art _art;
        private readonly Transform _root;
        private readonly Material _plot;
        private readonly List<Lot> _lots = new List<Lot>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _distance;
        /// <summary>싸우는 거점의 전장 안에 있으면 참. 싸움을 보는 동안에는 감춘다.</summary>
        private readonly bool _inField;

        public Estate(NationCity city, Continent land, Art art, Transform parent)
        {
            _city = city;
            _land = land;
            _inField = land.InField(city.Place.At);
            _art = art;
            _plot = Art.Load("Plot");
            _root = new GameObject(city.Name + "의 땅").transform;
            _root.SetParent(parent, false);
            foreach (Site site in city.Sites)
            {
                var ring = new GameObject("땅 " + site.Plot.Index);
                ring.transform.SetParent(_root, false);
                ring.AddComponent<MeshFilter>().sharedMesh = Ring(land.Place(site.Plot.At), (float)city.Land.Turn);
                var renderer = ring.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _plot;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                _lots.Add(new Lot { Site = site, At = land.Place(site.Plot.At), Ring = renderer });
            }
            Refresh();
        }

        public Vector3 At(int plot) => _lots[plot].At;

        /// <summary>시설이 바뀐 땅의 모델을 바꾼다.</summary>
        public void Refresh()
        {
            foreach (Lot lot in _lots)
            {
                string wanted = ModelOf(lot.Site);
                if (wanted != lot.Shown)
                {
                    if (lot.Model != null)
                    {
                        // 땅에 맞춰 이 자리만을 위해 만든 모양도 함께 지운다.
                        Object.Destroy(lot.Model.GetComponent<MeshFilter>().sharedMesh);
                        Object.Destroy(lot.Model);
                    }
                    lot.Model = wanted == null ? null : Raise(lot, wanted);
                    lot.Shown = wanted;
                }
                Paint(lot);
            }
            Follow(_distance);
        }

        /// <summary>그 땅에 보일 모델의 이름. 빈 땅이면 null</summary>
        public static string ModelOf(Site site) => site.Facility == null ? null : !site.Built ? "work"
            : site.Plot.Land == LandKind.Waterside && site.Facility.Kind.Id == "farm" ? site.Facility.Base == null ? "paddy" : "great_paddy" : site.Facility.Id;

        public void Light(int plot, Glow glow)
        {
            if (_lots[plot].Glow == glow) return;
            _lots[plot].Glow = glow;
            Paint(_lots[plot]);
        }

        public void Follow(float distance)
        {
            _distance = distance;
            bool shown = distance < Until && (!_inField || distance > Castle.FieldUntil);
            if (_root.gameObject.activeSelf != shown) _root.gameObject.SetActive(shown);
            foreach (Lot lot in _lots) lot.Ring.enabled = distance < RingUntil && (lot.Glow != Glow.None || lot.Site.Facility == null);
        }

        private void Paint(Lot lot)
        {
            (Color color, float fill) = lot.Glow == Glow.Chosen ? (new Color(1, .74f, .20f, 1), .50f) : lot.Glow == Glow.Linked ? (new Color(.30f, 1, .52f, .95f), .40f)
                : lot.Glow == Glow.Hover ? (new Color(1, .95f, .78f, .9f), .24f)
                : lot.Site.Plot.Land == LandKind.Waterside ? (new Color(.45f, .78f, 1, .62f), .10f)
                : lot.Site.Plot.Land == LandKind.Foothill ? (new Color(.95f, .66f, .42f, .62f), .10f) : (new Color(.86f, .92f, .55f, .55f), .08f);
            _block.SetVector(Tint, color.linear);
            _block.SetFloat(Fill, fill);
            lot.Ring.SetPropertyBlock(_block);
        }

        // ── 모델 ─────────────────────────────

        private GameObject Raise(Lot lot, string name)
        {
            // 육각은 60도마다 같으므로, 성의 방향에 맞추되 앞이 되도록 남쪽을 보게 돌린다.
            float turn = Mathf.Repeat((float)_city.Land.Turn + 30, 60) - 30;
            GameObject model = Put(name, lot.At, Quaternion.Euler(0, 90 + turn, 0), true);
            if (name == "dock" && Shore(lot, out Vector3 bank, out Vector3 toWater))
                Put("quay", bank, Quaternion.Euler(0, Mathf.Atan2(toWater.x, toWater.z) * Mathf.Rad2Deg - 90, 0), false).transform.SetParent(model.transform, true);
            return model;
        }

        /// <param name="drape">땅의 높낮이를 따라 모델을 구부릴지. 물가의 부두는 물 높이에 그대로 놓는다.</param>
        private GameObject Put(string name, Vector3 at, Quaternion turn, bool drape)
        {
            var model = new GameObject(name);
            model.transform.SetParent(_root, false);
            model.transform.SetPositionAndRotation(at, turn);
            model.transform.localScale = Vector3.one * Castle.Grown;
            Mesh mesh = _art.Mesh("site_" + name);
            if (drape)
            {
                Vector3[] points = mesh.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 p = model.transform.TransformPoint(points[i]);
                    points[i].y += (_land.Height(p.x, p.z) - at.y) / Castle.Grown;
                }
                mesh = Object.Instantiate(mesh);
                mesh.vertices = points;
                mesh.RecalculateBounds();
            }
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = _art.Building;
            return model;
        }

        /// <summary>그 땅에서 가장 가까운 물의 가장자리와 물 쪽 방향</summary>
        private bool Shore(Lot lot, out Vector3 bank, out Vector3 toWater)
        {
            bank = toWater = default;
            if (!lot.Site.Plot.Bank.HasValue) return false;
            toWater = _land.Place(lot.Site.Plot.Bank.Value) - lot.At;
            toWater.y = 0;
            toWater.Normalize();
            for (float far = 8; far < 110; far += 1)
            {
                Vector3 p = lot.At + toWater * far;
                if (_land.Height(p.x, p.z) > Ground.WaterLevel) continue;
                bank = new Vector3(p.x, Ground.WaterLevel, p.z);
                return true;
            }
            return false;
        }

        /// <summary>땅을 따라 놓인 육각 판. uv.x에 가장자리까지의 길이를 적는다.</summary>
        private Mesh Ring(Vector3 at, float turn)
        {
            const int steps = 5;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            Vector3 Corner(int i) => Quaternion.Euler(0, turn + i * 60, 0) * Vector3.forward * (float)(CityLand.Size * .965);
            for (int side = 0; side < 6; side++)
            {
                Vector3 a = Corner(side), b = Corner(side + 1);
                for (int j = 0; j <= steps; j++)
                for (int i = 0; i <= steps; i++)
                {
                    float k = (float)j / steps;
                    Vector3 p = at + Vector3.Lerp(a * k, b * k, (float)i / steps);
                    vertices.Add(new Vector3(p.x, Mathf.Max(_land.Height(p.x, p.z), Ground.WaterLevel) + .8f, p.z));
                    uv.Add(new Vector2((1 - k) * (float)CityLand.Inner, 0));
                    if (i == steps || j == steps) continue;
                    int n = vertices.Count - 1;
                    triangles.AddRange(new[] { n, n + steps + 1, n + steps + 2, n, n + steps + 2, n + 1 });
                }
            }
            var mesh = new Mesh { name = "땅" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
