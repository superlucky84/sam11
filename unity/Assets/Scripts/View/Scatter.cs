using System;
using System.Collections.Generic;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View
{
    /// <summary>나무, 바위, 풀을 구역으로 묶어 한꺼번에 그린다. 멀수록 간단한 모델을 쓴다.</summary>
    public sealed class Scatter : IDisposable
    {
        private const float Cell = 42f, GrassCell = 15f, GrassRange = 105f;
        private static readonly int ItemsId = Shader.PropertyToID("_Items"), FirstId = Shader.PropertyToID("_First");

        private sealed class Batch
        {
            public Mesh[] Meshes;
            public Material Material;
            public Bounds Bounds;
            public int First, Count;
            public MaterialPropertyBlock Block;
        }

        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<Batch> _grass = new List<Batch>();
        private GraphicsBuffer _items, _grassItems;
        private readonly Plane[] _planes = new Plane[6];

        public int Trees { get; private set; }

        public Scatter(Ground ground, Scenario scenario, Art art)
        {
            Plant(ground, scenario, art);
            Sow(ground, scenario, art);
        }

        private void Plant(Ground ground, Scenario scenario, Art art)
        {
            var random = new Random(11);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var cells = new SortedDictionary<(int Kind, int X, int Z), List<Vector4>>();
            var castle = Field.Center(scenario.Cities[0].Coord);
            Rect area = ground.Area;
            int tries = (int)(area.width * area.height / 5.2f);
            for (int i = 0; i < tries; i++)
            {
                float x = Next(area.xMin + 4, area.xMax - 4), z = Next(area.yMin + 4, area.yMax - 4);
                Color mask = ground.Mask(x, z);
                float y = ground.Height(x, z);
                float clump = Mathf.PerlinNoise(x * .035f + 50, z * .035f + 50);
                float slope = new Vector2(ground.Height(x + 1, z) - y, ground.Height(x, z + 1) - y).magnitude;
                float density = Mathf.Max(mask.a * .40f, mask.b * Mathf.InverseLerp(1.35f, .55f, slope) * .24f);
                density = Mathf.Max(density, .007f + Mathf.InverseLerp(.55f, .8f, clump) * .11f);
                bool blocked = mask.r > .05f || mask.g > .35f || y < Ground.WaterLevel + .6f
                               || Mathf.Max(Mathf.Abs(x - castle.x), Mathf.Abs(z - castle.z)) < 23;
                // 들판 칸의 가운데는 부대가 설 자리라 비워 둔다.
                bool open = mask.a < .3f && mask.b < .2f
                            && (Field.Center(Field.At(x, z)) - new Vector3(x, 0, z)).magnitude < 6.8f;
                bool stone = Next(0, 1) < .035f;
                if (stone) density = blocked && mask.g > .2f && mask.r < .1f ? .25f : .03f + mask.b * .25f;
                else if (blocked || open) continue;
                if (Next(0, 1) > density) continue;

                int kind;
                float size;
                if (stone)
                {
                    kind = 6 + random.Next(3);
                    size = Mathf.Pow(Next(.35f, 1.5f), 1.5f);
                }
                else
                {
                    kind = (Next(0, 1) < .22f + .7f * mask.b ? 0 : 3) + random.Next(3);
                    size = Next(.85f, 1.40f);
                }
                var key = (kind, Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell));
                if (!cells.TryGetValue(key, out List<Vector4> list)) cells[key] = list = new List<Vector4>();
                list.Add(new Vector4(x, y - (stone ? .25f * size : .05f), z, Next(0, 6.283f)));
                list.Add(new Vector4(size, Next(0, 1), stone ? 0 : Next(-.05f, .05f), stone ? 0 : Next(-.05f, .05f)));
                if (!stone) Trees++;
            }

            var all = new List<Vector4>();
            foreach (var pair in cells)
            {
                int kind = pair.Key.Kind;
                string name = kind < 3 ? $"pine{kind}" : kind < 6 ? $"broad{kind - 3}" : $"rock{kind - 6}";
                _batches.Add(new Batch
                {
                    Meshes = kind < 6 ? new[] { art.Mesh(name + "_0"), art.Mesh(name + "_1"), art.Mesh(name + "_2") } : new[] { art.Mesh(name) },
                    Material = kind < 3 ? art.Pine : art.Broad,
                    Bounds = Around(pair.Value, 9),
                    First = all.Count / 2,
                    Count = pair.Value.Count / 2,
                });
                all.AddRange(pair.Value);
            }
            _items = Upload(all, _batches);
        }

        private void Sow(Ground ground, Scenario scenario, Art art)
        {
            var random = new Random(23);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var castle = Field.Center(scenario.Cities[0].Coord);
            var all = new List<Vector4>();
            Rect area = ground.Area;
            for (float cz = area.yMin; cz < area.yMax - GrassCell; cz += GrassCell)
            for (float cx = area.xMin; cx < area.xMax - GrassCell; cx += GrassCell)
            {
                var list = new List<Vector4>();
                for (int i = 0; i < 760; i++)
                {
                    float x = Next(cx, cx + GrassCell), z = Next(cz, cz + GrassCell);
                    Color mask = ground.Mask(x, z);
                    if (mask.r > .22f || mask.g > .45f || mask.b > .6f) continue;
                    if (Mathf.Max(Mathf.Abs(x - castle.x), Mathf.Abs(z - castle.z)) < 20.5f) continue;
                    float patch = Mathf.PerlinNoise(x * .11f + 9, z * .11f + 9);
                    if (Next(0, 1) > .30f + patch * .9f) continue;
                    list.Add(new Vector4(x, ground.Height(x, z), z, Next(0, 6.283f)));
                    list.Add(new Vector4(Next(.65f, 1.25f) * (.6f + patch * .6f), Next(0, 1),
                        Mathf.Clamp01(Mathf.PerlinNoise(x * .021f, z * .021f) * 1.3f - .15f), 0));
                }
                if (list.Count == 0) continue;
                _grass.Add(new Batch
                {
                    Meshes = new[] { art.Mesh($"grass{_grass.Count % 3}") },
                    Material = art.Grass,
                    Bounds = Around(list, 1),
                    First = all.Count / 2,
                    Count = list.Count / 2,
                });
                all.AddRange(list);
            }
            art.Grass.SetFloat("_GrassRange", GrassRange);
            _grassItems = Upload(all, _grass);
        }

        private static Bounds Around(List<Vector4> items, float height)
        {
            var bounds = new Bounds(items[0], Vector3.zero);
            for (int i = 0; i < items.Count; i += 2) bounds.Encapsulate((Vector3)items[i] + Vector3.up * height);
            for (int i = 0; i < items.Count; i += 2) bounds.Encapsulate(items[i]);
            bounds.Expand(new Vector3(6, 1, 6));
            return bounds;
        }

        private static GraphicsBuffer Upload(List<Vector4> items, List<Batch> batches)
        {
            var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, items.Count), 16);
            buffer.SetData(items);
            foreach (Batch batch in batches)
            {
                batch.Block = new MaterialPropertyBlock();
                batch.Block.SetBuffer(ItemsId, buffer);
                batch.Block.SetInteger(FirstId, batch.First);
            }
            return buffer;
        }

        public void Draw(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            foreach (Batch batch in _batches)
            {
                float distance = Mathf.Sqrt(batch.Bounds.SqrDistance(eye));
                int lod = Mathf.Min(batch.Meshes.Length - 1, distance < 45 ? 0 : distance < 150 ? 1 : 2);
                Render(batch, batch.Meshes[lod], batch.Count, distance < 260);
            }
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            foreach (Batch batch in _grass)
            {
                float distance = Mathf.Sqrt(batch.Bounds.SqrDistance(eye));
                if (distance > GrassRange || !GeometryUtility.TestPlanesAABB(_planes, batch.Bounds)) continue;
                // 자리는 섞여 있으므로 앞에서부터 덜 그리면 고르게 성겨진다.
                float keep = Mathf.Lerp(1, .35f, Mathf.InverseLerp(25, GrassRange, distance));
                Render(batch, batch.Meshes[0], Mathf.CeilToInt(batch.Count * keep), false);
            }
        }

        private static void Render(Batch batch, Mesh mesh, int count, bool shadows)
        {
            var parameters = new RenderParams(batch.Material)
            {
                worldBounds = batch.Bounds,
                matProps = batch.Block,
                shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
            };
            Graphics.RenderMeshPrimitives(parameters, mesh, 0, count);
        }

        public void Dispose()
        {
            _items?.Dispose();
            _grassItems?.Dispose();
        }
    }
}
