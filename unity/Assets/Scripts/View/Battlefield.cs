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

        internal static Campaign War => _kept.Value.War;

        /// <summary>전국 지도에서 대응을 물어 잠시 전장으로 왔으면 돌아갈 곳</summary>
        private (Vector3 Focus, float Yaw, float Distance)? _return;
        private Brushwork _brush;

        /// <summary>장면을 다시 열어도 이어지는 천하 (규칙서 RL-118, DC-54)</summary>
        private static (WorldMap Map, Task<Passage> Ways, Task<Domain> Domain, Campaign War)? _kept;
        /// <summary>장면을 다시 열면 먼저 볼 내 도시나 길목. 없으면 첫 도시</summary>
        private static string _visit;
        /// <summary>장면을 다시 열면 전장을 펼칠 싸움터. 없으면 전국 지도만 세운다 (규칙서 RL-449).</summary>
        private static string _watch;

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
                _watch = _kept.Value.War.Front?.PlaceId;
            }
            (WorldMap world, Task<Passage> ways, Task<Domain> domain, Campaign war) = _kept.Value;
            if (first)
            {
                ways.Wait();
                war.Survey();
            }
            BattleSite practice = Battles.Chosen;
            Front front = practice == null && _watch != null ? war.FrontAt(_watch) : null;
            Battle battle = front?.Battle;
            GameData data = practice == null ? front?.Data : GameData.Load(Read, practice.File);
            if (practice != null) battle = new Battle(data, seed, Battles.Player);
            Castle castle = null;
            Outpost gate = null;
            string place = null;
            if (data != null) (place, castle, gate) = BuildField(data.Scenario, world, ways, art);
            else
            {
                // 싸움이 없으면 온 땅이 전국 지도다.
                _land = new Continent(world, ways.Result, null, null, new WorldPoint(0, 0), Vector3.zero);
                rig.Limit = null;
                _visit ??= war.Mine.Cities.FirstOrDefault()?.Id;
                rig.Home = _visit == null ? Atlas.Middle(world, _land) : _land.Place(world.Place(_visit).At);
            }
            _land.Build(transform, art.Ground, art.Water);
            rig.Ground = _land;
            rig.World = _land.Area;
            rig.Whole = Atlas.Middle(world, _land);

            WorldFaction mine = world.Factions.First(f => f.Id == war.PlayerId);
            Hud = new Hud(document, practice != null ? "연습: " + practice.Name : data != null ? data.Scenario.Name : mine.Name + "군", amount => rig.Zoom(amount), () => Atlas.Toggle(), _brush = new Brushwork(_camera)) { Lasting = practice == null };
            Atlas = new Atlas(world, ways.Result, domain.Result, _land, new Realm(world, domain.Result, _land), Hud, rig, art, transform, castle, gate, place, id => practice == null && war.FrontAt(id) != null, id => war.Wars.Any(w => w.Place.Id == id), c => war.Mine.City(c.Id)?.Land);
            if (battle != null)
            {
                string player = practice == null ? war.PlayerId : Battles.Player;
                FactionView view = battle.ViewFor(player);
                rig.Home = Post(view, rig.Home);
                Director = new Director(data.Scenario, view, _ground, new TrailPaths(_ground, data.Scenario.Map, transform), art, Hud, rig, _camera, Density);
                Desk = new CommandDesk(battle, data.Scenario, player, Hud, _paint, rig, Director, StartCoroutine, practice == null ? war : null, front, Open, Leave);
            }
            Atlas.Face = faction => Art.Portrait(war.LordOf(faction.Id)?.PortraitKey);
            Atlas.Begin = (site, side) =>
            {
                Battles.Choose(site, side);
                Open();
            };
            BuildDesks(war, front, practice != null);
            if (first)
            {
                Hud.Log("내 부대를 누르고 파란 칸이나 적을 누르세요. 명령하지 않은 부대는 맡긴 일을 합니다.", Hud.Dim);
                Hud.Log("끌기 이동, 휠·두 손가락 확대, 오른쪽 끌기 회전, Tab 다음 부대, Enter 진행", Hud.Dim);
                Hud.Log("전국 지도(M)에서 내 도시를 누르면 시설을 짓고, 부대를 꾸려 길이 닿는 어디든 보낼 수 있습니다.", Hud.Dim);
            }
            if (battle != null)
            {
                rig.Look(rig.Home, -14, 122, true);
                Desk.Begin();
            }
            else if (_visit == null) rig.Look(rig.Whole, 0, CameraRig.Farthest, true);
            else if (war.Mine.City(_visit) != null) Cities.GoTo(_visit, true);
            else
            {
                rig.Look(rig.Home, 0, CityDesk.Visit, true);
                if (war.Armies.FirstOrDefault(a => a.Camped && a.GoalId == _visit) is Army camped) Armies.Pick(camped.Id, false);
            }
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
            if (port && !scenario.Home.HasValue)
            {
                // 지도의 항구는 강둑에서 떨어져 크게 그리므로, 강둑끼리 맞춰야 전장의 강이 대륙의 강으로 이어진다.
                float turn = (float)post.Turn * Mathf.Deg2Rad;
                anchor = new Ground.Quay(goal, scenario.Map).Bank - new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (float)WorldMap.PortRoom;
            }
            WorldPlace spot = world.Place(goal.Id);
            WorldPoint home = scenario.Home ?? spot.At;
            Vector3 a = Field.Center(Hex.FromOffset(0, scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(scenario.Map.Width - 1, 0));
            Rect limit = Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            rig.Limit = limit;
            _ground = new Ground(scenario, scenario.Around == null ? Continent.Passing(world, home, anchor, limit) : null);
            _ground.Build(transform, art.Ground, art.Water);
            _scatter = new Scatter(_ground, scenario, art);
            _paint = new HexPaint(scenario.Map, art.Ground, _ground.River);
            _land = new Continent(world, ways.Result, _ground, spot, home, anchor);
            rig.Home = Field.Center(scenario.Focus);
            Castle castle = null;
            foreach (City city in scenario.Cities)
            {
                WorldCity real = world.Cities.First(c => c.Id == city.Id);
                Vector3 at = Field.Center(city.Coord) + Vector3.up * .35f;
                // 지도에서 떼어 만든 전장의 성은 지도와 같은 쪽을 본다.
                var built = scenario.Home.HasValue ? new Castle(real, at, _land.Place(real.At), (float)world.Facing(real), art, transform) : new Castle(real, at, at, 0, art, transform);
                castle ??= built;
            }
            Outpost gate = null;
            if (port) gate = new Outpost(world, post, new Ground.Quay(goal, scenario.Map), art, transform);
            else if (post != null)
            {
                // 관문의 앞은 바깥을 본다 (규칙서 RL-427).
                var pass = new Ground.Pass(goal);
                Vector3 side = pass.Across;
                (double east, double south) = ((Gate)goal).Facing.Value;
                if (Vector3.Dot(new Vector3((float)east, 0, -(float)south), side) < 0) side = -side;
                // 모델의 돌바닥은 묻고 전장의 흙을 보인다.
                gate = new Outpost(world, post, pass.Middle + Vector3.down, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg, art, transform);
            }
            return (goal.Id, castle, gate);
        }

        /// <summary>도시, 부대 꾸리기, 길 위의 부대를 다루는 창들을 세우고 서로 잇는다. 창은 한 번에 하나만 열린다.</summary>
        /// <param name="front">전장을 펼친 싸움. 연습이거나 전국 지도만 세웠으면 null</param>
        private void BuildDesks(Campaign war, Front front, bool practice)
        {
            Cities = new CityDesk(war, Hud, Atlas, rig, _land, Desk, front, practice, _art, transform, Leave, Again);
            Muster = new MusterDesk(war, Hud, Atlas, rig, _land);
            Armies = new ArmyDesk(war, Hud, Atlas, rig, _land, front);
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
            Cities.Spot = army => Armies.Spot(army);
            Armies.CanReinforce = place => Muster.Nearest(place.Id) != null;
            Armies.Reinforce = place => Muster.Begin(Muster.Nearest(place.Id), place.Id);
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
            Atlas.Offer = (card, place) =>
            {
                string guard = Words.Guard(war.HoldAt(place.Id));
                if (war.Wars.FirstOrDefault(w => w.Place == place) is var (_, attacker) && attacker != null)
                    card.Lines.Add($"{NameOf(war, attacker)}군이 치고 있습니다. 싸움이 끝날 때까지는 부대를 보내도 끼어들지 못하고 돌아옵니다.");
                if (place.FactionId == war.PlayerId)
                {
                    if (place is WorldPost) card.Lines.Add(guard);
                    return;
                }
                Front here = war.FrontAt(place.Id);
                if (here != null) card.Rows.Add(("우리 부대가 싸우고 있습니다.", new List<Choice> { new Choice { Text = "전장으로", Strong = true, Do = () => Visit(here) } }));
                string from = Muster.Nearest(place.Id);
                WorldPlace barrier = from == null ? war.Mine.Cities.Select(c => war.Barrier(c.Id, place.Id)).FirstOrDefault(p => p != null && Muster.Nearest(p.Id) != null) : null;
                if (from != null) card.Rows.Add((guard, new List<Choice> { new Choice { Text = here != null ? "지원군 보내기" : "부대를 꾸려 치기", Strong = here == null, Do = () => Muster.Begin(from, place.Id) } }));
                else if (barrier != null) card.Rows.Add(($"{guard}. 가는 길을 {Korean.Subject(barrier.Name)} 막고 있습니다.", new List<Choice> { new Choice { Text = $"{barrier.Name}부터 치기", Strong = true, Do = () => Muster.Begin(Muster.Nearest(barrier.Id), barrier.Id) } }));
                else card.Lines.Add(guard + ". 우리 도시에서 갈 길이 없습니다.");
            };
            Cities.ToField = Armies.Visit = Visit;
            Cities.Went = news => ShowNews(war, front, null, news);
            Armies.Refresh();
            if (practice || Desk == null) return;
            Tidings latest = null;
            Desk.Visit = Visit;
            Desk.Trace = unit => Armies.Trace(unit);
            Desk.Passed = () => (latest = Cities.Pass()).Field;
            Desk.Turned = () =>
            {
                ShowNews(war, front, null, latest);
                latest = null;
            };
            Desk.Ended = end =>
            {
                ShowNews(war, front, end, latest);
                latest = null;
            };
        }

        /// <summary>그 싸움터로 간다. 이미 전장이 펼쳐져 있으면 그리로 날아가고, 아니면 장면을 다시 연다.</summary>
        internal void Visit(Front front)
        {
            if (Atlas.Fighting && _watch == front.PlaceId && Battles.Chosen == null)
            {
                Atlas.ToField(rig.Home);
                return;
            }
            _watch = front.PlaceId;
            Open();
        }

        private static string NameOf(Campaign war, string factionId) => war.Map.Factions.First(f => f.Id == factionId).Name;

        /// <summary>끝난 싸움과 새로 벌어진 싸움을 창 하나에 모아 알린다 (규칙서 RL-440, RL-441, RL-449, RL-456, RL-459).</summary>
        /// <param name="watched">전장을 펼친 싸움. 없으면 null</param>
        /// <param name="over">보고 있던 싸움이 내 차례나 상대의 차례에 끝났으면 그 결과, 아니면 null</param>
        /// <param name="news">열흘 사이에 일어난 일. 열흘이 가기 전에 끝났으면 null</param>
        private void ShowNews(Campaign war, Front watched, Aftermath over, Tidings news)
        {
            List<Aftermath> ends = (news?.Ended ?? new List<Aftermath>()).Where(e => e != over).ToList();
            if (over != null) ends.Insert(0, over);
            List<Front> opened = news?.Opened ?? new List<Front>();
            if (ends.Count + opened.Count == 0) return;
            var lines = new List<string>();
            foreach (Aftermath end in ends) lines.AddRange(Outcome(war, end));
            foreach (Front front in opened) lines.Add(Opening(war, front));
            if (war.Ending != Ending.None)
            {
                bool fallen = war.Ending == Ending.Fallen;
                lines.Add(fallen ? "도시를 모두 잃었습니다. 장수들은 뿔뿔이 흩어졌습니다." : $"{war.Turn}턴 만에 천하의 도시를 모두 차지했습니다!");
                Hud.ShowEnd(fallen ? "멸망" : "천하 통일", string.Join("\n", lines), new Choice { Text = "처음부터 다시", Strong = true, Do = Again }, new Choice { Text = "천하 둘러보기", Do = () =>
                {
                    (_watch, _visit) = (null, null);
                    Open();
                } });
                return;
            }
            Aftermath taken = ends.FirstOrDefault(e => e.Taken && e.WinnerId == war.PlayerId);
            var choices = opened.Select(f => new Choice { Text = f.Place.Name + " 전장으로", Strong = true, Do = () => Visit(f) }).ToList();
            if (taken != null)
                choices.Add(new Choice { Text = taken.City != null ? $"{taken.Place.Name} 다스리기" : $"{taken.Place.Name} 보기", Strong = true, Do = () =>
                {
                    (_watch, _visit) = (null, taken.PlaceId);
                    Open();
                } });
            // 보던 싸움이 끝났거나 내 땅이 드나들었으면 장면을 다시 세워야 한다.
            if (watched != null && !war.Fronts.Contains(watched)) choices.Add(new Choice { Text = "나라로 돌아가기", Strong = choices.Count == 0, Do = () =>
            {
                (_watch, _visit) = (null, null);
                Open();
            } });
            else choices.Add(new Choice { Text = opened.Count > 0 ? "나중에" : "계속하기", Strong = choices.Count == 0, Do = ends.Any(e => e.Taken) ? Open : () => { } });
            Hud.ShowEnd(ends.Count + opened.Count > 1 ? "싸움터 소식" : opened.Count > 0 ? $"{opened[0].Place.Name} 싸움" : Title(war, ends[0]), string.Join("\n", lines), choices.ToArray());
        }

        private static string Title(Campaign war, Aftermath end) =>
            end.WinnerId == war.PlayerId ? end.Taken ? $"{end.Place.Name} 점령" : "승리" : end.Taken ? $"{end.Place.Name} 함락" : "패배";

        /// <summary>새로 벌어진 싸움을 알리는 말</summary>
        private static string Opening(Campaign war, Front front)
        {
            List<KnownUnit> units = front.Battle.ViewFor(war.PlayerId).Units.ToList();
            string place = front.Place.Name;
            if (front.AttackerId == war.PlayerId)
                return $"우리 부대가 {place}에 닿아 싸움이 벌어졌습니다. " + (units.Any(u => u.Own == null) ? "적이 성 밖으로 나와 맞섭니다." : "적은 성벽 안에서 지킵니다.");
            KnownUnit foe = units.First(u => u.Own == null);
            List<string> mine = units.Where(u => u.Own != null).Select(u => u.Commander.Name).ToList();
            string text = $"{NameOf(war, front.AttackerId)}군 {foe.Commander.Name} 부대 {foe.Troops:N0}명이 {place}에 쳐들어왔습니다! ";
            return text + (mine.Count > 0 ? $"{Korean.Subject(string.Join(", ", mine))} 성 밖으로 나가 맞섭니다." : "내보낼 부대가 없어 성벽과 수비병으로 지킵니다.");
        }

        private IEnumerable<string> Outcome(Campaign war, Aftermath end)
        {
            string name = end.Place.Name;
            bool won = end.WinnerId == war.PlayerId;
            Hud.Log(won ? end.Taken ? $"{Korean.Object(name)} 차지했습니다!" : $"{Korean.Object(name)} 지켰습니다." : end.Taken ? $"{Korean.Object(name)} 잃었습니다." : $"{name} 싸움에서 졌습니다.", won ? Hud.Gold : Hud.Red);
            if (!won && end.Taken) yield return $"{NameOf(war, end.WinnerId)}군에게 {Korean.Object(name)} 빼앗겼습니다." + (war.Ending == Ending.Fallen ? "" : end.Place is WorldCity ? " 그곳에 있던 장수들은 가까운 우리 도시로 물러납니다." : " 머물던 부대는 가까운 우리 도시로 물러납니다.");
            else if (!won) yield return $"{Korean.Object(name)} 빼앗지 못했습니다." + (war.Ending == Ending.Fallen ? "" : " 장수들은 가까운 우리 도시로 돌아갑니다.");
            else if (!end.Taken) yield return $"쳐들어온 {NameOf(war, end.AttackerId)}군을 물리치고 {Korean.Object(name)} 지켜 냈습니다." + (end.Entered == 0 ? "" : end.Place is WorldCity ? " 나가 싸우던 부대는 성으로 돌아왔습니다." : " 부대는 그곳에 머뭅니다.");
            else if (end.City != null)
            {
                yield return $"{Korean.Object(name)} 빼앗아 시설 {end.City.Sites.Count(s => s.Facility != null)}곳과 금 {end.City.Gold:N0}, 병량 {end.City.Food:N0}을 이어받았습니다.";
                yield return $"이제 성에는 병사 {end.City.Troops:N0}명이 있습니다. 싸움에 시달려 치안은 {end.City.Order}입니다.";
            }
            else yield return $"{Korean.Object(name)} 빼앗아 이제 우리 부대가 지나다닙니다. 부대는 그곳에 머물며 다음 명령을 기다립니다.";
            if (end.FallenId != null && end.FallenId != war.PlayerId) yield return $"도시를 모두 잃은 {Korean.Subject(NameOf(war, end.FallenId) + "군")} 흩어졌습니다!";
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
            _visit = _watch = null;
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
                if (Muster.Open) Muster.Tap(Atlas.PlaceAt(panel, ground));
                else if (Armies.Aiming) Armies.Aim(Atlas.PlaceAt(panel, ground));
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
