using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sam11.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>전장 장면의 시작점. 데이터를 읽어 땅, 성, 병사를 세우고 입력을 명령 창구로 넘긴다.</summary>
    public sealed class Battlefield : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField] private Volume volume;
        [SerializeField] private CameraRig rig;
        [SerializeField] private UIDocument document;

        private Scenario _scenario;
        private Art _art;
        private Ground _ground;
        private Continent _land;
        private Scatter _scatter;
        private HexPaint _paint;
        private Camera _camera;
        private float _frameTime = 1 / 60f, _nextStatus;

        public CameraRig Rig => rig;
        public Continent Ground => _land;
        public Atlas Atlas { get; private set; }
        public Hud Hud { get; private set; }
        public Director Director { get; private set; }
        /// <summary>지금 화풍의 이름</summary>
        public string Look => _brush.Name;
        public CommandDesk Desk { get; private set; }
        public CityDesk Cities { get; private set; }

        /// <summary>전국 지도에서 대응을 물어 잠시 전장으로 왔으면 돌아갈 곳</summary>
        private (Vector3 Focus, float Yaw, float Distance)? _return;
        private Brushwork _brush;

        /// <summary>전장을 바꿔도 이어지는 것: 지도와 나라 살림 (규칙서 RL-118)</summary>
        private static (WorldMap Map, Task<Passage> Ways, Task<Domain> Domain, Nation Nation)? _kept;

        /// <summary>병사 수의 배율. 성능을 잴 때만 바꾼다.</summary>
        public static float Density = 1;
        /// <summary>정해 두면 늘 같은 전투가 된다. 시험에서만 쓴다.</summary>
        public static uint? Seed;

        private void Awake()
        {
            QualitySettings.vSyncCount = 1;
            Time.timeScale = 1;
            string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));
            GameData data = GameData.Load(Read, Battles.Chosen.File);
            _scenario = data.Scenario;
            string player = Battles.Player;
            Art art = _art = new Art();
            _camera = rig.GetComponent<Camera>();
            Mood.Set(sun, art.Sky, volume);
            uint seed = Seed ?? (uint)Environment.TickCount;
            if (!_kept.HasValue)
            {
                WorldMap map = WorldMap.Read(Read("world-196.json"));
                // 길을 찾는 데 시간이 걸리므로 땅을 만드는 동안 함께 셈한다.
                _kept = (map, Task.Run(() => new Passage(map)), Task.Run(() => new Domain(map)), new Nation(Read, map, data.Officers, seed + 1));
            }
            (WorldMap world, Task<Passage> ways, Task<Domain> domain, Nation nation) = _kept.Value;
            Stronghold goal = _scenario.Strongholds.First(s => s.Id == _scenario.Objective.CastleId);
            WorldPost post = world.Posts.FirstOrDefault(p => p.Id == goal.Id);
            Vector3 anchor = Field.Center(goal.Coord);
            bool port = goal is Gate place && place.IsPort;
            if (port)
            {
                // 지도의 항구는 강둑에서 떨어져 크게 그리므로, 강둑끼리 맞춰야 전장의 강이 대륙의 강으로 이어진다.
                float turn = (float)post.Turn * Mathf.Deg2Rad;
                anchor = new Ground.Quay(goal, _scenario.Map).Bank - new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (float)WorldMap.PortRoom;
            }
            WorldPoint home = post?.At ?? world.Cities.First(c => c.Id == goal.Id).At;
            Vector3 a = Field.Center(Hex.FromOffset(0, _scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(_scenario.Map.Width - 1, 0));
            rig.Limit = Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            _ground = new Ground(_scenario, Continent.Passing(world, home, anchor, rig.Limit));
            _ground.Build(transform, art.Ground, art.Water);
            _scatter = new Scatter(_ground, _scenario, art);
            _paint = new HexPaint(_scenario.Map, art.Ground, _ground.River);
            _land = new Continent(world, ways.Result, _ground, home, anchor);
            _land.Build(transform, art.Ground, art.Water);
            rig.Ground = _land;
            rig.World = _land.Area;
            rig.Whole = Atlas.Middle(world, _land);
            rig.Home = Field.Center(_scenario.Focus);
            Castle castle = null;
            foreach (City city in _scenario.Cities)
            {
                var built = new Castle(world.Cities.First(c => c.Id == city.Id), Field.Center(city.Coord) + Vector3.up * .35f, art, transform);
                castle ??= built;
            }
            Outpost gate = null;
            if (port) gate = new Outpost(world, post, new Ground.Quay(goal, _scenario.Map), art, transform);
            else if (post != null)
            {
                // 관문의 앞은 치는 쪽이 오는 곳을 본다.
                var pass = new Ground.Pass(goal);
                Vector3 side = pass.Across;
                List<UnitSetup> foes = _scenario.Units.Where(u => u.FactionId != goal.FactionId).ToList();
                if (foes.Sum(u => Vector3.Dot(Field.Center(u.Coord) - Field.Center(goal.Coord), side)) < 0) side = -side;
                // 모델의 돌바닥은 묻고 전장의 흙을 보인다.
                gate = new Outpost(world, post, pass.Middle + Vector3.down, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg, art, transform);
            }

            Hud = new Hud(document, _scenario.Name, amount => rig.Zoom(amount), () => Atlas.Toggle(), _brush = new Brushwork(_camera));
            Atlas = new Atlas(world, ways.Result, domain.Result, _land, new Realm(world, domain.Result, _land), Hud, rig, art, transform, castle, gate, goal.Id, c => nation.City(c.Id)?.Land);
            Director = new Director(_scenario, _ground, art, Hud, rig, _camera, Density);
            Desk = new CommandDesk(new Battle(data, seed, player), _scenario, player, Hud, _paint, rig, Director,
                StartCoroutine, () => nation.Date, () =>
                {
                    _kept = null;
                    Battles.Choose(Battles.All[0], Battles.All[0].Sides[0].FactionId);
                    Open();
                }, Open, () => Cities.GoHome());
            Atlas.Begin = (site, side) =>
            {
                Battles.Choose(site, side);
                Open();
            };
            Cities = new CityDesk(nation, Hud, Atlas, rig, _land, Desk, art, transform);
            Desk.Passed = Cities.Pass;
            Hud.Log("내 부대를 누르고 파란 칸이나 적을 누르세요. 명령하지 않은 부대는 맡긴 일을 합니다.", Hud.Dim);
            Hud.Log("끌기 이동, 휠·두 손가락 확대, 오른쪽 끌기 회전, Tab 다음 부대, Enter 진행", Hud.Dim);
            Hud.Log("전국 지도(M)에서 내 도시로 다가가면 성 밖의 땅에 시설을 지을 수 있습니다.", Hud.Dim);
            rig.Look(rig.Home, -14, 122, true);
            Desk.Begin();
        }

        /// <summary>고른 전장을 연다.</summary>
        private static void Open() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        private void Update()
        {
            ReadKeys();
            ReadMouse();
            // 전국 지도에서는 전장이 보이지 않으므로 전투의 재생을 빨리 넘긴다.
            Time.timeScale = !Desk.Busy || Desk.Asking ? 1 : Atlas.Wide ? 14 : Desk.Hurry ? 4 : 1;
            Director.Update();
            _paint.Apply();
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, .05f);
            if (Time.unscaledTime < _nextStatus) return;
            _nextStatus = Time.unscaledTime + .5f;
            Hud.SetStatus($"병사 {Director.Soldiers:N0}명   {1 / _frameTime:0} FPS");
        }

        private void LateUpdate()
        {
            Mood.Follow(rig.Distance);
            _brush.Follow(rig.Distance);
            _land.Follow(rig.Distance);
            Hud.Update(_camera);
            Atlas.Update(_camera);
            Cities.Update(_camera);
            // 점으로도 보이지 않을 만큼 멀면 나무와 병사를 그리지 않는다.
            if (rig.Distance > 2400) return;
            _scatter.Draw(_camera);
            Director.Draw(_camera.transform.position);
        }

        private void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || Hud.Ended) return;
            if (keys.vKey.wasPressedThisFrame) _brush.Next();
            if (keys.mKey.wasPressedThisFrame) Atlas.Toggle();
            // 대응을 물을 때는 공격받은 부대가 보여야 한다.
            if (Atlas.Wide && Desk.Asking)
            {
                _return ??= rig.Goal;
                Atlas.ToField(Desk.AskedAt);
            }
            if (_return.HasValue && !Desk.Busy)
            {
                rig.Fly(_return.Value.Focus, _return.Value.Yaw, _return.Value.Distance);
                _return = null;
            }
            if (Atlas.Wide)
            {
                if (keys.enterKey.wasPressedThisFrame) Desk.EndTurn();
                if (keys.escapeKey.wasPressedThisFrame && !Cities.Cancel() && !Atlas.Cancel()) Atlas.Toggle();
                return;
            }
            if (Desk.Asking)
            {
                if (keys.digit1Key.wasPressedThisFrame) Desk.Answer(Response.Counter);
                if (keys.digit2Key.wasPressedThisFrame) Desk.Answer(Response.Hold);
                if (keys.digit3Key.wasPressedThisFrame) Desk.Answer(Response.Yield);
                if (keys.enterKey.wasPressedThisFrame) Desk.AnswerNaturally();
                return;
            }
            if (Desk.Busy)
            {
                if (keys.spaceKey.wasPressedThisFrame) Desk.Hurry = true;
                return;
            }
            if (keys.enterKey.wasPressedThisFrame) Desk.EndTurn();
            if (keys.tabKey.wasPressedThisFrame) Desk.Next();
            if (keys.escapeKey.wasPressedThisFrame) Desk.Cancel();
        }

        private void ReadMouse()
        {
            if (Mouse.current == null) return;
            Vector2 at = Mouse.current.position.ReadValue();
            rig.Blocked = Hud.Covers(at);
            HexCoord? cell = null;
            Vector3 hit;
            if (Atlas.Wide)
            {
                Desk.Hover(null);
                Vector3? ground = !rig.Blocked && _land.Raycast(_camera.ScreenPointToRay(at), out hit) ? hit : (Vector3?)null;
                Cities.Hover(ground);
                if (!rig.Clicked || Desk.Busy) return;
                if (Cities.Tap(Hud.ToPanel(at), ground)) Atlas.Cancel();
                else
                {
                    Cities.Close();
                    Atlas.Tap(Hud.ToPanel(at), ground);
                }
                return;
            }
            if (!rig.Blocked && _land.Raycast(_camera.ScreenPointToRay(at), out hit))
            {
                HexCoord c = Field.At(hit.x, hit.z);
                if (_scenario.Map.Contains(c)) cell = c;
            }
            string plate = rig.Clicked ? Hud.PlateAt(at) : null;
            if (plate != null) Desk.TapPlate(plate);
            else if (rig.Clicked) Desk.Tap(cell);
            else Desk.Hover(cell);
        }

        private void OnDestroy()
        {
            Mood.Reset();
            _scatter?.Dispose();
            Director?.Dispose();
            _brush?.Dispose();
        }
    }
}
