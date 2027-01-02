using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Sam11.View
{
    /// <summary>
    /// 부대 하나를 이루는 병사들. 대열을 옮기면 병사마다 제 자리를 찾아 걷고, 병력이 줄면 쓰러지고 남은 병사가 빈자리를 메운다.
    /// 깊은 물에 들어서면 배 세 척에 나눠 탄다. 배를 탔는지는 서 있는 땅의 높이만 보고 정한다 (DC-50).
    /// 충차와 정란 부대는 병기 두 대를 에워싸고 밀며, 병력이 반으로 줄면 한 대가 부서진다 (DC-52).
    /// </summary>
    public sealed class Squad : IDisposable
    {
        private const float Scale = .92f, BodyTime = 12;
        /// <summary>배의 수, 배 사이의 거리, 물에서 갑판까지(art/ship.py의 DECK), 병사가 설 갑판의 길이</summary>
        private const int Ships = 3;
        private const float Berth = 5.7f, Deck = 1.0f, DeckRoom = 8.8f;
        private static readonly int ItemsId = Shader.PropertyToID("_Items"), FirstId = Shader.PropertyToID("_First"),
            TeamId = Shader.PropertyToID("_Team"), DarkId = Shader.PropertyToID("_TeamDark"), GlyphId = Shader.PropertyToID("_Glyph");

        private struct Man
        {
            public Vector2 Slot, Jitter;    // 대열 안의 자리 (x는 오른쪽, y는 앞)
            public Vector2 At;              // 지금 서 있는 곳 (x, z)
            public int Rank, Ship;
            /// <summary>딸린 병기. 그냥 걷는 병사는 null이다. Perch는 병기에서 본 자리</summary>
            public SiegeEngine Engine;
            public Vector3 Perch;
            public float Yaw, Random, Turn, Start, Size;
            public bool Walking;
        }

        private struct Fallen
        {
            public Vector4 Place, Kind, Motion;
            public float Until;
            /// <summary>갑판에서 쓰러져 물에 빠지는 높이. 뭍이면 0</summary>
            public float Drop;
        }

        private readonly Ground _ground;
        private readonly SoldierMotion _motion;
        private readonly Texture2D _glyph;
        private readonly Mesh[] _meshes;
        private readonly Mesh _banner;
        private readonly Mesh _ship, _shipFar;
        private readonly Material _soldier, _cloth, _hull;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock(), _flagBlock = new MaterialPropertyBlock(), _shipBlock = new MaterialPropertyBlock();
        private readonly Matrix4x4[] _places = new Matrix4x4[Ships];
        private readonly Vector2[] _berths = new Vector2[Ships];
        private readonly float[] _bob = new float[Ships];
        private readonly GraphicsBuffer _buffer, _flagBuffer;
        private readonly Vector4[] _data, _flagData;
        private readonly Vector2[] _flags;
        private readonly List<Man> _men = new List<Man>();
        private readonly List<Fallen> _fallen = new List<Fallen>();
        private readonly List<SiegeEngine> _engines = new List<SiegeEngine>();
        private readonly Random _random;
        private readonly Branch _branch, _dress;     // 병과와, 병사의 차림과 동작을 빌려 올 병과
        private readonly int _troops;
        private readonly float _density;
        private Bounds _bounds;
        private Act _act = Act.Idle, _front = Act.Idle;
        /// <summary>한 번만 하는 동작을 시작한 때. 되풀이하는 동작이면 null</summary>
        private float? _once;
        private int _frontRanks;
        private float _push, _yaw, _heading, _afloat;
        private bool _settled, _dazed, _aboard;

        public Vector3 Centre { get; private set; }
        public int Count => _men.Count;
        /// <summary>부대의 가운데가 딛고 선 땅이나 갑판</summary>
        public Vector3 Foot => Stand(new Vector2(Centre.x, Centre.z), 0);
        /// <summary>쓰러진 병사까지 모두 사라졌는지</summary>
        public bool Gone => _men.Count == 0 && _fallen.Count == 0 && _engines.Count == 0;
        public bool Horse => _branch == Branch.Cavalry;
        private bool Towers => _branch == Branch.Belfry;
        /// <summary>부대의 가운데에서 맨 앞의 병사나, 충차가 내지른 통나무의 끝까지</summary>
        public float Reach => _branch == Branch.Ram && _engines.Count > 0 ? _engines[0].Slot.y + SiegeEngine.RamReach
            : _men.Count == 0 ? 0 : _men.Max(m => m.Slot.y) + 1.2f;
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

        /// <summary>걸어가는 동안의 동작. 달려들 때는 무기를 겨눈다.</summary>
        public Act Gait { get; set; } = Act.March;
        /// <summary>밀려나거나 물러서느라, 가는 쪽이 아니라 보던 쪽을 보고 걷는지</summary>
        public bool Backing { get; set; }

        /// <summary>대열의 너비 (1이 보통). 관문을 지날 때 좁아지고 그만큼 길어진다.</summary>
        public float Width { get; set; } = 1;

        /// <summary>초당 미터. 기다리지 않도록 실제 걸음보다 빠르다.</summary>
        public float Speed => Horse ? 36 : _branch.IsEngine() ? 15 : 24;

        /// <param name="density">병사 수의 배율. 성능을 잴 때 올린다.</param>
        public Squad(string id, Branch branch, int troops, Faction faction, Ground ground, SoldierMotion motion, Art art, Material soldier, Material cloth, float density)
        {
            _ground = ground;
            _motion = motion;
            _soldier = soldier;
            _cloth = cloth;
            _branch = branch;
            _dress = branch == Branch.Ram ? Branch.Sword : branch == Branch.Belfry ? Branch.Bow : branch;
            _troops = troops;
            _density = density;
            _random = new Random(StableHash(id));
            string model = _dress.ToString().ToLowerInvariant();
            _meshes = new[] { art.Mesh(model + "_0"), art.Mesh(model + "_1"), art.Mesh(model + "_2") };
            _banner = art.Mesh("banner");
            _ship = art.Mesh("ship");
            _shipFar = art.Mesh("ship_far");
            _hull = art.Building;
            if (_branch.IsEngine()) for (int i = 0; i < 2; i++) _engines.Add(new SiegeEngine(!Towers, ground, art));
            float jitter = Horse ? .26f : .11f;
            for (int i = CountFor(troops); i > 0; i--)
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
            _shipBlock.SetVector(TeamId, team * (_engines.Count > 0 ? 1.3f : .7f));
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
            if (_branch.IsEngine())
            {
                Surround();
                return;
            }
            // 배에는 한 척에 네 줄, 말은 세 줄로 탄다.
            int columns = !Horse ? 12 : _aboard ? 9 : 7;
            float dx = !Horse ? _aboard ? .92f : 1.02f : _aboard ? 1.22f : 1.72f, dz = Horse ? 2.75f : _branch == Branch.Bow ? 1.35f : 1.12f;
            if (_density > 1)
            {
                float squeeze = 1 / Mathf.Sqrt(_density);
                columns = Mathf.RoundToInt(columns / squeeze);
                dx *= squeeze;
                dz *= squeeze;
            }
            if (_aboard) columns = (columns + Ships - 1) / Ships * Ships;
            int rows = Mathf.CeilToInt((float)_men.Count / columns);
            if (_aboard) dz = Mathf.Min(dz, DeckRoom / Mathf.Max(1, rows - 1));
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                int row = i / columns, inRow = Mathf.Min(columns, _men.Count - row * columns);
                float x = (i % columns - (inRow - 1) / 2f) * dx;
                man.Rank = row;
                man.Ship = 1;
                float back = Horse ? Mathf.Abs(x) * .12f : 0;
                if (_aboard)
                {
                    // 마지막 줄의 모자란 병사도 세 척에 고루 나눈다.
                    int each = columns / Ships, place = i % columns;
                    man.Ship = place % Ships;
                    x = (man.Ship - 1) * Berth + (place / Ships - (each - 1) / 2f) * dx;
                    back = .25f;
                }
                man.Slot = new Vector2(x, ((rows - 1) / 2f - row) * dz - back) + man.Jitter * (_aboard ? .7f : 1);
                _men[i] = man;
            }
            _settled = false;
        }

        /// <summary>
        /// 병기를 나란히 세우고 병사들이 그 사이와 둘레를 메운다. 뒤쪽 번호의 병사가 병기에 붙고(앞 번호부터 쓰러진다), 나머지는 병기를 비켜 앞줄부터 선다.
        /// </summary>
        private void Surround()
        {
            List<SiegeEngine> standing = _engines.Where(e => !e.Broken).ToList();
            float ahead = Towers ? .6f : 1.3f, half = Towers ? 2.9f : 2.2f, front = Towers ? 4.6f : 5.2f, back = Towers ? 4.2f : 3.8f;
            for (int i = 0; i < standing.Count; i++) standing[i].Slot = new Vector2((i - (standing.Count - 1) / 2f) * (Towers ? 7.2f : 7), ahead);

            const float dx = 1.02f, dz = 1.12f;
            var free = new List<(Vector2 Slot, int Rank)>();
            for (int row = 0; free.Count < _men.Count; row++)
                for (int column = -7; column <= 7; column++)
                {
                    var slot = new Vector2(column * dx, 4.4f - row * dz);
                    if (standing.All(e => Mathf.Abs(slot.x - e.Slot.x) > half || slot.y > e.Slot.y + front || slot.y < e.Slot.y - back)) free.Add((slot, row));
                }
            Vector3[] crew = SiegeEngine.Crew(!Towers);
            int riding = Mathf.Min(_men.Count, crew.Length * standing.Count), walking = _men.Count - riding;
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                man.Engine = i < walking ? null : standing[(i - walking) % standing.Count];
                if (man.Engine != null) man.Perch = crew[(i - walking) / standing.Count];
                else (man.Slot, man.Rank) = (free[i].Slot + man.Jitter, free[i].Rank);
                _men[i] = man;
            }
            _settled = false;
        }

        /// <summary>대열을 옮긴다. 병사들은 걸어서 따라간다. now면 바로 그 자리에 선다.</summary>
        public void Move(Vector3 centre, float yaw, bool now = false)
        {
            // 뒤로 돌 때는 저마다 제자리에서 돌아선다. 앞줄과 뒷줄이 서로 지나가면 한가운데에 뭉친다.
            bool about = !now && !_aboard && _engines.Count == 0 && Mathf.Abs(Mathf.DeltaAngle(_yaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg)) > 120;
            Centre = centre;
            _heading = yaw;
            _settled = false;
            if (!now)
            {
                if (!_aboard) _yaw = yaw;      // 배는 천천히 뱃머리를 돌린다.
                if (!about) return;
                _men.Reverse();
                Form();
                return;
            }
            _yaw = yaw;
            if (_aboard != Deep(centre)) Board(!_aboard);
            _afloat = _aboard ? 1 : 0;
            for (int i = 0; i < Ships; i++) _berths[i] = World(new Vector2((i - 1) * Berth, 0));
            foreach (SiegeEngine engine in _engines) engine.Put(World(engine.Slot), yaw);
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
            _once = null;
            foreach (SiegeEngine engine in _engines) engine.Strike(front == Act.Attack);
            _settled = false;
        }

        /// <summary>모두가 거의 한꺼번에 그 동작을 한 번 한다.</summary>
        public void Perform(Act act, float push)
        {
            Pose(act, act, 0, push);
            _once = Time.timeSinceLevelLoad;
        }

        /// <summary>남은 병력에 맞춰 병사를 쓰러뜨린다. 앞줄이 많이 다친다.</summary>
        public void Shrink(int troops)
        {
            int left = CountFor(troops), engines = troops <= 0 ? 0 : troops * 2 > _troops ? 2 : 1;
            foreach (SiegeEngine engine in _engines.Where(e => !e.Broken).Skip(engines)) engine.Break();
            Clip clip = _motion[_dress, Act.Fall];
            while (_men.Count > left)
            {
                int i = _random.Next(Mathf.Max(1, Mathf.Min(_men.Count, Mathf.CeilToInt(_men.Count * .45f))));
                Man man = _men[i];
                _men.RemoveAt(i);
                Vector3 p = man.Engine != null && !Towers ? man.Engine.On(man.Perch) : Stand(man.At, man.Ship);
                float when = Time.timeSinceLevelLoad + Next(0, .45f);
                _fallen.Add(new Fallen
                {
                    Place = new Vector4(p.x, p.y, p.z, man.Yaw + Next(-.9f, .9f)),
                    Kind = new Vector4(man.Size, man.Random, clip.Start, clip.Frames),
                    Motion = new Vector4(when, -clip.Rate * Next(.85f, 1.15f), .88f + .24f * (man.Random * 7 % 1), man.Random * 13 % 1),
                    Until = when + (_aboard ? 3.2f : BodyTime), Drop = _aboard ? Deck + 1.2f : 0,
                });
            }
            Form();
        }

        /// <summary>병사들이 서 있는 곳. 화살을 쏘고 맞히는 데 쓴다.</summary>
        public List<Vector3> Places()
        {
            var places = new List<Vector3>();
            foreach (Man man in _men) places.Add(Stand(man.At, man.Ship));
            return places;
        }

        /// <summary>화살을 쏘는 자리. 정란 부대는 마루에 오른 병사만, 그 대신 세 대씩 쏜다.</summary>
        public List<Vector3> Archers() => !Towers ? Places()
            : Enumerable.Range(0, 3).SelectMany(_ => _men.Where(m => m.Engine != null).Select(m => m.Engine.On(m.Perch))).ToList();

        private Vector2 World(Vector2 slot)
        {
            float sin = Mathf.Sin(_yaw), cos = Mathf.Cos(_yaw), ahead = slot.y * (1.7f - .7f * Width) + _push, side = slot.x * Width;
            return new Vector2(Centre.x + cos * side + sin * ahead, Centre.z - sin * side + cos * ahead);
        }

        private bool Deep(Vector3 at) => _ground.Height(at.x, at.z) < Ground.Deep;

        /// <summary>뭍이면 땅 위, 깊은 물이면 흔들리는 갑판 위의 자리</summary>
        private Vector3 Stand(Vector2 at, int ship)
        {
            float ground = _ground.Height(at.x, at.y), deck = Ground.WaterLevel + Deck + _bob[ship];
            return new Vector3(at.x, Mathf.Lerp(ground, deck, Mathf.InverseLerp(-1.3f, Ground.Deep, ground)), at.y);
        }

        private void Board(bool aboard)
        {
            _aboard = aboard;
            Form();
        }

        /// <summary>배를 띄우거나 가라앉히고 흔든다. 떠 있는 동안에는 매 순간 바뀐다.</summary>
        private void Sail(float dt, float now)
        {
            if (_aboard != Deep(Centre)) Board(!_aboard);
            if (!_aboard) _yaw = _heading;
            else
            {
                float turn = Mathf.DeltaAngle(_yaw * Mathf.Rad2Deg, _heading * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                _yaw += Mathf.Clamp(turn, -3.2f * dt, 3.2f * dt);
            }
            if (!_aboard && _afloat <= 0) return;
            _settled = false;
            if (_afloat <= 0) for (int i = 0; i < Ships; i++) _berths[i] = World(new Vector2((i - 1) * Berth, 0));
            _afloat = Mathf.MoveTowards(_afloat, _aboard ? 1 : 0, dt * (_aboard ? 2.2f : .7f));
            for (int i = 0; i < Ships; i++)
            {
                _bob[i] = (.07f * Mathf.Sin(now * 1.35f + i * 2.1f) + .04f * Mathf.Sin(now * 2.2f + i)) * _afloat;
                // 내린 뒤에는 물가에 남았다가 사라진다.
                if (_aboard) _berths[i] = Vector2.Lerp(_berths[i], World(new Vector2((i - 1) * Berth, 0)), 1 - Mathf.Exp(-10 * dt));
                var turn = Quaternion.Euler(.9f * Mathf.Sin(now * 1.1f + i * 1.7f), _yaw * Mathf.Rad2Deg, 1.3f * Mathf.Sin(now * .9f + i * 2.6f));
                float sunk = (1 - Mathf.SmoothStep(0, 1, _afloat)) * 9;
                _places[i] = Matrix4x4.TRS(new Vector3(_berths[i].x, Ground.WaterLevel + _bob[i] - sunk, _berths[i].y), turn, Vector3.one);
            }
        }

        private Vector2 FlagSlot(int i) => _aboard ? new Vector2((i * (Ships - 1) / (_flags.Length - 1) - 1) * Berth + 1.1f, -5.1f)
            : new Vector2((i - (_flags.Length - 1) / 2f) * 4.6f, -(Horse ? 5.2f : 4.2f) - .9f * (i % 2));

        public void Update(float dt)
        {
            float now = Time.timeSinceLevelLoad;
            if (_fallen.RemoveAll(f => f.Until < now) > 0) _settled = false;
            if (_settled && !_dazed && _afloat <= 0) return;
            _settled = true;
            Sail(dt, now);

            _engines.RemoveAll(e => e.Gone);
            foreach (SiegeEngine engine in _engines)
            {
                engine.Update(dt, World(engine.Slot), _yaw, Speed * 1.25f);
                if (engine.Busy) _settled = false;
            }

            _bounds = new Bounds(Foot, Vector3.zero);
            if (_engines.Count > 0) _bounds.Encapsulate(new Bounds(Foot + Vector3.up * 5, new Vector3(20, 18, 20)));
            int k = 0;
            for (int i = 0; i < _men.Count; i++)
            {
                Man man = _men[i];
                Step(ref man, dt);
                _men[i] = man;
                Act act = Doing(man);
                Clip clip = _motion[_dress, act];
                float beat = act == Act.March ? .25f * man.Start : man.Start;
                float rate = clip.Rate * (act == Act.March || act == Act.Rush ? Horse ? 1.5f : 2.1f : .88f + .24f * man.Random);
                Vector3 p = man.Engine != null ? man.Engine.On(man.Perch) : Stand(man.At, man.Ship);
                _data[k++] = new Vector4(p.x, p.y, p.z, man.Yaw + man.Turn * (act == Act.Attack ? 1.6f : 1)
                    + (_dazed ? Mathf.Sin(now * (1.1f + man.Random) + man.Random * 40) * 1.5f : 0));
                _data[k++] = new Vector4(man.Size, man.Random, clip.Start, clip.Frames);
                // 음수는 시작한 때부터 한 번만 하라는 뜻이다 (Soldier.shader).
                if (_once.HasValue && act == _act) (beat, rate) = (_once.Value + .12f * man.Start + .03f * man.Rank, -clip.Rate);
                _data[k++] = new Vector4(beat, rate, .88f + .24f * (man.Random * 7 % 1), man.Random * 13 % 1);
                _bounds.Encapsulate(p);
            }
            foreach (Fallen body in _fallen)
            {
                Vector4 lying = body.Place;
                if (body.Drop > 0)
                {
                    lying.y -= body.Drop * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(body.Until - 1.4f, body.Until - .4f, now));
                    _settled = false;
                }
                _data[k++] = lying;
                _data[k++] = body.Kind;
                _data[k++] = body.Motion;
                _bounds.Encapsulate(body.Place);
            }
            if (k > 0) _buffer.SetData(_data, 0, 0, k);

            for (int i = 0; i < _flags.Length; i++)
            {
                Vector2 to = World(FlagSlot(i));
                _flags[i] = _aboard ? Vector2.Lerp(_flags[i], to, 1 - Mathf.Exp(-10 * dt)) : Vector2.MoveTowards(_flags[i], to, Speed * 1.5f * dt);
                if (_flags[i] != to) _settled = false;
                Vector3 p = Stand(_flags[i], i * (Ships - 1) / (_flags.Length - 1));
                // 깃발은 부대 방향이 아니라 바람을 따라 날린다.
                _flagData[i * 2] = new Vector4(p.x, p.y, p.z, .55f);
                _flagData[i * 2 + 1] = new Vector4(i % 2 == 0 ? 1 : .88f, i * .37f, 0, 0);
                _bounds.Encapsulate(p + Vector3.up * 5.5f);
            }
            _flagBuffer.SetData(_flagData);
            if (_afloat > 0) foreach (Vector2 berth in _berths) _bounds.Encapsulate(new Vector3(berth.x, 8, berth.y));
            _bounds.Expand(_afloat > 0 ? new Vector3(16, 4, 16) : new Vector3(5, 4, 5));
        }

        /// <summary>병기 부대에서는 병기가 싸운다. 정란에 오른 병사만 쏘고, 나머지는 밀거나 둘레를 지킨다.</summary>
        private Act Doing(Man man)
        {
            bool riding = man.Engine != null;
            if (riding ? man.Engine.Rolling && !Towers : man.Walking) return riding ? Act.March : Gait;
            if (_engines.Count > 0 && _front == Act.Attack) return riding && Towers ? Act.Attack : Act.Guard;
            return man.Rank < _frontRanks ? _front : _act;
        }

        private void Step(ref Man man, float dt)
        {
            if (man.Engine != null)
            {
                Vector3 p = man.Engine.On(man.Perch);
                (man.At, man.Yaw, man.Walking) = (new Vector2(p.x, p.z), man.Engine.Yaw, false);
                return;
            }
            Vector2 way = World(man.Slot) - man.At;
            float gap = way.magnitude;
            man.Walking = !_aboard && gap > (man.Walking ? .06f : .30f);
            float yaw = _yaw;
            if (_aboard) man.At += way * (1 - Mathf.Exp(-10 * dt));       // 배와 같은 빠르기로 움직여 갑판에서 미끄러지지 않는다.
            else if (gap > 0)
            {
                // 뒤처질수록 빨리 걸어 대열이 흩어지지 않게 한다.
                float speed = (gap > 3 ? Speed * (1 + Mathf.Min(1, gap / 12)) : Speed * .35f) * (.9f + .2f * man.Random);
                man.At += way * Mathf.Min(1, speed * dt / gap);
                if (gap > 3 && !Backing) yaw = Mathf.Atan2(way.x, way.y);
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
            foreach (SiegeEngine engine in _engines) engine.Draw(Parameters(_hull, _shipBlock));
            if (_afloat > 0) foreach (Matrix4x4 place in _places) Graphics.RenderMesh(Parameters(_hull, _shipBlock), distance < 70 ? _ship : _shipFar, 0, place);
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
