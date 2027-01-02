using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>
    /// 전국 지도에서 내 도시를 다스리는 곳 (RQ-36, DC-44). 도시나 성 밖의 땅을 누르면 카드에서 시설을 짓고 일을 맡긴다.
    /// 미리 보여 주는 값은 모두 Nation이 실제로 쓰는 것과 같은 계산에서 얻는다 (규칙서 RL-515).
    /// </summary>
    public sealed class CityDesk
    {
        /// <summary>이보다 멀면 땅을 고르지 않고 도시만 고른다.</summary>
        private const float Near = 1500;
        /// <summary>도시를 다스릴 때 보는 거리</summary>
        internal const float Visit = 540;
        /// <summary>땅의 이름표가 보이는 거리</summary>
        private const float TagsUntil = 1000;

        /// <summary>땅 위의 짧은 이름표. 시설의 이름, 남은 턴, 이어짐을 적는다.</summary>
        private sealed class Tag
        {
            public VisualElement Box;
            public Vector3 At;
            public string City;
            public int Plot;
        }

        private readonly Campaign _war;
        private readonly Nation _nation;
        private readonly Hud _hud;
        private readonly Atlas _atlas;
        private readonly CameraRig _rig;
        private readonly Continent _land;
        /// <summary>벌어진 전투. 없으면 null</summary>
        private readonly CommandDesk _battle;
        /// <summary>보고 있는 싸움터. 연습이거나 전국 지도만 세웠으면 null</summary>
        private readonly Front _watched;
        /// <summary>나라와 따로 연습하는 중인지 (규칙서 RL-118)</summary>
        private readonly bool _practice;
        private readonly Action _leave, _again;
        private readonly Dictionary<string, Estate> _estates;
        private readonly Pane _card;
        private readonly VisualElement _turn, _rows, _modes;
        private readonly Button _go;
        private readonly List<Tag> _tags = new List<Tag>();

        private string _city;
        private int? _plot, _hover;
        private string _hoverCity;
        /// <summary>고른 시설이나 일</summary>
        private string _facility, _job;
        private readonly List<string> _hands = new List<string>();
        /// <summary>장수를 자동으로 고르는 중인지 (규칙서 RL-517). 직접 고르면 꺼진다.</summary>
        private bool _auto = true;
        /// <summary>자동으로 고른 까닭</summary>
        private string _why;
        /// <summary>맡길 장수를 모두 펼쳐 보이는지. 접으면 이 도시의 알맞은 장수 몇 명만 보인다.</summary>
        private bool _everyone;
        /// <summary>카드가 놓인 뒤 고른 땅이 가렸는지 살필 때까지 남은 화면 수</summary>
        private int _look;
        /// <summary>새로 누른 것이라 접힌 창을 편다.</summary>
        private bool _fresh;
        /// <summary>허물거나 그만두기를 한 번 눌러 다시 묻는 중인지</summary>
        private bool _sure;

        /// <summary>그 도시에서 부대를 꾸리는 창을 연다.</summary>
        internal Action<string> Muster = city => { };
        /// <summary>싸움을 보지 않고 열흘을 보냈을 때, 그사이의 일을 모두 보인 뒤에 부른다.</summary>
        internal Action<Tidings> Went = news => { };
        /// <summary>그 싸움터로 간다.</summary>
        internal Action<Front> ToField = front => { };
        /// <summary>열흘이 갔을 때 부른다.</summary>
        internal Action Passed = () => { };
        /// <summary>다른 창을 닫아야 할 때 부른다.</summary>
        internal Action Opening = () => { };
        /// <summary>길 위의 부대를 보여 준다.</summary>
        internal Action<string> Follow = army => { };
        /// <summary>다가오는 남의 부대를 보여 준다.</summary>
        internal Action<string> Spot = army => { };
        /// <summary>처음부터 다시 하기를 한 번 눌러 다시 묻는 중인지</summary>
        private bool _restart;

        private bool Busy => _battle != null && _battle.Busy;
        /// <summary>[진행]이 있는 칸</summary>
        internal VisualElement Turn => _turn;

        public Nation Nation => _nation;

        /// <param name="battle">벌어진 전투나 연습 전투. 없으면 null</param>
        /// <param name="leave">연습을 그만두고 하던 판으로 돌아간다.</param>
        /// <param name="again">천하를 처음부터 다시 시작한다.</param>
        public CityDesk(Campaign war, Hud hud, Atlas atlas, CameraRig rig, Continent land, CommandDesk battle, Front watched, bool practice, Art art, Transform parent, Action leave, Action again)
        {
            _war = war;
            _nation = war.Mine;
            _practice = practice;
            _watched = watched;
            _leave = leave;
            _again = again;
            _hud = hud;
            _atlas = atlas;
            _rig = rig;
            _land = land;
            _battle = battle;
            _estates = _nation.Cities.ToDictionary(c => c.Id, c => new Estate(c, land, art, parent));
            _card = new Pane(hud, hud.CardSpot, atlas.List);
            _turn = Hud.Box(hud.Root, null, null, 16, 16);
            _turn.style.width = 300;
            hud.CardSpot.Keep = _turn;
            _turn.RegisterCallback<GeometryChangedEvent>(_ => _card.Place());
            _turn.style.backgroundColor = Hud.Thick;
            Hud.Pad(_turn, 12, 10);
            _rows = new VisualElement();
            _modes = new VisualElement();
            _turn.Add(_rows);
            _turn.Add(_modes);
            VisualElement buttons = Hud.Row(_turn);
            buttons.style.marginTop = 8;
            _go = Hud.Press(buttons, new Choice { Text = "진행", Strong = true, Do = Go });
            _go.style.flexGrow = 1;
            _go.style.fontSize = 17;
            _go.style.height = 38;
            if (battle != null)
            {
                Button back = Hud.Press(buttons, new Choice { Text = "전장으로 (M)", Do = atlas.Toggle });
                back.style.height = 38;
                back.style.marginRight = 0;
            }
            else _go.style.marginRight = 0;
            atlas.Own = Cities;
            Refresh();
        }

        /// <summary>시설이 땅에 서 있는 내 도시. 막 빼앗은 도시는 장면을 다시 열 때 선다.</summary>
        private IEnumerable<NationCity> Built => _nation.Cities.Where(c => _estates.ContainsKey(c.Id));

        private NationCity City => _city == null ? null : _nation.City(_city);

        /// <summary>그 도시의 땅이 장면에서 있는 자리. 시험과 화면 찍기에 쓴다.</summary>
        public Vector3 Find(string city, int plot) => _estates[_nation.Cities.First(c => c.Name == city).Id].At(plot);

        // ── 고르기 ─────────────────────────────

        /// <summary>내 도시나 그 땅을 눌렀으면 카드를 열고 참을 돌려준다.</summary>
        public bool Tap(Vector2 panel, Vector3? ground)
        {
            Tag tag = _tags.LastOrDefault(t => t.Plot >= 0 && t.Box.resolvedStyle.display != DisplayStyle.None && t.Box.worldBound.Contains(panel));
            if (tag != null) return Pick(tag.City, tag.Plot);
            WorldCity named = _atlas.CityAt(panel);
            if (named != null) return _nation.City(named.Id) != null && Pick(named.Id, null, true);
            (NationCity city, int? plot) = Under(ground);
            if (city != null) return Pick(city.Id, plot);
            WorldCity far = _atlas.CityAt(panel, ground);
            return far != null && _nation.City(far.Id) != null && Pick(far.Id, null, true);
        }

        /// <summary>그 땅이 내 도시의 것이면 도시와 땅의 번호</summary>
        private (NationCity, int?) Under(Vector3? ground)
        {
            if (!ground.HasValue || _rig.Distance > Near) return default;
            WorldPoint p = _land.ToMap(ground.Value);
            foreach (NationCity city in Built)
            {
                Plot plot = city.Land.At(p);
                if (plot != null) return (city, plot.Index);
                if (p.DistanceTo(city.Place.At) < 75) return (city, null);
            }
            return default;
        }

        private bool Pick(string city, int? plot, bool fly = false)
        {
            bool again = !fly && _city == city && _plot == plot;
            Opening();
            Forget();
            _city = again ? null : city;
            _plot = again ? null : plot;
            if (fly && (_rig.Distance > 900 || !Seen(city))) _rig.Fly(ViewOf(city), 0, Visit);
            Start();
            _fresh = true;
            Refresh();
            return true;
        }

        private bool Seen(string city) => Vector3.Distance(_rig.Goal.Focus, _land.Place(_nation.City(city).Place.At)) < 200;

        private void Forget()
        {
            _facility = _job = null;
            _sure = false;
            _auto = true;
            _everyone = false;
            _why = null;
            _hands.Clear();
        }

        /// <summary>고를 것이 하나뿐이면 미리 골라 둔다.</summary>
        private void Start()
        {
            if (City == null) return;
            if (!_plot.HasValue) _job = "patrol";
            else if (City.Sites[_plot.Value] is Site site && site.Built)
            {
                List<Job> jobs = _nation.JobsOf(site.Facility).ToList();
                if (jobs.Count == 1) _job = jobs[0].Id;
            }
            Suggest();
        }

        /// <summary>고른 시설이나 일, 이 땅의 멈춘 공사나 키우기를 맡을 장수를 자동으로 고른다. 직접 고른 장수는 건드리지 않는다.</summary>
        private void Suggest()
        {
            if (!_auto) return;
            _hands.Clear();
            _why = null;
            Site site = _plot.HasValue ? City.Sites[_plot.Value] : null;
            Advice advice = _job != null ? _nation.AdviseJob(_city, _job) : _facility != null ? _nation.AdviseBuild(_city, _plot.Value, _facility)
                : site?.Halt != null ? _nation.AdviseResume(_city, _plot.Value) : site != null && _nation.Ungrowable(City, site) == null ? _nation.AdviseGrow(_city, _plot.Value) : null;
            if (advice == null) return;
            _hands.AddRange(advice.OfficerIds);
            _why = advice.Reason;
        }

        /// <summary>자동으로 고른 까닭을 적는 줄</summary>
        private IEnumerable<string> Why => _auto && _why != null ? new[] { "자동: " + _why } : new string[0];

        private Job JobNow => _job == null ? null : _nation.Rules.Jobs.First(j => j.Id == _job);

        public bool Cancel()
        {
            if (_city == null) return false;
            Close();
            return true;
        }

        public void Close()
        {
            if (_city == null) return;
            _city = null;
            _plot = null;
            Forget();
            Refresh();
        }

        /// <summary>그 도시로 가서 카드를 연다.</summary>
        /// <param name="now">날아가지 않고 바로 그곳을 본다.</param>
        public void GoTo(string city, bool now = false)
        {
            Pick(city, null, true);
            if (now) _rig.Look(ViewOf(city), 0, Visit, true);
        }

        /// <summary>도시를 다스릴 때 보는 자리. 아래쪽 땅이 카드에 덜 가리게 성을 조금 위에 둔다.</summary>
        private Vector3 ViewOf(string city) => _land.Place(_nation.City(city).Place.At) + Vector3.back * 26;

        // ── 열흘 ─────────────────────────────

        /// <summary>[진행]. 싸우는 중이면 전투의 차례를 넘기고, 아니면 열흘을 보낸다.</summary>
        public void Go()
        {
            if (Busy || Lost) return;
            if (_battle != null) _battle.EndTurn();
            else Went(Pass());
        }

        /// <summary>도시를 모두 잃어 더 진행할 것이 없는지 (규칙서 RL-459)</summary>
        private bool Lost => !_practice && _war.Ending == Ending.Fallen;

        /// <summary>열흘이 간다. 전투가 한 턴 지날 때도 함께 부른다.</summary>
        public Tidings Pass()
        {
            Tidings news = _war.Pass(_watched);
            IReadOnlyList<CivicEvent> events = news.Civics;
            void Together(CivicEventKind kind, string what)
            {
                List<CivicEvent> all = events.Where(e => e.Kind == kind).ToList();
                if (all.Count > 0) _hud.Log($"{what} {all.Sum(e => e.Amount):N0} ({string.Join(", ", all.Select(e => $"{_nation.City(e.CityId).Name} {e.Amount:N0}"))})", Hud.Gold);
            }
            Together(CivicEventKind.Pay, "달이 바뀌어 들어온 금");
            Together(CivicEventKind.Harvest, "거두어들인 병량");
            foreach (CivicEvent e in events.Where(e => e.Kind != CivicEventKind.Pay && e.Kind != CivicEventKind.Harvest))
            {
                bool bad = e.Kind == CivicEventKind.Bandits || e.Kind == CivicEventKind.Hunger;
                _hud.Log(e.Text, bad ? Hud.Red : Hud.Green);
                if (_atlas.Wide) _hud.Notice(e.Text);
            }
            foreach (string text in news.Marches)
            {
                _hud.Log(text, Hud.Blue);
                if (_atlas.Wide) _hud.Notice(text);
            }
            foreach (Sighting seen in news.Sighted)
            {
                string who = $"{NameOf(seen.FactionId)}군 {seen.Leader.Name} 부대 약 {seen.Troops:N0}명이";
                _hud.Log(seen.Goal == null ? who + " 가까이 지나갑니다." : $"{who} {Korean.Toward(seen.Goal.Name)} 쳐들어오고 있습니다! {seen.Turns}턴 뒤 닿습니다.", seen.Goal == null ? Hud.Dim : Hud.Red);
            }
            if (news.Sighted.Where(s => s.Goal != null).OrderBy(s => s.Turns).FirstOrDefault() is Sighting near)
                _hud.Notice($"{Korean.Toward(near.Goal.Name)} {NameOf(near.FactionId)}군이 쳐들어오고 있습니다! {near.Turns}턴 뒤 닿습니다.");
            foreach (Aftermath rumor in news.Rumors)
            {
                if (rumor.Taken) _hud.Log($"소문: {NameOf(rumor.WinnerId)}군이 {NameOf(rumor.DefenderId)}군의 {Korean.Object(rumor.Place.Name)} 빼앗았습니다.", Hud.Dim);
                if (rumor.FallenId != null) _hud.Log($"소문: 도시를 모두 잃은 {NameOf(rumor.FallenId)}군이 흩어졌습니다.", Hud.Gold);
            }
            foreach (Skirmish s in news.Skirmishes.Where(s => s.OwnLost != 0 || s.FoeLost != 0 || s.DefenseLost != 0))
            {
                string Lost(int lost) => lost > 0 ? $"(−{lost:N0})" : lost < 0 ? $"(+{-lost:N0})" : "";
                _hud.Log($"{s.Front.Place.Name} 싸움: 우리 {s.Own:N0}{Lost(s.OwnLost)}, 적 {s.Foe:N0}{Lost(s.FoeLost)}, 성벽 {s.Defense:N0}{Lost(s.DefenseLost)}", Hud.Dim);
            }
            if (news.Rumors.Any(r => r.Taken)) _atlas.Recolor();
            else _atlas.ShowWars();
            _sure = _restart = false;
            _hands.RemoveAll(id => _nation.Stewards.FirstOrDefault(s => s.Officer.Id == id)?.Task != null || _nation.Stewards.All(s => s.Officer.Id != id));
            if (_hands.Count == 0) _auto = true;
            if (City != null) Suggest();
            Refresh();
            Passed();
            return news;
        }

        private string NameOf(string factionId) => _war.Map.Factions.First(f => f.Id == factionId).Name;

        /// <summary>부대가 드나들어 도시의 장수와 병사가 바뀌었다.</summary>
        internal void Renew()
        {
            Forget();
            Start();
            Refresh();
        }

        private void Do(string error)
        {
            if (error != null) _hud.Notice(error);
            Forget();
            Start();
            Refresh();
        }

        // ── 보여 주기 ─────────────────────────────

        private void Refresh()
        {
            foreach (Estate estate in _estates.Values) estate.Refresh();
            _card.Show(City == null ? null : !_plot.HasValue ? CityCard(City) : City.Sites[_plot.Value] is Site site && site.Facility == null ? EmptyCard(City, site) : SiteCard(City, City.Sites[_plot.Value]), _fresh);
            _fresh = false;
            _atlas.ShowList();
            ShowTags();
            ShowTurn();
            Light();
            _look = 3;
        }

        private static string Names(IEnumerable<Steward> hands) => string.Join(", ", hands.Select(h => h.Officer.Name));

        private string What(Undertaking task)
        {
            string what = task.Job?.Name ?? What(_nation.City(task.CityId).Sites[task.Plot.Value]);
            return task.Travel > 0 ? what + " (가는 중)" : what;
        }

        /// <summary>그 땅에서 하는 공사. 다 지은 시설이면 키우는 것이다.</summary>
        private static string What(Site site) => site.Facility.Name + (site.Built ? " 키우기" : " 짓기");

        private IEnumerable<Entry> Cities() => _nation.Cities.Select(c =>
        {
            int idle = _nation.Stewards.Count(s => s.CityId == c.Id && s.Task == null);
            return new Entry
            {
                Name = c.Name, Text = $"금 {c.Gold:N0} · 병사 {c.Troops:N0}", Accent = Hud.Gold, Chosen = c.Id == _city, Tag = idle > 0 ? $"장수 {idle} 쉼" : null, TagColor = Hud.Green,
                Done = idle == 0 && c.Id != _city, Do = () => Pick(c.Id, null, true),
            };
        });

        private void ShowTurn()
        {
            _rows.Clear();
            _modes.Clear();
            var rows = _war.Sightings.Where(s => s.Goal != null).OrderBy(s => s.Turns).Select(s => (NameOf(s.FactionId) + "군", $"{s.Leader.Name}, {Korean.Toward(s.Goal.Name)} 쳐들어옴 · {s.Turns}턴", Hud.Red, (Action)(() => Spot(s.ArmyId)))).ToList();
            rows.AddRange(_nation.Tasks.Select(t => (t.Hands[0].Officer.Name + (t.Hands.Count > 1 ? $" 외 {t.Hands.Count - 1}" : ""),
                $"{_nation.City(t.CityId).Name} {What(t)} · {t.TurnsLeft}턴", Hud.Green, (Action)(() => Pick(t.CityId, t.Plot, true)))));
            foreach (NationCity city in _nation.Cities)
                rows.AddRange(city.Sites.Where(s => s.Halt != null).Select(s => ("멈춘 공사", $"{city.Name} {What(s)}", Hud.Red, (Action)(() => Pick(city.Id, s.Plot.Index, true)))));
            rows.AddRange(_war.Armies.Select(a => (a.Officers[0].Name, a.Camped ? $"{_war.Map.Place(a.GoalId).Name}에 머묾 · 병량 {_war.FoodLasts(a)}턴"
                : $"{Korean.Toward(_war.Map.Place(a.GoalId).Name)} {(a.Returning ? "돌아옴" : "행군")} · {a.TurnsLeft}턴", Hud.Blue, (Action)(() => Follow(a.Id)))));
            List<Steward> idle = _nation.Stewards.Where(s => s.Task == null).ToList();
            if (idle.Count > 0) rows.Add(("쉬는 중", Names(idle), Hud.Gold, () => Pick(idle[0].CityId, null, true)));
            Hud.Rows(_rows, $"나라 살림 · {Words.Of(_nation.Date)}", rows);
            if (Lost) Hud.AddRow(_modes, "도시를 모두 잃었습니다. 지도를 둘러보거나 처음부터 다시 할 수 있습니다.", new List<Choice>());
            if (_practice) Hud.AddRow(_modes, "연습 전투 중입니다. 나라의 시간은 멈춰 있고, 진행하면 연습만 한 턴 갑니다.", new List<Choice> { new Choice { Text = "하던 판으로 돌아가기", Do = _leave } });
            List<Front> others = _practice ? new List<Front>() : _war.Fronts.Where(f => f != _watched).ToList();
            if (others.Count > 0)
                Hud.AddRow(_modes, "진행하면 이 싸움터들도 한 턴씩 싸웁니다. 보지 않으면 장수들이 알아서 합니다.", others.Select(f => new Choice { Text = f.Place.Name + " 전장으로", Do = () => ToField(f) }).ToList());
            if (_battle != null) Hud.AddRow(_modes, _practice ? "공격받으면 대응은" : "진행하면 전투도 열흘이 갑니다. 공격받으면 대응은", ModesHere());
            else _hud.ShowDate(Words.Of(_nation.Date), "");
            if (_practice) return;
            void Ask(bool sure)
            {
                _restart = sure;
                ShowTurn();
            }
            if (!_restart) Hud.AddRow(_modes, null, new List<Choice> { new Choice { Text = "처음부터 다시", Do = () => Ask(true) } });
            else
                Hud.AddRow(_modes, "지금까지 한 것이 모두 사라집니다.", new List<Choice>
                {
                    new Choice { Text = "정말 처음부터", Strong = true, Do = _again }, new Choice { Text = "그대로 하기", Do = () => Ask(false) },
                });
        }

        private List<Choice> ModesHere()
        {
            List<Choice> modes = _battle.Modes();
            foreach (Choice mode in modes)
            {
                Action act = mode.Do;
                mode.Do = () =>
                {
                    act();
                    ShowTurn();
                };
            }
            return modes;
        }

        private Entry Hand(Steward steward, Talent talent, bool many) => new Entry
        {
            Face = Art.Portrait(steward.Officer.PortraitKey), Name = steward.Officer.Name, Accent = Hud.Gold, Chosen = _hands.Contains(steward.Officer.Id),
            Text = $"{Words.Of(talent)} {Civics.Of(talent, steward.Officer.Stats)}" + (steward.CityId == _city ? "" : $" · {_nation.City(steward.CityId).Name}에서 옴"), Do = () =>
            {
                string id = steward.Officer.Id;
                bool had = _hands.Remove(id);
                if (!many) _hands.Clear();
                if (!had) _hands.Add(id);
                _auto = false;
                Refresh();
            },
        };

        /// <summary>맡길 장수를 고르는 목록. 그 도시에 있는 장수와 알맞은 장수가 앞에 온다.</summary>
        private (string, List<Entry>) Hands(Talent talent, bool many, string who = "맡길 장수")
        {
            List<Steward> idle = _nation.Stewards.Where(s => s.Task == null).OrderByDescending(s => s.CityId == _city).ThenByDescending(s => Civics.Of(talent, s.Officer.Stats)).ToList();
            if (idle.Count == 0) return ("맡길 장수가 없습니다. 모두 일하고 있습니다.", new List<Entry>());
            var auto = new Entry
            {
                Name = "자동", Text = "도시 상황에 맞춰 고름", Accent = Hud.Green, Chosen = _auto, Do = () =>
                {
                    _auto = true;
                    Suggest();
                    Refresh();
                },
            };
            // 장수가 많으면 알맞은 몇 명만 먼저 보인다. 고른 장수는 늘 보인다.
            const int Few = 6;
            int near = Mathf.Min(Few, Mathf.Max(idle.Count(s => s.CityId == _city), 3));
            List<Steward> shown = _everyone || idle.Count <= Few ? idle : idle.Where((s, i) => i < near || _hands.Contains(s.Officer.Id)).ToList();
            List<Entry> entries = shown.Select(s => Hand(s, talent, many)).Prepend(auto).ToList();
            if (shown.Count < idle.Count)
                entries.Add(new Entry { Name = "더 보기", Text = $"다른 장수 {idle.Count - shown.Count}명", Accent = Hud.Dim, Do = () =>
                {
                    _everyone = true;
                    Refresh();
                } });
            return (many ? $"{who} ({_nation.Rules.MostHands}명까지)" : who, entries);
        }

        private Card CityCard(NationCity city)
        {
            Ledger ledger = _nation.LedgerOf(city);
            CivicPlan plan = _nation.PlanJob(city.Id, null, _job, _hands.FirstOrDefault());
            Undertaking patrol = _nation.TaskAt(city.Id, null);
            bool anyone = _nation.Stewards.Any(s => s.CityId == city.Id && s.Task == null);
            Front siege = _war.FrontAt(city.Id);
            (string, List<Choice>) muster = (siege != null ? "성 밖으로 나가 싸우거나 다른 도시로 가려면" : "싸우러 가거나 다른 도시로 옮기려면", new List<Choice>
            {
                new Choice { Text = "부대 꾸리기", Strong = true, Blocked = anyone ? null : "쉬는 장수가 없습니다.", Do = () => Muster(city.Id) },
            });
            var card = new Card
            {
                Title = city.Name, Accent = Hud.Gold,
                Powers = { ("금", city.Gold.ToString("N0")), ("병량", city.Food.ToString("N0")), ("병사", city.Troops.ToString("N0")), ("치안", city.Order.ToString()) },
                Lines =
                {
                    $"금은 달마다 +{ledger.MonthlyGold:N0} ({ledger.TurnsToPay}턴 뒤),  병량은 석 달마다 +{ledger.Harvest:N0} ({ledger.TurnsToHarvest}턴 뒤)",
                    $"병사가 열흘마다 병량 {Korean.Object(ledger.Eaten.ToString("N0"))} 먹습니다." + (ledger.Lasts ? "" : " 추수 전에 병량이 떨어집니다!"),
                    string.Join("   ", new[] { Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry }.Select(b => $"{Words.Arms(b)} {city.Weapons[b]:N0}")
                        .Concat(new[] { Branch.Ram, Branch.Belfry }.Where(b => city.Weapons[b] > 0).Select(b => $"{Words.Of(b)} {city.Weapons[b]}대"))),
                    $"병사의 기력 {city.Morale}   성벽 {city.Defense:N0}" + (city.Defense < city.MaxDefense ? $" / {city.MaxDefense:N0} (조금씩 고쳐집니다)" : ""),
                },
            };
            if (siege != null)
            {
                card.Lines.Insert(0, $"{NameOf(siege.AttackerId)}군에 에워싸여 있습니다. 성 안의 병사 {city.Troops:N0}명이 성벽을 지킵니다.");
                if (siege != _watched) muster.Item2.Insert(0, new Choice { Text = "전장으로", Strong = true, Do = () => ToField(siege) });
            }
            List<Steward> here = _nation.Stewards.Where(s => s.CityId == city.Id || s.Task?.CityId == city.Id).ToList();
            // 많으면 이름만 적어 카드가 화면을 넘지 않게 한다.
            if (here.Count > 4)
            {
                if (here.Any(s => s.Task == null)) card.Lines.Add("쉬는 장수: " + Names(here.Where(s => s.Task == null)));
                if (here.Any(s => s.Task != null)) card.Lines.Add("일하는 장수: " + string.Join(", ", here.Where(s => s.Task != null).Select(s => $"{s.Officer.Name}({What(s.Task)} {s.Task.TurnsLeft}턴)")));
            }
            else foreach (Steward s in here)
            {
                OfficerStats o = s.Officer.Stats;
                card.Officers.Add((Art.Portrait(s.Officer.PortraitKey), s.Officer.Name,
                    $"통 {o.Lead} 무 {o.Might} 지 {o.Intel} 정 {o.Politics} 매 {o.Charm} · " + (s.Task == null ? "쉬는 중" : $"{What(s.Task)} {s.Task.TurnsLeft}턴")));
            }
            if (patrol != null)
            {
                card.Forecast.Add($"{Korean.Subject(patrol.Hands[0].Officer.Name)} 순찰하고 있습니다. 치안 +{patrol.Amount}");
                card.Rows.Add(Quit(patrol, "순찰 그만두기"));
                card.Rows.Add(muster);
                _atlas.OfferBattle(card, city.Id);
                return card;
            }
            card.Lists.Add(Hands(Talent.Might, false, "순찰 보낼 장수"));
            card.Forecast.AddRange(Why);
            if (_hands.Count > 0) card.Forecast.Add($"순찰하면 치안 {city.Order} → {city.Order + plan.Amount}. 치안이 높을수록 수입이 늘고, {_nation.Rules.BanditsBelow} 아래면 도적이 듭니다.");
            card.Forecast.AddRange(Gone(plan));
            card.Rows.Add((null, new List<Choice> { Start("순찰 보내기", plan, () => _nation.Begin(city.Id, null, _job, _hands[0])) }));
            card.Rows.Add(muster);
            _atlas.OfferBattle(card, city.Id);
            return card;
        }

        /// <summary>장수가 떠나는 도시에서 줄어드는 수입</summary>
        private static IEnumerable<string> Gone(CivicPlan plan) => plan.Left.Select(l =>
            $"특기로 수입을 늘리던 장수가 떠나 {l.City.Name}의 금이 달마다 {l.MonthlyGold:N0}, 수확이 {l.Harvest:N0} 줄어듭니다.");

        private Choice Start(string what, CivicPlan plan, Func<string> act) => new Choice
        {
            Text = plan.Turns > 0 ? plan.Gold > 0 ? $"{what} (금 {plan.Gold:N0}, {plan.Turns}턴)" : $"{what} ({plan.Turns}턴)" : what, Strong = true, Blocked = plan.Error, Do = () => Do(act()),
        };

        /// <summary>빈 땅. 시설마다 이 자리에 지으면 늘어나는 것을 견주어 고른다.</summary>
        private Card EmptyCard(NationCity city, Site site)
        {
            int at = site.Plot.Index;
            var card = new Card
            {
                Title = $"{city.Name}의 {Words.Of(site.Plot.Land)}", Accent = Hud.Green,
                Lines = { "빈 땅입니다. " + (site.Plot.Land == LandKind.Waterside ? "농장을 지으면 더 많이 거두고, 나루를 낼 수 있습니다." : site.Plot.Land == LandKind.Foothill ? "쇳돌을 캐는 광산을 지을 수 있습니다." : "넓고 평평합니다.") },
            };
            card.Lists.Add(("무엇을 지을까요", _nation.Choices(site).Select(f =>
            {
                CivicPlan p = _nation.PlanBuild(city.Id, at, f.Id, _hands);
                return new Entry
                {
                    Name = f.Name, Tag = $"금 {f.Gold:N0}", TagColor = city.Gold < f.Gold ? Hud.Red : Hud.Gold, Accent = p.Links.Count > 0 ? Hud.Green : Hud.Dim, Chosen = _facility == f.Id,
                    Text = Gain(f, p), Do = () =>
                    {
                        _facility = _facility == f.Id ? null : f.Id;
                        Suggest();
                        Refresh();
                    },
                };
            }).ToList()));
            if (_facility == null) return card;
            Facility chosen = _nation.Find(_facility);
            CivicPlan plan = _nation.PlanBuild(city.Id, at, _facility, _hands);
            Compare(card, city, plan, "지은 뒤");
            card.Forecast.Add(chosen.Summary);
            card.Forecast.AddRange(plan.Links.Select(l => Say(city, l, at, chosen)).Distinct());
            card.Forecast.AddRange(Gone(plan));
            card.Rows.Add((null, new List<Choice> { Start("짓기", plan, () => _nation.Build(city.Id, at, _facility, _hands)) }));
            return card;
        }

        /// <summary>공사를 맡길 장수와, 공사가 끝나면 달라지는 금과 수입</summary>
        private void Compare(Card card, NationCity city, CivicPlan plan, string after)
        {
            Ledger now = _nation.LedgerOf(city);
            card.Lists.Add(Hands(Talent.Politics, true));
            card.Widths = new[] { 118f, 76, 76, 76 };
            card.Table.Add(new[] { "", "지금", after, "" });
            if (plan.Gold > 0) card.Table.Add(new[] { "금", $"{city.Gold:N0}", $"{city.Gold - plan.Gold:N0}", $"−{plan.Gold:N0}" });
            if (plan.MonthlyGold != 0) card.Table.Add(new[] { "달마다 금", $"{now.MonthlyGold:N0}", $"{now.MonthlyGold + plan.MonthlyGold:N0}", $"+{plan.MonthlyGold:N0}" });
            if (plan.Harvest != 0) card.Table.Add(new[] { "추수마다 병량", $"{now.Harvest:N0}", $"{now.Harvest + plan.Harvest:N0}", $"+{plan.Harvest:N0}" });
            card.Forecast.AddRange(Why);
        }

        /// <summary>그 자리에 지으면 얻는 것을 한 줄로</summary>
        private static string Gain(Facility facility, CivicPlan plan)
        {
            var parts = new List<string>();
            if (plan.MonthlyGold > 0) parts.Add($"달마다 금 +{plan.MonthlyGold:N0}");
            if (plan.Harvest > 0) parts.Add($"추수 +{plan.Harvest:N0}");
            if (parts.Count == 0) parts.Add(facility.Id == "granary" ? "이웃한 농장이 없음" : facility.Id == "station" ? "부른 장수가 바로 일함" : facility.Id == "barracks" ? "병사를 모음" : facility.Id == "smithy" ? "창·극·노" : facility.Id == "workshop" ? "충차·정란" : facility.Id == "stable" ? "군마" : "");
            parts.AddRange(plan.Links.Select(l => l.Link.Name).Distinct());
            return string.Join(" · ", parts);
        }

        /// <summary>이어짐 하나를 말로. 이 시설이 나아지는지 이웃이 나아지는지 밝힌다.</summary>
        private static string Say(NationCity city, LinkMade made, int here, Facility facility)
        {
            string what = made.Link.Facility.Id == "farm" ? "수확이" : made.Link.Facility.Id == "market" ? "금이" : made.Link.Facility.Id == "smithy" ? "무기가" : "군마가";
            return made.Plot == here ? $"{made.Link.Name}: 이웃한 {made.Link.With.Name} 덕에 {what} {Words.Percent(made.Link.Bonus)} 늘어납니다."
                : $"{made.Link.Name}: 이웃한 {made.Link.Facility.Name}의 {what} {Words.Percent(made.Link.Bonus)} 늘어납니다.";
        }

        private Card SiteCard(NationCity city, Site site)
        {
            int at = site.Plot.Index;
            Undertaking task = _nation.TaskAt(city.Id, at);
            var card = new Card { Title = $"{city.Name}의 {site.Facility.Name}", Accent = site.Built ? Hud.Gold : Hud.Green, Lines = { $"{Words.Of(site.Plot.Land)} · {site.Facility.Summary}" } };
            if (!site.Built)
            {
                if (task != null) AtWork(card, task, "짓고", "그만 짓기");
                else
                {
                    Resume(card, city, site, "이어서 짓기", "지은 뒤");
                    card.Rows.Add(Undo("허물기", "쓴 금은 돌아오지 않습니다.", () => _nation.Demolish(city.Id, at)));
                }
                return card;
            }
            (int gold, int harvest) = _nation.Worth(city.Id, at);
            if (gold > 0) card.Lines.Add($"도시의 금 수입 가운데 {Korean.Object(gold.ToString("N0"))} 보탭니다.");
            if (harvest > 0) card.Lines.Add($"도시의 수확 가운데 {Korean.Object(harvest.ToString("N0"))} 보탭니다.");
            foreach (string line in _nation.LinksAt(city, site).Select(l => Say(city, l, at, site.Facility)).Distinct()) card.Lines.Add("→ " + line);
            List<Job> jobs = _nation.JobsOf(site.Facility).ToList();
            if (task?.Into != null)
            {
                AtWork(card, task, $"{Korean.Toward(task.Into.Name)} 키우고", "그만 키우기");
                return card;
            }
            if (task != null)
            {
                card.Forecast.Add($"{Korean.Subject(task.Hands[0].Officer.Name)} {Korean.Object(task.Job.Name)} 맡았습니다. {task.TurnsLeft}턴 뒤 {Words.Of(task.Job.Yield)} +{task.Amount:N0}");
                card.Rows.Add(Quit(task, "그만두기"));
                return card;
            }
            if (site.Halt != null) Resume(card, city, site, "이어서 키우기", "키운 뒤");
            else if (site.Facility.Grown != null) Grow(card, city, site);
            if (jobs.Count > 1)
                card.Lists.Add(("무엇을 시킬까요", jobs.Select(j => new Entry
                {
                    Name = j.Name, Tag = $"금 {j.Gold:N0}", TagColor = city.Gold < j.Gold ? Hud.Red : Hud.Gold, Accent = Hud.Dim, Chosen = _job == j.Id, Text = $"{j.Turns}턴 · 지금 {Held(city, j.Yield):N0}", Do = () =>
                    {
                        _job = _job == j.Id ? null : j.Id;
                        Suggest();
                        Refresh();
                    },
                }).ToList()));
            if (_job != null)
            {
                Job job = JobNow;
                CivicPlan plan = _nation.PlanJob(city.Id, at, _job, _hands.FirstOrDefault());
                card.Lists.Add(Hands(job.Talent, false));
                card.Forecast.AddRange(Why);
                if (_hands.Count > 0)
                    card.Forecast.Add($"{Words.Of(job.Yield)} {Held(city, job.Yield):N0} → {Held(city, job.Yield) + plan.Amount:N0} (+{plan.Amount:N0})" + (plan.OrderLoss > 0 ? $",  치안 {city.Order} → {Mathf.Max(0, city.Order - plan.OrderLoss)}" : "")
                        + (job.Yield == Yield.Troops && _nation.MoraleWith(city, plan.Amount) < city.Morale ? $",  병사의 기력 {city.Morale} → {_nation.MoraleWith(city, plan.Amount)}" : ""));
                card.Forecast.AddRange(Gone(plan));
                card.Rows.Add((null, new List<Choice> { Start(job.Name, plan, () => _nation.Begin(city.Id, at, _job, _hands[0])) }));
            }
            card.Rows.Add(Undo("허물기", "쓴 금은 돌아오지 않습니다." + (harvest > 0 ? $" 수확이 {harvest:N0} 줄어듭니다." : "") + (gold > 0 ? $" 금 수입이 {gold:N0} 줄어듭니다." : ""), () => _nation.Demolish(city.Id, at)));
            return card;
        }

        /// <summary>그 자리에서 더 크게 키우기 (규칙서 RL-518). 조건이 모자라면 무엇이 모자란지만 보인다.</summary>
        private void Grow(Card card, NationCity city, Site site)
        {
            int at = site.Plot.Index;
            Facility grown = site.Facility.Grown;
            string what = $"{Korean.Toward(grown.Name)} 키우기";
            CivicPlan plan = _nation.PlanGrow(city.Id, at, _hands);
            if (_nation.Ungrowable(city, site) == null)
            {
                Compare(card, city, plan, "키운 뒤");
                card.Forecast.Add("키우는 동안에도 수입은 그대로 들어옵니다.");
                card.Forecast.AddRange(Gone(plan));
                card.Rows.Add((null, new List<Choice> { Start(what, plan, () => _nation.Grow(city.Id, at, _hands)) }));
                return;
            }
            string Need(bool met, string need) => (met ? "○ " : "× ") + need;
            card.Forecast.Add($"{Korean.Toward(grown.Name)} 키우면 두 배를 거둡니다. 금 {Korean.Subject(grown.Gold.ToString("N0"))} 들고, 아래가 모두 갖춰져야 합니다.");
            card.Forecast.Add(Need(_nation.LinksAt(city, site).Any(l => l.Plot == at), $"이웃한 땅에 {Korean.Or(_nation.Partners(grown).Select(f => f.Name))}"));
            card.Forecast.Add(Need(city.Order >= _nation.Rules.GrowOrder, $"치안 {_nation.Rules.GrowOrder} 이상 (지금 {city.Order})"));
            card.Rows.Add((null, new List<Choice> { new Choice { Text = what, Strong = true, Blocked = "" } }));
        }

        /// <summary>장수를 빼서 멈춘 공사를 잇기 (규칙서 RL-519)</summary>
        private void Resume(Card card, NationCity city, Site site, string what, string after)
        {
            int at = site.Plot.Index;
            CivicPlan plan = _nation.PlanResume(city.Id, at, _hands);
            card.Lines.Add("장수를 빼서 공사가 멈췄습니다. 한 만큼은 남아 있고, 이어서 하면 금이 들지 않습니다.");
            Compare(card, city, plan, after);
            card.Forecast.AddRange(Gone(plan));
            card.Rows.Add((null, new List<Choice> { Start(what, plan, () => _nation.Resume(city.Id, at, _hands)) }));
        }

        /// <summary>하고 있는 공사</summary>
        private void AtWork(Card card, Undertaking task, string doing, string quit)
        {
            card.Lines.Add($"{Korean.Subject(Names(task.Hands))} {doing} 있습니다. {task.TurnsLeft}턴 남았습니다." + (task.Travel > 0 ? " 아직 오는 중입니다." : ""));
            if (!task.Fresh && !_sure) card.Forecast.Add("장수를 빼면 공사가 멈춥니다. 한 만큼은 남아, 나중에 금 없이 이어서 할 수 있습니다.");
            card.Rows.Add(Quit(task, quit));
        }

        /// <summary>맡긴 일 물리기 (규칙서 RL-513). 이번 턴에 맡겼으면 금을 돌려받고, 그 뒤에는 장수만 빼거나 그만둔다.</summary>
        private (string, List<Choice>) Quit(Undertaking task, string what)
        {
            Choice Now(string text, Action act) => new Choice
            {
                Text = text, Do = () =>
                {
                    act();
                    Do(null);
                },
            };
            if (task.Fresh) return (null, new List<Choice> { Now($"취소 (금 {task.Gold:N0} 돌려받음)", () => _nation.Stop(task)) });
            (string about, List<Choice> choices) = Undo(what, "쓴 금은 돌아오지 않습니다.", () => _nation.Stop(task));
            if (!_sure && task.Into != null) choices.Insert(0, Now("장수 빼기", () => _nation.Withdraw(task)));
            return (about, choices);
        }

        private static int Held(NationCity city, Yield yield) =>
            yield == Yield.Troops ? city.Troops : yield == Yield.Order ? city.Order : yield == Yield.Morale ? city.Morale : city.Weapons[(Branch)Enum.Parse(typeof(Branch), yield.ToString())];

        /// <summary>되돌릴 수 없는 일은 한 번 더 묻는다.</summary>
        private (string, List<Choice>) Undo(string what, string about, Action act)
        {
            void Ask(bool sure)
            {
                _sure = sure;
                Refresh();
            }
            if (!_sure) return (null, new List<Choice> { new Choice { Text = what, Do = () => Ask(true) } });
            return (about, new List<Choice>
            {
                new Choice { Text = $"정말 {what}", Strong = true, Do = () =>
                {
                    act();
                    Do(null);
                } },
                new Choice { Text = "그대로 두기", Do = () => Ask(false) },
            });
        }

        // ── 땅 위 ─────────────────────────────

        private void ShowTags()
        {
            foreach (Tag tag in _tags) tag.Box.RemoveFromHierarchy();
            _tags.Clear();
            Tag Add(string city, int plot, Vector3 at, string text, Color color, int size)
            {
                VisualElement box = Hud.Box(_atlas.Layer, 0, 0, null, null);
                box.pickingMode = PickingMode.Ignore;
                box.style.backgroundColor = new Color(.055f, .045f, .038f, .68f);
                box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                Hud.Pad(box, 4, 0);
                Hud.Text(box, text, size, color, true);
                var tag = new Tag { Box = box, At = at, City = city, Plot = plot };
                _tags.Add(tag);
                return tag;
            }
            foreach (NationCity city in Built)
            foreach (Site site in city.Sites.Where(s => s.Facility != null))
            {
                Vector3 at = _estates[city.Id].At(site.Plot.Index) + Vector3.back * 17;
                Undertaking task = _nation.TaskAt(city.Id, site.Plot.Index);
                Add(city.Id, site.Plot.Index, at, (task?.Into ?? site.Facility).Name + (task != null ? $" {task.TurnsLeft}턴" : site.Halt == null ? "" : site.Built ? " · 키우기 멈춤" : " 멈춤"), site.Halt != null ? Hud.Red : !site.Built ? Hud.Green : task != null ? Hud.Gold : Hud.Paper, 11);
                foreach (LinkMade link in _nation.LinksAt(city, site).Where(l => l.Plot == site.Plot.Index))
                    Add(city.Id, -1, (_estates[city.Id].At(link.Plot) + _estates[city.Id].At(link.Partner)) / 2, link.Link.Name, Hud.Green, 10);
            }
        }

        /// <summary>고른 땅, 마우스가 놓인 땅, 이어질 땅을 밝힌다.</summary>
        private void Light()
        {
            var linked = new HashSet<int>();
            if (City != null && _plot.HasValue)
            {
                Site site = City.Sites[_plot.Value];
                IEnumerable<LinkMade> links = site.Facility != null ? _nation.LinksAt(City, site) : _facility == null ? new LinkMade[0] : _nation.PlanBuild(_city, _plot.Value, _facility, _hands).Links;
                foreach (LinkMade link in links)
                {
                    linked.Add(link.Plot);
                    linked.Add(link.Partner);
                }
            }
            foreach (NationCity city in Built)
                for (int i = 0; i < city.Sites.Count; i++)
                    _estates[city.Id].Light(i, city.Id == _city && i == _plot ? Glow.Chosen : city.Id == _hoverCity && i == _hover ? Glow.Hover
                        : city.Id == _city && linked.Contains(i) ? Glow.Linked : Glow.None);
        }

        /// <summary>고른 땅이 카드에 가렸으면 보이는 곳으로 지도를 옮긴다.</summary>
        private void Uncover(Camera camera)
        {
            Vector3 at = _estates[_city].At(_plot.Value), v = camera.WorldToScreenPoint(at);
            if (!_hud.Covers(v)) return;
            // 창이 왼쪽에 있으면 그 오른쪽, 오른쪽에 있으면 목록과 창 사이로 옮긴다.
            float all = _hud.Root.layout.width, left = .17f, right = .94f;
            Rect card = _card.Box.worldBound;
            if (card.center.x < all / 2) left = Mathf.Max(left, card.xMax / all + .06f);
            else right = Mathf.Min(right, card.xMin / all - .06f);
            _rig.Uncover(at, at, Rect.MinMaxRect(left, .34f, right, .86f));
        }

        /// <param name="ground">마우스가 가리키는 땅. 카드 위거나 하늘이면 null</param>
        public void Hover(Vector3? ground)
        {
            (NationCity city, int? plot) = Under(ground);
            if (city?.Id == _hoverCity && plot == _hover) return;
            _hoverCity = city?.Id;
            _hover = plot;
            Light();
        }

        public void Update(Camera camera)
        {
            float distance = _rig.Distance;
            foreach (Estate estate in _estates.Values) estate.Follow(distance);
            DisplayStyle shown = _atlas.Wide ? DisplayStyle.Flex : DisplayStyle.None;
            _card.Box.style.display = _turn.style.display = shown;
            if (!_atlas.Wide) return;
            _go.SetEnabled(!Busy && !Lost);
            _go.text = Busy ? "진행 중" : "진행";
            _card.Enable(!Busy);
            if (_look > 0 && --_look == 0 && City != null && _plot.HasValue) Uncover(camera);
            foreach (Tag tag in _tags)
            {
                if (distance > TagsUntil) tag.Box.style.display = DisplayStyle.None;
                else if (_hud.Follow(camera, tag.Box, tag.At, out _, out Vector2 p)) tag.Box.style.top = Mathf.Round(p.y);
            }
        }
    }
}
