using System;
using System.Collections.Generic;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Sam11.View
{
    /// <summary>부대 하나를 이루는 병사들. 병력이 줄면 대열도 줄어든다.</summary>
    public sealed class Squad : IDisposable
    {
        private const float Scale = .92f;
        private static readonly int ItemsId = Shader.PropertyToID("_Items"), FirstId = Shader.PropertyToID("_First"),
            TeamId = Shader.PropertyToID("_Team"), DarkId = Shader.PropertyToID("_TeamDark"), GlyphId = Shader.PropertyToID("_Glyph");

        private struct Man
        {
            public Vector2 Place;       // 대열 안의 자리 (x는 오른쪽, y는 앞)
            public int Rank;
            public float Random, Turn, Start, Size;
        }

        private readonly Ground _ground;
        private readonly SoldierMotion _motion;
        private readonly Mesh[] _meshes;
        private readonly Mesh _banner;
        private readonly Material _soldier, _cloth;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock(), _flagBlock = new MaterialPropertyBlock();
        private readonly GraphicsBuffer _buffer, _flags;
        private readonly Vector4[] _data, _flagData;
        private readonly Man[] _men;
        private Bounds _bounds;

        public UnitSetup Unit { get; }
        public Vector3 Centre { get; private set; }
        public int Count => _men.Length;

        /// <param name="density">병사 수의 배율. 성능을 잴 때 올린다.</param>
        public Squad(UnitSetup unit, Faction faction, Ground ground, SoldierMotion motion, Art art, Material soldier, Material cloth, float density)
        {
            Unit = unit;
            _ground = ground;
            _motion = motion;
            _soldier = soldier;
            _cloth = cloth;
            string model = unit.Branch.ToString().ToLowerInvariant();
            _meshes = new[] { art.Mesh(model + "_0"), art.Mesh(model + "_1"), art.Mesh(model + "_2") };
            _banner = art.Mesh("banner");
            _men = Muster(unit, density);
            _data = new Vector4[_men.Length * 3];
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _data.Length, 16);
            _flagData = new Vector4[(unit.Branch == Branch.Cavalry ? 2 : 3) * 2];
            _flags = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _flagData.Length, 16);

            Color team = Field.Parse(faction.Color).linear;
            _block.SetBuffer(ItemsId, _buffer);
            _block.SetInteger(FirstId, 0);
            _block.SetVector(TeamId, team * .82f);
            _block.SetVector(DarkId, team * .35f);
            _flagBlock.SetBuffer(ItemsId, _flags);
            _flagBlock.SetInteger(FirstId, 0);
            _flagBlock.SetVector(TeamId, team);
            _flagBlock.SetTexture(GlyphId, Art.Glyph(faction.Id));
        }

        private static Man[] Muster(UnitSetup unit, float density)
        {
            var random = new Random(StableHash(unit.Id));
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            bool horse = unit.Branch == Branch.Cavalry;
            int columns = horse ? 7 : 12;
            float dx = horse ? 1.72f : 1.02f, dz = horse ? 2.75f : unit.Branch == Branch.Bow ? 1.35f : 1.12f;
            int count = Mathf.Max(columns, Mathf.RoundToInt(unit.Troops / (horse ? 200f : 62f) * density));
            if (density > 1)
            {
                float squeeze = 1 / Mathf.Sqrt(density);
                columns = Mathf.RoundToInt(columns / squeeze);
                dx *= squeeze;
                dz *= squeeze;
            }
            int rows = Mathf.CeilToInt((float)count / columns);
            var men = new Man[count];
            for (int i = 0; i < count; i++)
            {
                int row = i / columns, inRow = Mathf.Min(columns, count - row * columns);
                float x = (i % columns - (inRow - 1) / 2f) * dx;
                float jitter = horse ? .26f : .11f;
                men[i] = new Man
                {
                    Place = new Vector2(x + Next(-jitter, jitter), ((rows - 1) / 2f - row) * dz + Next(-jitter, jitter) + (horse ? -Mathf.Abs(x) * .12f : 0)),
                    Rank = row, Random = Next(0, 1), Turn = Next(-.09f, .09f), Start = Next(0, 1), Size = Scale * Next(.95f, 1.05f),
                };
            }
            return men;
        }

        private static int StableHash(string text)
        {
            int h = 17;
            foreach (char c in text) h = unchecked(h * 31 + c);
            return h;
        }

        /// <summary>대열을 놓는다. push는 앞으로 나간 거리, front는 그 동작을 할 앞줄 수다.</summary>
        public void Stand(Vector3 centre, float yaw, Act act, Act front, int frontRanks, float push)
        {
            Centre = centre;
            var forward = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var right = new Vector3(forward.z, 0, -forward.x);
            _bounds = new Bounds(_ground.On(centre.x, centre.z), Vector3.zero);
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                Vector3 p = centre + right * man.Place.x + forward * (man.Place.y + push);
                p = _ground.On(p.x, p.z);
                Act now = man.Rank < frontRanks ? front : act;
                Clip clip = _motion[Unit.Branch, now];
                float beat = now == Act.March ? .06f * man.Start : man.Start;
                _data[i * 3] = new Vector4(p.x, p.y, p.z, yaw + man.Turn * (now == Act.Attack ? 1.6f : 1));
                _data[i * 3 + 1] = new Vector4(man.Size, man.Random, clip.Start, clip.Frames);
                _data[i * 3 + 2] = new Vector4(beat, clip.Rate * (now == Act.March ? 1 : .88f + .24f * man.Random), .88f + .24f * (man.Random * 7 % 1), man.Random * 13 % 1);
                _bounds.Encapsulate(p);
            }
            _buffer.SetData(_data);

            for (int i = 0; i < _flagData.Length / 2; i++)
            {
                float side = (i - (_flagData.Length / 2 - 1) / 2f) * 4.6f;
                Vector3 p = centre + right * side + forward * (push - (Unit.Branch == Branch.Cavalry ? 5.2f : 4.2f) - .9f * (i % 2));
                p = _ground.On(p.x, p.z);
                // 깃발은 부대 방향이 아니라 바람을 따라 날린다.
                _flagData[i * 2] = new Vector4(p.x, p.y, p.z, .55f);
                _flagData[i * 2 + 1] = new Vector4(i % 2 == 0 ? 1 : .88f, _men[i].Random, 0, 0);
                _bounds.Encapsulate(p + Vector3.up * 5.5f);
            }
            _flags.SetData(_flagData);
            _bounds.Expand(new Vector3(5, 4, 5));
        }

        public void Draw(Vector3 eye)
        {
            float distance = Mathf.Sqrt(_bounds.SqrDistance(eye));
            int lod = distance < 26 ? 0 : distance < 85 ? 1 : 2;
            Graphics.RenderMeshPrimitives(Parameters(_soldier, _block), _meshes[lod], 0, _men.Length);
            Graphics.RenderMeshPrimitives(Parameters(_cloth, _flagBlock), _banner, 0, _flagData.Length / 2);
        }

        private RenderParams Parameters(Material material, MaterialPropertyBlock block) => new RenderParams(material)
        {
            worldBounds = _bounds, matProps = block, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true,
        };

        public void Dispose()
        {
            _buffer.Dispose();
            _flags.Dispose();
        }
    }
}
