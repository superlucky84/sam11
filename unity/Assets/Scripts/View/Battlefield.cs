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
    /// <summary>
    /// 장면의 시작점. 데이터를 읽어 땅, 성, 병사를 세우고 입력을 명령 창구로 넘긴다.
    /// 나라에 벌어진 싸움이나 연습 전투가 있으면 그 전장을 함께 세우고, 없으면 전국 지도만 세운다 (DC-54).
    /// </summary>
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
        /// <summary>전투가 없으면 Desk와 Director는 null이다.</summary>
        public CommandDesk Desk { get; private set; }
        public CityDesk Cities { get; private set; }
        public MusterDesk Muster { get; private set; }
        public ArmyDesk Armies { get; private set; }

        /// <summary>전국 지도에서 대응을 물어 잠시 전장으로 왔으면 돌아갈 곳</summary>
        private (Vector3 Focus, float Yaw, float Distance)? _return;
        private Brushwork _brush;

        /// <summary>장면을 다시 열어도 이어지는 천하 (규칙서 RL-118, DC-54)</summary>
        private static (WorldMap Map, Task<Passage> Ways, Task<Domain> Domain, Campaign War)? _kept;
        /// <summary>장면을 다시 열면 먼저 볼 도시. 없으면 첫 도시</summary>
        private static string _visit;

        /// <summary>병사 수의 배율. 성능을 잴 때만 바꾼다.</summary>
        public static float Density = 1;
        /// <summary>정해 두면 늘 같은 전투가 된다. 시험에서만 쓴다.</summary>
        public static uint? Seed;

        private void Awake()
        {
            QualitySettings.vSyncCount = 1;
            Time.timeScale = 1;
            string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));
            Art art = _art = new Art();
            _camera = rig.GetComponent<Camera>();
            Mood.Set(sun, art.Sky, volume);
            uint seed = Seed ?? (uint)Environment.TickCount;
            bool first = !_kept.HasValue;
            if (first)
            {
                WorldMap map = WorldMap.Read(Read("world-196.json"));
                // 길을 찾는 데 시간이 걸리므로 땅을 만드는 동안 함께 셈한다.
                Task<Passage> finding = Task.Run(() => new Passage(map));
                _kept = (map, finding, Task.Run(() => new Domain(map)), new Campaign(Read, map, () => finding.Result, seed));
            }
            (WorldMap world, Task<Passage> ways, Task<Domain> domain, Campaign war) = _kept.Value;
            BattleSite practice = Battles.Chosen;
            Battle battle = practice == null ? war.Front?.Battle : null;
            GameData data = practice == null ? war.Front?.Data : GameData.Load(Read, practice.File);
            if (practice != null) battle = new Battle(data, seed, Battles.Player);
            Castle castle = null;
            Outpost gate = null;
            string place = null;
            if (data != null) (place, castle, gate) = BuildField(data.Scenario, world, ways, art);
            else
            {
                // 싸움이 없으면 온 땅이 전국 지도다.
                _land = new Continent(world, ways.Result, null, new WorldPoint(0, 0), Vector3.zero);
                rig.Limit = null;
                string city = war.Mine.City(_visit ?? "") == null ? war.Mine.Cities[0].Id : _visit;
                rig.Home = _land.Place(world.Cities.First(c => c.Id == city).At);
            }
            _land.Build(transform, art.Ground, art.Water);
            rig.Ground = _land;
            rig.World = _land.Area;
            rig.Whole = Atlas.Middle(world, _land);

            WorldFaction mine = world.Factions.First(f => f.Id == war.PlayerId);
            Hud = new Hud(document, practice != null ? "연습: " + practice.Name : data != null ? data.Scenario.Name : mine.Name + "군", amount => rig.Zoom(amount), () => Atlas.Toggle(), _brush = new Brushwork(_camera)) { Lasting = practice == null };
            Atlas = new Atlas(world, ways.Result, domain.Result, _land, new Realm(world, domain.Result, _land), Hud, rig, art, transform, castle, gate, place, c => war.Mine.City(c.Id)?.Land);
            if (battle != null)
            {
                string player = practice == null ? war.PlayerId : Battles.Player;
                FactionView view = battle.ViewFor(player);
                rig.Home = Post(view, rig.Home);
                Director = new Director(data.Scenario, view, _ground, new TrailPaths(_ground, data.Scenario.Map, transform), art, Hud, rig, _camera, Density);
                Desk = new CommandDesk(battle, data.Scenario, player, Hud, _paint, rig, Director, StartCoroutine, practice == null ? war : null, Open, Leave);
            }
            Atlas.Begin = (site, side) =>
            {
                Battles.Choose(site, side);
                Open();
            };
            BuildDesks(war, practice != null);
            if (first)
            {
                Hud.Log("내 부대를 누르고 파란 칸이나 적을 누르세요. 명령하지 않은 부대는 맡긴 일을 합니다.", Hud.Dim);
                Hud.Log("끌기 이동, 휠·두 손가락 확대, 오른쪽 끌기 회전, Tab 다음 부대, Enter 진행", Hud.Dim);
                Hud.Log("전국 지도(M)에서 내 도시를 누르면 시설을 짓고, 부대를 꾸려 지원군을 보낼 수 있습니다.", Hud.Dim);
            }
            if (battle != null)
            {
                rig.Look(rig.Home, -14, 122, true);
                Desk.Begin();
            }
            else Cities.GoTo(_visit ?? war.Mine.Cities[0].Id, true);
        }

        /// <summary>전장을 처음 볼 자리. 정해 둔 자리에 내 부대가 없으면(다시 쳐들어가거나 다른 길로 왔을 때) 내 부대를 본다.</summary>
        private static Vector3 Post(FactionView view, Vector3 planned)
        {
            const float Near = Field.HexSize * 8;
            List<Vector3> mine = view.Units.Where(view.IsOwn).Select(u => Field.Center(u.Coord)).ToList();
            return mine.Count == 0 || mine.Any(at => Vector3.Distance(at, planned) < Near) ? planned : mine.OrderBy(at => Vector3.Distance(at, planned)).First();
        }

        /// <summary>전장의 자세한 땅과 거점을 세우고, 그 둘레에 대륙을 잇는다.</summary>
        /// <returns>싸우는 도시나 길목, 전장에 선 성이나 관문</returns>
        private (string Place, Castle Castle, Outpost Gate) BuildField(Scenario scenario, WorldMap world, Task<Passage> ways, Art art)
        {
            _scenario = scenario;
            Stronghold goal = scenario.Strongholds.First(s => s.Id == scenario.Objective.CastleId);
            WorldPost post = world.Posts.FirstOrDefault(p => p.Id == goal.Id);
            Vector3 anchor = Field.Center(goal.Coord);
            bool port = goal is Gate entrance && entrance.IsPort;
            if (port)
            {
                // 지도의 항구는 강둑에서 떨어져 크게 그리므로, 강둑끼리 맞춰야 전장의 강이 대륙의 강으로 이어진다.
                float turn = (float)post.Turn * Mathf.Deg2Rad;
                anchor = new Ground.Quay(goal, scenario.Map).Bank - new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (float)WorldMap.PortRoom;
            }
            WorldPoint home = post?.At ?? world.Cities.First(c => c.Id == goal.Id).At;
            Vector3 a = Field.Center(Hex.FromOffset(0, scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(scenario.Map.Width - 1, 0));
            Rect limit = Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            rig.Limit = limit;
            _ground = new Ground(scenario, Continent.Passing(world, home, anchor, limit));
            _ground.Build(transform, art.Ground, art.Water);
            _scatter = new Scatter(_ground, scenario, art);
            _paint = new HexPaint(scenario.Map, art.Ground, _ground.River);
            _land = new Continent(world, ways.Result, _ground, home, anchor);
            rig.Home = Field.Center(scenario.Focus);
            Castle castle = null;
            foreach (City city in scenario.Cities)
            {
                var built = new Castle(world.Cities.First(c => c.Id == city.Id), Field.Center(city.Coord) + Vector3.up * .35f, art, transform);
                castle ??= built;
            }
            Outpost gate = null;
            if (port) gate = new Outpost(world, post, new Ground.Quay(goal, scenario.Map), art, transform);
            else if (post != null)
            {
                // 관문의 앞은 바깥을 본다 (규칙서 RL-427).
                var pass = new Ground.Pass(goal);
                Vector3 side = pass.Across;
                if (Vector3.Dot(Field.Center(Hex.Neighbor(goal.Coord, ((Gate)goal).Facing.Value)) - Field.Center(goal.Coord), side) < 0) side = -side;
                // 모델의 돌바닥은 묻고 전장의 흙을 보인다.
                gate = new Outpost(world, post, pass.Middle + Vector3.down, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg, art, transform);
            }
            return (goal.Id, castle, gate);
        }

        /// <summary>도시, 부대 꾸리기, 길 위의 부대를 다루는 창들을 세우고 서로 잇는다. 창은 한 번에 하나만 열린다.</summary>
        private void BuildDesks(Campaign war, bool practice)
        {
            Cities = new CityDesk(war, Hud, Atlas, rig, _land, Desk, practice, _art, transform, Leave, Again);
            Muster = new MusterDesk(war, Hud, Atlas, rig, _land);
            Armies = new ArmyDesk(war, Hud, Atlas, rig, _land);
            Muster.KeepOff(Cities.Turn);
            void Clear()
            {
                Cities.Close();
                Armies.Close();
                Muster.Close();
                Atlas.Cancel();
            }
            Muster.Opening = Armies.Opening = Clear;
            Cities.Opening = () =>
            {
                Armies.Close();
                Muster.Close();
            };
            Cities.Muster = city => Muster.Begin(city);
            Cities.Follow = army => Armies.Pick(army);
            Cities.Passed = () =>
            {
                Muster.Close();
                Armies.Refresh();
            };
            Armies.Changed = Cities.Renew;
            Muster.Closed = (city, sent) =>
            {
                Armies.Refresh();
                Cities.Renew();
            };
            Atlas.Offer = (card, city) =>
            {
                if (!war.CanStrike(city.Id)) return;
                bool fighting = war.Front?.PlaceId == city.Id;
                string from = Muster.Nearest(city.Id);
                card.Rows.Add((fighting ? "우리 부대가 싸우고 있습니다." : "길이 닿으면 쳐서 빼앗을 수 있습니다.", new List<Choice>
                {
                    new Choice { Text = fighting ? "지원군 보내기" : "부대를 꾸려 치기", Strong = true, Blocked = from == null ? "이곳까지 갈 길이 없습니다." : null, Do = () => Muster.Begin(from, city.Id) },
                }));
            };
            Cities.Opened = front => Hud.ShowEnd($"{NameOf(front.PlaceId)} 싸움", $"우리 부대가 {NameOf(front.PlaceId)}에 닿았습니다. 적이 성 밖으로 나와 맞섭니다.", new Choice { Text = "전장으로", Strong = true, Do = Open });
            Armies.Refresh();
            if (practice || Desk == null) return;
            Desk.Passed = () => Cities.Pass().Field;
            Desk.Ended = end => ShowAftermath(war, end);
        }

        private static string NameOf(string cityId) => _kept.Value.Map.Cities.First(c => c.Id == cityId).Name;

        /// <summary>나라의 싸움이 끝나고 남은 것을 보여 준다 (규칙서 RL-440, RL-441).</summary>
        private void ShowAftermath(Campaign war, Aftermath end)
        {
            string name = NameOf(end.PlaceId);
            bool won = end.WinnerId == war.PlayerId;
            var lines = new List<string>();
            if (won && end.Taken)
            {
                int built = end.City.Sites.Count(s => s.Facility != null);
                lines.Add($"시설 {built}곳과 금 {end.City.Gold:N0}, 병량 {end.City.Food:N0}을 이어받았습니다.");
                lines.Add($"이제 성에는 병사 {end.City.Troops:N0}명이 있습니다. 싸움에 시달려 치안은 {end.City.Order}입니다.");
            }
            else lines.Add(won ? $"{Korean.Object(name)} 지켜 냈습니다." : $"{Korean.Object(name)} 빼앗지 못했습니다. 장수들은 가까운 우리 도시로 돌아갑니다.");
            if (end.FallenId != null) lines.Add($"도시를 모두 잃은 {Korean.Subject(war.Map.Factions.First(f => f.Id == end.FallenId).Name + "군")} 흩어졌습니다!");
            Hud.Log(won ? end.Taken ? $"{Korean.Object(name)} 차지했습니다!" : $"{Korean.Object(name)} 지켰습니다." : $"{name} 싸움에서 졌습니다.", won ? Hud.Gold : Hud.Red);
            _visit = end.City?.Id;
            Hud.ShowEnd(won ? end.Taken ? $"{name} 점령" : "승리" : "패배", string.Join("\n", lines), new Choice { Text = end.City != null ? $"{name} 다스리기" : "나라로 돌아가기", Strong = true, Do = Open });
        }

        /// <summary>연습을 그만두고 하던 판으로 돌아간다.</summary>
        private static void Leave()
        {
            Battles.Leave();
            Open();
        }

        /// <summary>천하를 처음부터 다시 시작한다.</summary>
        private static void Again()
        {
            _kept = null;
            _visit = null;
            Hud.Forget();
            Leave();
        }

        /// <summary>장면을 다시 연다. 벌어진 싸움이나 고른 연습이 있으면 그 전장이 선다.</summary>
        private static void Open() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        private void Update()
        {
            ReadKeys();
            ReadMouse();
            // 전국 지도에서는 전장이 보이지 않으므로 전투의 재생을 빨리 넘긴다.
            Time.timeScale = !Busy || Desk.Asking ? 1 : Atlas.Wide ? 14 : Desk.Hurry ? 4 : 1;
            Atlas.Busy = Busy;
            Director?.Update();
            _paint?.Apply();
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, .05f);
            if (Time.unscaledTime < _nextStatus) return;
            _nextStatus = Time.unscaledTime + .5f;
            Hud.SetStatus((Director == null ? "" : $"병사 {Director.Soldiers:N0}명   ") + $"{1 / _frameTime:0} FPS");
        }

        /// <summary>전투를 재생하는 중인지</summary>
        private bool Busy => Desk != null && Desk.Busy;

        private void LateUpdate()
        {
            Mood.Follow(rig.Distance);
            _brush.Follow(rig.Distance);
            _land.Follow(rig.Distance);
            Hud.Update(_camera);
            Atlas.Update(_camera);
            Cities.Update(_camera);
            Armies.Update(_camera);
            Muster.Update();
            // 점으로도 보이지 않을 만큼 멀면 나무와 병사를 그리지 않는다.
            if (Director == null || rig.Distance > 2400) return;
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
            if (Atlas.Wide && Desk != null && Desk.Asking)
            {
                _return ??= rig.Goal;
                Atlas.ToField(Desk.AskedAt);
            }
            if (_return.HasValue && !Busy)
            {
                rig.Fly(_return.Value.Focus, _return.Value.Yaw, _return.Value.Distance);
                _return = null;
            }
            if (Atlas.Wide)
            {
                if (keys.enterKey.wasPressedThisFrame) Cities.Go();
                if (keys.escapeKey.wasPressedThisFrame && !Muster.Close() && !Armies.Close() && !Cities.Cancel() && !Atlas.Cancel()) Atlas.Toggle();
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
                Desk?.Hover(null);
                Vector3? ground = !rig.Blocked && _land.Raycast(_camera.ScreenPointToRay(at), out hit) ? hit : (Vector3?)null;
                Cities.Hover(ground);
                if (!rig.Clicked || Busy) return;
                Vector2 panel = Hud.ToPanel(at);
                // 부대를 꾸리는 동안 지도를 누르면 갈 곳을 고르는 것이다.
                if (Muster.Open) Muster.Tap(Atlas.CityAt(panel, ground));
                else if (Armies.Tap(panel)) return;
                else if (Cities.Tap(panel, ground)) Atlas.Cancel();
                else
                {
                    Cities.Close();
                    Armies.Close();
                    Atlas.Tap(panel, ground);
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
