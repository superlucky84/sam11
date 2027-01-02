using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>
    /// 도시의 장수와 병사로 부대를 꾸려 보내는 창 (규칙서 RL-430, DC-54). 처음에는 장수에게 맡긴 꾸밈을 보이고, 하나라도 직접 고치면 그대로 따른다.
    /// 보여 주는 값은 모두 Campaign.Plan에서 얻는다.
    /// </summary>
    public sealed class MusterDesk
    {
        private const float Side = 362, Hand = 178;
        private const int Step = 500;

        private readonly Campaign _war;
        private readonly Hud _hud;
        private readonly Atlas _atlas;
        private readonly CameraRig _rig;
        private readonly Continent _land;
        private readonly Pane _pane;

        private string _city, _goal;
        private IReadOnlyList<MusterGoal> _goals;
        /// <summary>데려갈 장수. 맨 앞이 주장이다.</summary>
        private readonly List<string> _hands = new List<string>();
        private Branch _branch;
        /// <summary>데려갈 병사. 아직 정하지 않았으면 −1, 0이면 장수만 간다.</summary>
        private int _troops;
        private int _food;
        /// <summary>장수에게 맡긴 꾸밈 그대로인지, 병량을 권하는 만큼 싣는지</summary>
        private bool _auto, _ration;
        /// <summary>장수를 줄 세우는 차례. 창을 다시 열어도 그대로다.</summary>
        private Sorting _sorting;
        private enum Sorting { Lead, Might, Intel, Aptitude }
        private MusterPlan _plan;

        /// <summary>다른 창을 닫아야 할 때 부른다.</summary>
        internal Action Opening = () => { };
        /// <summary>창이 닫혔을 때 부른다. 부대를 꾸리던 도시와, 보냈는지를 받는다.</summary>
        internal Action<string, bool> Closed = (city, sent) => { };

        public bool Open => _city != null;

        public MusterDesk(Campaign war, Hud hud, Atlas atlas, CameraRig rig, Continent land)
        {
            _war = war;
            _hud = hud;
            _atlas = atlas;
            _rig = rig;
            _land = land;
            _pane = new Pane(hud, Spot.Load("sam11.muster"), atlas.List);
        }

        private Nation Nation => _war.Mine;
        private NationCity City => Nation.City(_city);
        private MusterGoal Goal => _goals.FirstOrDefault(g => g.Place.Id == _goal);
        /// <summary>병사를 데리고 가야 하는 곳인지. 내 도시로는 장수만 가도 된다.</summary>
        private bool Armed => Goal != null && (Goal.Hostile || Goal.Place is WorldPost || Fighting);
        /// <summary>갈 곳에서 내 싸움이 벌어지고 있는지</summary>
        private bool Fighting => _goal != null && _war.FrontAt(_goal) != null;
        /// <summary>에워싸인 도시에서 성 밖으로 나서는 것인지 (규칙서 RL-456)</summary>
        private bool Sallying => _goal == _city;
        private Route Road => Goal == null ? null : _war.RouteTo(_city, _goal);

        /// <summary>그 도시에서 부대를 꾸린다.</summary>
        /// <param name="goalId">보낼 곳. 없으면 가장 가까운 칠 곳</param>
        public void Begin(string cityId, string goalId = null)
        {
            Opening();
            _city = cityId;
            _goals = _war.Goals(cityId).Where(g => g.Reachable).ToList();
            _goal = _goals.Any(g => g.Place.Id == goalId) ? goalId : (_goals.FirstOrDefault(g => g.Place.Id == cityId || g.Hostile) ?? _goals.FirstOrDefault())?.Place.Id;
            Prepare();
            Show(true);
            Frame();
        }

        /// <summary>그곳을 칠 부대를 낼 도시. 쉬는 장수와 병사가 있는 곳 가운데 가장 가까운 도시다. 없으면 null</summary>
        public string Nearest(string goalId) => Nation.Cities.Select(c => (City: c, Goal: _war.Goals(c.Id).FirstOrDefault(g => g.Place.Id == goalId)))
            .Where(x => x.Goal != null && x.Goal.Reachable).OrderBy(x => _war.Advise(x.City.Id, goalId) == null).ThenBy(x => x.Goal.Length).FirstOrDefault().City?.Id;

        public bool Close(bool sent = false)
        {
            if (!Open) return false;
            string city = _city;
            _city = _goal = null;
            _pane.Close();
            _atlas.Roads.Choose(new Route[0]);
            Closed(city, sent);
            return true;
        }

        /// <summary>창이 열려 있을 때 지도에서 누른 도시나 길목으로 갈 곳을 바꾼다. 길이 막혔으면 막는 길목을 대신 고른다 (규칙서 RL-435).</summary>
        public void Tap(WorldPlace place)
        {
            if (place == null) return;
            if (_goals.Any(g => g.Place == place)) Head(place.Id);
            else if (place.Id != _city && _war.Barrier(_city, place.Id) is WorldPlace barrier)
            {
                _hud.Notice($"{Korean.Toward(place.Name)} 가는 길을 {Korean.Subject(barrier.Name)} 막고 있습니다. 먼저 {Korean.Object(barrier.Name)} 빼앗아야 합니다.");
                if (_goals.Any(g => g.Place == barrier)) Head(barrier.Id);
            }
            else if (place.Id != _city) _hud.Notice("그곳까지 갈 길이 없습니다.");
        }

        private void Head(string goalId)
        {
            _goal = goalId;
            if (_auto || _hands.Count == 0) Prepare();
            else Change(() => _troops = Armed && _troops == 0 ? -1 : _troops);
            Show();
            Frame();
        }

        /// <summary>처음의 꾸밈. 치러 가면 장수에게 맡기고, 내 도시로 옮기는 것은 누구를 보낼지 사용자가 고른다.</summary>
        private void Prepare()
        {
            if (Armed) Advise();
            else Blank();
        }

        private void Blank()
        {
            _hands.Clear();
            (_auto, _ration) = (false, true);
            (_branch, _troops, _food) = (Branch.Sword, -1, 1);
        }

        /// <summary>장수에게 맡겨 꾸린다.</summary>
        private void Advise()
        {
            Blank();
            _auto = true;
            MusterOrder order = _goal == null ? null : _war.Advise(_city, _goal);
            if (order == null) return;
            _hands.AddRange(order.OfficerIds);
            (_branch, _troops, _food) = (order.Branch, order.Troops, order.FoodTurns);
        }

        private MusterOrder Order => new MusterOrder { CityId = _city, GoalId = _goal, OfficerIds = _hands.ToList(), Branch = _branch, Troops = Mathf.Max(0, _troops), FoodTurns = _food };

        /// <summary>직접 고친 뒤, 데려갈 수 있는 만큼으로 맞춘다.</summary>
        private void Change(Action act)
        {
            _auto = false;
            act();
            MusterPlan plan = _war.Plan(Order);
            // 처음에는 치러 가면 넉넉히, 옮겨 가면 장수만 보내는 것으로 둔다.
            if (_troops < 0 && plan.Profile != null) _troops = Armed ? plan.Most * 3 / 4 / Step * Step : 0;
            _troops = Mathf.Min(_troops, plan.Most / 100 * 100);
            if (_ration && plan.Profile != null && Goal != null)
            {
                int upkeep = Mathf.Max(1, _war.Plan(Order).Upkeep);
                _food = Mathf.Max(1, Mathf.Min(_war.RecommendedFood(plan.Profile, Goal.Length, _goal), City.Food / upkeep));
            }
            Show();
        }

        /// <summary>떠나는 곳과 갈 곳이 창 위쪽에 함께 보이게 한다.</summary>
        private void Frame()
        {
            if (Goal == null) return;
            Vector3 from = _land.Place(City.Place.At), to = _land.Place(Goal.Place.At);
            float distance = Mathf.Max(1300, Mathf.Abs(from.x - to.x) / .42f, Mathf.Abs(from.z - to.z) / .2f);
            _rig.Fly((from + to) / 2 + Vector3.back * (distance * .17f), 0, distance);
        }

        private void Send()
        {
            string name = Nation.Stewards.First(s => s.Officer.Id == _hands[0]).Officer.Name, error = _war.Send(Order);
            if (error != null)
            {
                _hud.Notice(error);
                return;
            }
            string who = Korean.Subject(name + (_troops > 0 ? " 부대" : _hands.Count > 1 ? " 일행" : ""));
            _hud.Log(Sallying ? $"{who} 병사 {_troops:N0}명과 함께 {City.Name} 성문을 나설 채비를 합니다." : $"{who} {City.Name}에서 {Korean.Toward(Goal.Place.Name)} 떠납니다. {(_troops > 0 ? $"병사 {_troops:N0}명, " : "")}{_plan.Turns}턴 길입니다.", Hud.Green);
            Close(true);
        }

        // ── 그리기 ─────────────────────────────

        private void Show(bool open = false)
        {
            _plan = _war.Plan(Order);
            _atlas.Roads.Choose(Road == null ? new Route[0] : new[] { Road });
            _pane.Show(Draw, open);
        }

        private VisualElement Draw(bool folded)
        {
            var box = new VisualElement();
            box.style.backgroundColor = Hud.Thick;
            box.style.borderTopWidth = 2;
            box.style.borderTopColor = Hud.Blue;
            Hud.Pad(box, 14, 10);
            VisualElement head = Hud.Row(box);
            Hud.Text(head, "부대 꾸리기", 19, Hud.Paper, true).style.marginRight = 14;
            if (folded)
            {
                Hud.Text(head, Goal == null ? City.Name : $"{City.Name} → {Goal.Place.Name}", 14, Hud.Gold, true).style.marginRight = 60;
                return box;
            }
            foreach (NationCity city in Nation.Cities)
            {
                int idle = Nation.Stewards.Count(s => s.CityId == city.Id && s.Task == null);
                Hud.Press(head, new Choice { Text = $"{city.Name} ({idle}명)", Chosen = city.Id == _city, Do = () => Begin(city.Id, _goal) });
            }
            VisualElement body = Hud.Row(box);
            body.style.alignItems = Align.FlexStart;
            body.style.marginTop = 8;
            VisualElement left = DrawHands(body);
            DrawResult(left);
            var right = new VisualElement();
            right.style.width = Side;
            right.style.marginLeft = 14;
            body.Add(right);
            DrawTeam(right);
            DrawLoad(right);
            DrawButtons(box);
            return box;
        }

        private static Label Head(VisualElement box, string text)
        {
            Label label = Hud.Text(box, text, 12, Hud.Dim);
            label.style.marginTop = 6;
            label.style.marginBottom = 3;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private int Rank(Officer officer) => _sorting == Sorting.Lead ? officer.Stats.Lead : _sorting == Sorting.Might ? officer.Stats.Might : _sorting == Sorting.Intel ? officer.Stats.Intel : (int)officer.Aptitudes[_branch];

        /// <summary>이 도시의 장수. 누르는 차례대로 주장과 부장이 된다.</summary>
        private VisualElement DrawHands(VisualElement body)
        {
            var left = new VisualElement();
            left.style.width = Side;
            body.Add(left);
            Head(left, "먼저 누른 장수가 주장, 다음 둘이 부장이 됩니다.").style.marginTop = 0;
            List<Steward> here = Nation.Stewards.Where(s => s.CityId == _city).OrderBy(s => s.Task != null).ThenByDescending(s => Rank(s.Officer)).ThenByDescending(s => s.Officer.Stats.Lead).ToList();
            if (here.Count == 0) Hud.Text(left, "이 도시에는 장수가 없습니다.", 13, Hud.Red);
            if (here.Count > 2)
            {
                VisualElement orders = Hud.Row(left);
                orders.style.marginBottom = 4;
                foreach ((Sorting order, string name) in new[] { (Sorting.Lead, "통솔"), (Sorting.Might, "무력"), (Sorting.Intel, "지력"), (Sorting.Aptitude, Words.Of(_branch) + " 적성") })
                    Hud.Press(orders, new Choice { Text = name + "순", Chosen = _sorting == order, Do = () =>
                    {
                        _sorting = order;
                        Show();
                    } }).style.marginRight = 4;
            }
            VisualElement grid = Hud.Row(left);
            grid.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < here.Count; i++)
            {
                Steward hand = here[i];
                string id = hand.Officer.Id;
                int place = _hands.IndexOf(id);
                OfficerStats o = hand.Officer.Stats;
                Button item = Hud.Item(new Entry
                {
                    Face = Art.Portrait(hand.Officer.PortraitKey), Name = hand.Officer.Name, Text = $"통{o.Lead} 무{o.Might} 지{o.Intel} · {Words.Of(_branch)} {hand.Officer.Aptitudes[_branch]}",
                    Tag = hand.Task != null ? "일하는 중" : place == 0 ? "주장" : place > 0 ? "부장" : null, TagColor = hand.Task != null ? Hud.Dim : Hud.Gold, Accent = place >= 0 ? Hud.Gold : Hud.Dim,
                    Chosen = place >= 0, Done = hand.Task != null, Do = () => Change(() =>
                    {
                        if (_hands.Remove(id)) return;
                        if (_hands.Count == 3) _hands.RemoveAt(2);
                        _hands.Add(id);
                    }),
                });
                item.SetEnabled(hand.Task == null);
                item.style.width = Hand;
                item.style.marginRight = i % 2 == 0 ? 4 : 0;
                item.style.marginBottom = 4;
                grid.Add(item);
            }
            return left;
        }

        /// <summary>주장과 부장의 얼굴, 병과</summary>
        private void DrawTeam(VisualElement right)
        {
            List<Officer> team = _hands.Select(id => Nation.Stewards.First(s => s.Officer.Id == id).Officer).ToList();
            VisualElement row = Hud.Row(right);
            row.style.height = 92;
            if (team.Count == 0) Hud.Text(row, "아직 주장이 없습니다. 왼쪽에서 장수를 누르세요.", 13, Hud.Dim);
            for (int i = 0; i < team.Count; i++)
            {
                Officer officer = team[i];
                bool lead = i == 0;
                Hud.Portrait(row, Art.Portrait(officer.PortraitKey), lead ? 90 : 56, lead).style.marginRight = 8;
                var words = new VisualElement();
                words.style.marginRight = 10;
                words.style.flexShrink = 1;
                row.Add(words);
                Hud.Text(words, (lead ? "주장" : "부장"), 11, Hud.Gold);
                Hud.Text(words, officer.Name, lead ? 17 : 13, Hud.Paper, true);
                Hud.Text(words, officer.Trait.Name, 11, Hud.Dim);
                if (lead) continue;
                Button first = Hud.Small(words, "주장으로", officer.Name + " 주장으로", () => Change(() =>
                {
                    _hands.Remove(officer.Id);
                    _hands.Insert(0, officer.Id);
                }));
                first.style.marginTop = 2;
            }
            Head(right, "병과 — 뒤의 글자는 주장의 적성, 아래는 도시에 있는 무기");
            VisualElement branches = Hud.Row(right);
            branches.style.flexWrap = Wrap.Wrap;
            // 병기는 병기창에서 만들어 둔 것이 있을 때만 보인다 (규칙서 RL-451).
            foreach (Branch branch in Engines.Soldiers.Concat(new[] { Branch.Ram, Branch.Belfry }.Where(b => City.Weapons[b] > 0 || b == _branch)))
            {
                bool engine = branch.IsEngine();
                int arms = branch == Branch.Sword ? City.Troops : City.Weapons[branch];
                var button = new Button(() => Change(() => _branch = branch)) { name = Words.Of(branch) };
                Hud.Dress(button, false, branch == _branch);
                Hud.Pad(button, 2, 2);
                button.style.width = 68;
                button.style.marginRight = 5;
                button.style.alignItems = Align.Center;
                Hud.Text(button, Words.Of(branch) + (team.Count == 0 ? "" : " " + team[0].Aptitudes[branch]), 13, Hud.Paper, true);
                Hud.Text(button, branch == Branch.Sword ? "제한 없음" : engine ? $"{arms}대" : $"{Words.Arms(branch)} {arms:N0}", 10, arms < (engine ? 1 : Nation.Rules.War.LeastTroops) ? Hud.Red : Hud.Dim);
                branches.Add(button);
            }
        }

        /// <summary>병사와 병량, 갈 곳</summary>
        private void DrawLoad(VisualElement right)
        {
            void Turn(VisualElement row, string text, bool usable, Action act) => Hud.Press(row, new Choice { Text = text, Blocked = usable ? null : "", Do = () => Change(act) }).style.marginRight = 4;
            Label Value(VisualElement row, string text, float width)
            {
                Label value = Hud.Text(row, text, 18, Hud.Gold, true);
                value.style.width = width;
                value.style.unityTextAlign = TextAnchor.MiddleCenter;
                return value;
            }
            int least = (int)Nation.Rules.War.LeastTroops, most = _plan.Most / 100 * 100;
            void March(int troops) => _troops = Mathf.Clamp(troops, Mathf.Min(least, most), most);
            bool moving = Goal != null && !Armed;
            Head(right, _hands.Count == 0 ? "병사" : moving && _troops <= 0 ? "병사 — 장수만 말을 타고 갑니다." : $"병사 — {_plan.Limit}");
            VisualElement men = Hud.Row(right);
            Turn(men, "−500", _troops > least, () => March(_troops - Step));
            Value(men, Mathf.Max(0, _troops).ToString("N0"), 76);
            Turn(men, "+500", _troops < most, () => March(_troops + Step));
            Turn(men, "절반", most >= least, () => March(most / 2 / 100 * 100));
            Turn(men, "최대", _troops < most, () => March(most));
            if (moving) Turn(men, "장수만", _troops > 0, () => _troops = 0);
            int advised = _plan.Profile == null || Goal == null ? 0 : _war.RecommendedFood(_plan.Profile, Goal.Length, _goal);
            // 장수만 가면 병량이 들지 않는다.
            bool riding = moving && _hands.Count > 0 && _troops <= 0;
            Head(right, riding ? "병량 — 장수만 가면 들지 않습니다." : _plan.Turns == 0 || _plan.Upkeep == 0 ? "병량" : Armed ? $"병량 — 가는 길 {_plan.Turns}턴 + {(Goal.Hostile || Fighting ? "싸움" : "머물기")} {Mathf.Max(0, _food - _plan.Turns)}턴" : $"병량 — 가는 길 {_plan.Turns}턴");
            VisualElement food = Hud.Row(right);
            Turn(food, "−1", !riding && _food > 1, () => (_ration, _food) = (false, _food - 1));
            Value(food, riding ? "—" : $"{_food}턴", 56);
            Turn(food, "+1", _plan.Upkeep > 0 && _plan.LeftFood >= _plan.Upkeep, () => (_ration, _food) = (false, _food + 1));
            if (advised > 0 && !riding) Turn(food, $"권하는 만큼 ({advised}턴)", !_ration, () => _ration = true);
            if (!riding) Hud.Text(food, _plan.Food.ToString("N0"), 13, Hud.Dim).style.marginLeft = 4;
            Head(right, _goals.Count == 0 ? "갈 수 있는 곳이 없습니다." : "갈 곳 — 지도에서 도시, 관문, 항구 어디든 누르세요");
            VisualElement goals = Hud.Row(right);
            goals.style.flexWrap = Wrap.Wrap;
            // 지도에서 고르므로 단추는 싸우는 곳, 고른 곳, 가까운 적 몇 곳, 내 도시만 둔다.
            const int Near = 3;
            bool Fought(MusterGoal goal) => _war.FrontAt(goal.Place.Id) != null;
            List<MusterGoal> close = _goals.Where(g => g.Hostile && !Fought(g)).Take(Near).ToList();
            foreach (MusterGoal goal in _goals.Where(g => Fought(g) || g.Place.Id == _goal || close.Contains(g) || !g.Hostile && g.Place is WorldCity).OrderByDescending(Fought).ThenByDescending(g => g.Hostile))
            {
                Button button = Hud.Press(goals, new Choice { Text = goal.Place.Id == _city ? "성 밖으로 나가 싸우기" : goal.Place.Name + (!goal.Hostile && !Fought(goal) ? "" : Fought(goal) ? " 지원하기" : " 치기"), Chosen = goal.Place.Id == _goal, Do = () => Head(goal.Place.Id) });
                button.style.marginBottom = 4;
                if (goal.Hostile || Fought(goal)) button.style.borderLeftColor = Hud.Red;
            }
        }

        /// <summary>가는 길에 지나는 길목</summary>
        private string Pass => string.Join(", ", Road.Posts.Where(p => p.Id != _goal).Select(p => p.Name));

        /// <summary>보내면 어떻게 되는지</summary>
        private void DrawResult(VisualElement box)
        {
            var ahead = new VisualElement();
            ahead.style.marginTop = 8;
            ahead.style.width = Side;
            ahead.style.backgroundColor = new Color(1, .9f, .7f, .07f);
            Hud.Pad(ahead, 10, 6);
            box.Add(ahead);
            void Say(string text, Color color)
            {
                Label label = Hud.Text(ahead, text, 13, color);
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginBottom = 2;
            }
            if (_plan.Profile != null)
            {
                // 병사가 없으면 부대의 힘은 뜻이 없다.
                if (_troops > 0)
                {
                    VisualElement powers = Hud.Row(ahead);
                    foreach ((string name, int value) in new[] { ("공격력", _plan.Attack), ("방어력", _plan.Defense), ("기력", _plan.Morale), ("이동력", _plan.Profile.MoveBudget) })
                    {
                        Hud.Text(powers, name, 12, Hud.Dim).style.marginRight = 4;
                        Hud.Text(powers, value.ToString(), 19, Hud.Gold, true).style.marginRight = 12;
                    }
                }
                if (_troops > 0) Say(_plan.Profile.Tactics.Count == 0 ? "쓸 수 있는 전법이 없습니다." : "전법 " + string.Join(", ", _plan.Profile.Tactics.Select(t => t.Name)), Hud.Paper);
                if (_plan.Turns > 0 && Sallying) Say("다음 턴에 성문 앞에 섭니다. 나간 만큼 성에 남는 병사가 줄어듭니다.", Hud.Paper);
                else if (_plan.Turns > 0)
                    Say($"{_plan.Turns}턴 뒤 {Goal.Place.Name}에 닿습니다." + (Pass.Length == 0 ? "" : $" {Korean.Object(Pass)} 지납니다.")
                        + (_plan.Afloat ? " 배를 탄 채 물 위에서 싸움을 시작합니다." : !Goal.Hostile && Fighting ? _troops > 0 ? " 지원군으로 전장 가장자리에 나타납니다." : " 장수만 성 안으로 숨어듭니다." : !Goal.Hostile && Goal.Place is WorldPost ? " 그곳에 머물며 명령을 기다립니다." : "")
                        + (_plan.Lasts < _plan.Turns ? " 가는 길에 병량이 떨어집니다!" : (Goal.Hostile || Fighting) && _plan.Lasts < _plan.Turns + 5 ? " 싸울 병량이 모자랍니다." : ""), _plan.Lasts < _plan.Turns ? Hud.Red : Hud.Paper);
                if (_plan.Line != null && Goal != null && (Goal.Hostile || Fighting || Goal.Place is WorldPost)) Say(Words.Ahead(_plan.Line), _plan.Line.State == Supply.Cut ? Hud.Red : Hud.Green);
                if (Goal?.Hostile == true) Say($"{Goal.Place.Name}: {Words.Guard(_war.HoldAt(Goal.Place.Id))}", Hud.Paper);
                Say($"{City.Name}에는 병사 {Mathf.Max(0, _plan.LeftTroops):N0}, 병량 {Mathf.Max(0, _plan.LeftFood):N0}, 장수 {_plan.LeftOfficers}명이 남습니다."
                    + (_plan.LostGold + _plan.LostHarvest > 0 ? $" 특기로 수입을 늘리던 장수가 떠나 금이 달마다 {_plan.LostGold:N0}, 수확이 {_plan.LostHarvest:N0} 줄어듭니다." : ""), Hud.Dim);
            }
            else Say(_auto && _hands.Count == 0 ? "지금 이 도시에는 부대를 꾸릴 만한 장수나 병사가 없습니다." : "주장을 고르면 부대의 힘과 걸리는 턴을 보여 줍니다.", Hud.Dim);
            if (_plan.Error != null) Say(_plan.Error, Hud.Red);
        }

        private void DrawButtons(VisualElement box)
        {
            VisualElement last = Hud.Row(box);
            last.style.marginTop = 10;
            Button send = Hud.Press(last, new Choice { Text = "보내기", Strong = true, Blocked = _plan.Error == null ? null : "", Do = Send });
            send.style.fontSize = 16;
            send.style.width = 150;
            Hud.Press(last, new Choice { Text = "장수에게 맡기기", Chosen = _auto, Do = () =>
            {
                Advise();
                Show();
            } });
            Hud.Press(last, new Choice { Text = "닫기", Do = () => Close() });
        }

        public void Update()
        {
            _pane.Box.style.display = _atlas.Wide ? DisplayStyle.Flex : DisplayStyle.None;
            _pane.Enable(!_atlas.Busy);
        }

        /// <summary>창을 [진행] 칸과 겹치지 않게 한다.</summary>
        internal void KeepOff(VisualElement keep) => _pane.KeepOff(keep);
    }
}
