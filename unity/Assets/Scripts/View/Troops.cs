using System;
using System.Collections.Generic;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Sam11.View
{
    /// <summary>
    /// 부대 하나를 이루는 병사들. 대열을 옮기면 병사마다 제 자리를 찾아 걷고, 병력이 줄면 쓰러지고 남은 병사가 빈자리를 메운다.
    /// </summary>
    public sealed class Squad : IDisposable
    {
        private const float Scale = .92f, BodyTime = 12;
        private static readonly int ItemsId = Shader.PropertyToID("_Items"), FirstId = Shader.PropertyToID("_First"),
            TeamId = Shader.PropertyToID("_Team"), DarkId = Shader.PropertyToID("_TeamDark"), GlyphId = Shader.PropertyToID("_Glyph");

        private struct Man
        {
            public Vector2 Slot, Jitter;    // 대열 안의 자리 (x는 오른쪽, y는 앞)
            public Vector2 At;              // 지금 서 있는 곳 (x, z)
            public int Rank;
            public float Yaw, Random, Turn, Start, Size;
            public bool Walking;
        }

        private struct Fallen
        {
            public Vector4 Place, Kind, Motion;
            public float Until;
        }

        private readonly Ground _ground;
        private readonly SoldierMotion _motion;
        private readonly Texture2D _glyph;
        private readonly Mesh[] _meshes;
        private readonly Mesh _banner;
        private readonly Material _soldier, _cloth;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock(), _flagBlock = new MaterialPropertyBlock();
        private readonly GraphicsBuffer _buffer, _flagBuffer;
        private readonly Vector4[] _data, _flagData;
        private readonly Vector2[] _flags;
        private readonly List<Man> _men = new List<Man>();
        private readonly List<Fallen> _fallen = new List<Fallen>();
        private readonly Random _random;
        private readonly Branch _branch;
        private readonly float _density;
        private Bounds _bounds;
        private Act _act = Act.Idle, _front = Act.Idle;
        private int _frontRanks;
        private float _push, _yaw;
        private bool _settled, _dazed;

        public Vector3 Centre { get; private set; }
        public int Count => _men.Count;
        /// <summary>쓰러진 병사까지 모두 사라졌는지</summary>
        public bool Gone => _men.Count == 0 && _fallen.Count == 0;
        public bool Horse => _branch == Branch.Cavalry;
        /// <summary>혼란에 빠져 병사들이 제각기 두리번거리는지</summary>
        public bool Dazed
        {
            get => _dazed;
            set
            {
                if (_dazed != value) _settled = false;
                _dazed = value;
            }
        }

        /// <summary>대열의 너비 (1이 보통). 관문을 지날 때 좁아지고 그만큼 길어진다.</summary>
        public float Width { get; set; } = 1;

        /// <summary>초당 미터. 기다리지 않도록 실제 걸음보다 빠르다.</summary>
        public float Speed => Horse ? 36 : 24;

        /// <param name="density">병사 수의 배율. 성능을 잴 때 올린다.</param>
        public Squad(UnitSetup unit, Faction faction, Ground ground, SoldierMotion motion, Art art, Material soldier, Material cloth, float density)
        {
            _ground = ground;
            _motion = motion;
            _soldier = soldier;
            _cloth = cloth;
            _branch = unit.Branch;
            _density = density;
            _random = new Random(StableHash(unit.Id));
            string model = unit.Branch.ToString().ToLowerInvariant();
            _meshes = new[] { art.Mesh(model + "_0"), art.Mesh(model + "_1"), art.Mesh(model + "_2") };
            _banner = art.Mesh("banner");
            float jitter = Horse ? .26f : .11f;
            for (int i = CountFor(unit.Troops); i > 0; i--)
                _men.Add(new Man
                {
                    Jitter = new Vector2(Next(-jitter, jitter), Next(-jitter, jitter)),
                    Random = Next(0, 1), Turn = Next(-.09f, .09f), Start = Next(0, 1), Size = Scale * Next(.95f, 1.05f),
                });
            Form();
            _data = new Vector4[_men.Count * 3];
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _data.Length, 16);
            _flags = new Vector2[Horse ? 2 : 3];
            _flagData = new Vector4[_flags.Length * 2];
            _flagBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _flagData.Length, 16);

            Color team = Field.Parse(faction.Color).linear;
            _block.SetBuffer(ItemsId, _buffer);
            _block.SetInteger(FirstId, 0);
            _block.SetVector(TeamId, team * .82f);
            _block.SetVector(DarkId, team * .35f);
            _flagBlock.SetBuffer(ItemsId, _flagBuffer);
            _flagBlock.SetInteger(FirstId, 0);
            _flagBlock.SetVector(TeamId, team);
            _glyph = Art.Glyph(faction.Id);
            _flagBlock.SetTexture(GlyphId, _glyph);
        }

        private float Next(float a, float b) => a + (b - a) * (float)_random.NextDouble();

        private int CountFor(int troops) =>
            troops <= 0 ? 0 : Mathf.Max(3, Mathf.RoundToInt(troops / (Horse ? 200f : 62f) * _density));

        private static int StableHash(string text)
        {
            int h = 17;
            foreach (char c in text) h = unchecked(h * 31 + c);
            return h;
        }

        /// <summary>남은 병사 수에 맞춰 대열의 자리를 다시 나눈다. 앞줄부터 채운다.</summary>
        private void Form()
        {
            int columns = Horse ? 7 : 12;
            float dx = Horse ? 1.72f : 1.02f, dz = Horse ? 2.75f : _branch == Branch.Bow ? 1.35f : 1.12f;
            if (_density > 1)
            {
                float squeeze = 1 / Mathf.Sqrt(_density);
                columns = Mathf.RoundToInt(columns / squeeze);
                dx *= squeeze;
                dz *= squeeze;
            }
            int rows = Mathf.CeilToInt((float)_men.Count / columns);
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                int row = i / columns, inRow = Mathf.Min(columns, _men.Count - row * columns);
                float x = (i % columns - (inRow - 1) / 2f) * dx;
                man.Rank = row;
                man.Slot = new Vector2(x, ((rows - 1) / 2f - row) * dz - (Horse ? Mathf.Abs(x) * .12f : 0)) + man.Jitter;
                _men[i] = man;
            }
            _settled = false;
        }

        /// <summary>대열을 옮긴다. 병사들은 걸어서 따라간다. now면 바로 그 자리에 선다.</summary>
        public void Move(Vector3 centre, float yaw, bool now = false)
        {
            Centre = centre;
            _yaw = yaw;
            _settled = false;
            if (!now) return;
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                man.At = World(man.Slot);
                man.Yaw = yaw;
                _men[i] = man;
            }
            for (int i = 0; i < _flags.Length; i++) _flags[i] = World(FlagSlot(i));
        }

        /// <param name="front">앞줄 frontRanks줄이 할 동작</param>
        /// <param name="push">제자리에서 앞으로 나선 거리</param>
        public void Pose(Act act, Act front, int frontRanks, float push)
        {
            _act = act;
            _front = front;
            _frontRanks = frontRanks;
            _push = push;
            _settled = false;
        }

        /// <summary>남은 병력에 맞춰 병사를 쓰러뜨린다. 앞줄이 많이 다친다.</summary>
        public void Shrink(int troops)
        {
            int left = CountFor(troops);
            Clip clip = _motion[_branch, Act.Fall];
            while (_men.Count > left)
            {
                int i = _random.Next(Mathf.Max(1, Mathf.Min(_men.Count, Mathf.CeilToInt(_men.Count * .45f))));
                Man man = _men[i];
                _men.RemoveAt(i);
                Vector3 p = _ground.On(man.At.x, man.At.y);
                float when = Time.timeSinceLevelLoad + Next(0, .45f);
                _fallen.Add(new Fallen
                {
                    Place = new Vector4(p.x, p.y, p.z, man.Yaw + Next(-.9f, .9f)),
                    Kind = new Vector4(man.Size, man.Random, clip.Start, clip.Frames),
                    Motion = new Vector4(when, -clip.Rate * Next(.85f, 1.15f), .88f + .24f * (man.Random * 7 % 1), man.Random * 13 % 1),
                    Until = when + BodyTime,
                });
            }
            Form();
        }

        /// <summary>병사들이 서 있는 곳. 화살을 쏘고 맞히는 데 쓴다.</summary>
        public List<Vector3> Places()
        {
            var places = new List<Vector3>();
            foreach (Man man in _men) places.Add(_ground.On(man.At.x, man.At.y));
            return places;
        }

        private Vector2 World(Vector2 slot)
        {
            float sin = Mathf.Sin(_yaw), cos = Mathf.Cos(_yaw), ahead = slot.y * (1.7f - .7f * Width) + _push, side = slot.x * Width;
            return new Vector2(Centre.x + cos * side + sin * ahead, Centre.z - sin * side + cos * ahead);
        }

        private Vector2 FlagSlot(int i) =>
            new Vector2((i - (_flags.Length - 1) / 2f) * 4.6f, -(Horse ? 5.2f : 4.2f) - .9f * (i % 2));

        public void Update(float dt)
        {
            float now = Time.timeSinceLevelLoad;
            if (_fallen.RemoveAll(f => f.Until < now) > 0) _settled = false;
            if (_settled && !_dazed) return;
            _settled = true;

            _bounds = new Bounds(_ground.On(Centre.x, Centre.z), Vector3.zero);
            int k = 0;
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                Step(ref man, dt);
                _men[i] = man;
                Act act = man.Walking ? Act.March : man.Rank < _frontRanks ? _front : _act;
                Clip clip = _motion[_branch, act];
                float beat = act == Act.March ? .25f * man.Start : man.Start;
                float rate = clip.Rate * (act == Act.March ? Horse ? 1.5f : 2.1f : .88f + .24f * man.Random);
                Vector3 p = _ground.On(man.At.x, man.At.y);
                _data[k++] = new Vector4(p.x, p.y, p.z, man.Yaw + man.Turn * (act == Act.Attack ? 1.6f : 1)
                    + (_dazed ? Mathf.Sin(now * (1.1f + man.Random) + man.Random * 40) * 1.5f : 0));
                _data[k++] = new Vector4(man.Size, man.Random, clip.Start, clip.Frames);
                _data[k++] = new Vector4(beat, rate, .88f + .24f * (man.Random * 7 % 1), man.Random * 13 % 1);
                _bounds.Encapsulate(p);
            }
            foreach (Fallen body in _fallen)
            {
                _data[k++] = body.Place;
                _data[k++] = body.Kind;
                _data[k++] = body.Motion;
                _bounds.Encapsulate(body.Place);
            }
            if (k > 0) _buffer.SetData(_data, 0, 0, k);

            for (int i = 0; i < _flags.Length; i++)
            {
                Vector2 to = World(FlagSlot(i));
                _flags[i] = Vector2.MoveTowards(_flags[i], to, Speed * 1.5f * dt);
                if (_flags[i] != to) _settled = false;
                Vector3 p = _ground.On(_flags[i].x, _flags[i].y);
                // 깃발은 부대 방향이 아니라 바람을 따라 날린다.
                _flagData[i * 2] = new Vector4(p.x, p.y, p.z, .55f);
                _flagData[i * 2 + 1] = new Vector4(i % 2 == 0 ? 1 : .88f, i * .37f, 0, 0);
                _bounds.Encapsulate(p + Vector3.up * 5.5f);
            }
            _flagBuffer.SetData(_flagData);
            _bounds.Expand(new Vector3(5, 4, 5));
        }

        private void Step(ref Man man, float dt)
        {
            Vector2 way = World(man.Slot) - man.At;
            float gap = way.magnitude;
            man.Walking = gap > (man.Walking ? .06f : .30f);
            float yaw = _yaw;
            if (gap > 0)
            {
                // 뒤처질수록 빨리 걸어 대열이 흩어지지 않게 한다.
                float speed = (gap > 3 ? Speed * (1 + Mathf.Min(1, gap / 12)) : Speed * .35f) * (.9f + .2f * man.Random);
                man.At += way * Mathf.Min(1, speed * dt / gap);
                if (gap > 3) yaw = Mathf.Atan2(way.x, way.y);
            }
            float turn = Mathf.DeltaAngle(man.Yaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            man.Yaw += Mathf.Clamp(turn, -9 * dt, 9 * dt);
            if (gap > .001f || Mathf.Abs(turn) > .01f) _settled = false;
        }

        public void Draw(Vector3 eye)
        {
            float distance = Mathf.Sqrt(_bounds.SqrDistance(eye));
            int lod = distance < 26 ? 0 : distance < 85 ? 1 : 2, count = _men.Count + _fallen.Count;
            if (count > 0) Graphics.RenderMeshPrimitives(Parameters(_soldier, _block), _meshes[lod], 0, count);
            if (_men.Count > 0) Graphics.RenderMeshPrimitives(Parameters(_cloth, _flagBlock), _banner, 0, _flags.Length);
        }

        private RenderParams Parameters(Material material, MaterialPropertyBlock block) => new RenderParams(material)
        {
            worldBounds = _bounds, matProps = block, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true,
        };

        public void Dispose()
        {
            _buffer.Dispose();
            _flagBuffer.Dispose();
        }
    }
}
