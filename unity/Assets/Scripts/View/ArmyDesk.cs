using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>길 위의 내 부대와 길목에 머무는 부대를 전국 지도에 보이고, 누르면 카드에서 취소하거나 돌아오게 하거나 다른 곳으로 보내는 곳 (규칙서 RL-435, RL-446, RL-447, DC-54).</summary>
    public sealed class ArmyDesk
    {
        /// <summary>지도 위의 부대 표지판. 열흘이 가면 간 만큼 길을 따라 움직인다.</summary>
        private sealed class Sign
        {
            public Army Army;
            public Route Route;
            public VisualElement Box;
            /// <summary>길에서 지금 보이는 자리 (0~1)</summary>
            public float Shown;
            /// <summary>같은 길목에 머무는 부대 가운데 몇째인지. 표지판을 그만큼 쌓아 올린다.</summary>
            public int Place;
        }

        private readonly Campaign _war;
        private readonly Hud _hud;
        private readonly Atlas _atlas;
        private readonly CameraRig _rig;
        private readonly Continent _land;
        private readonly Pane _card;
        private readonly Dictionary<string, Sign> _signs = new Dictionary<string, Sign>();
        private string _chosen;
        /// <summary>고른 부대를 보낼 다른 곳을 지도에서 고르는 중인지와, 고른 곳</summary>
        private bool _aiming;
        private WorldPlace _aim;
        private readonly Front _watched;

        /// <summary>부대를 물리거나 돌아오게 해 나라의 살림이 바뀌었을 때 부른다.</summary>
        internal Action Changed = () => { };
        /// <summary>다른 창을 닫아야 할 때 부른다.</summary>
        internal Action Opening = () => { };
        /// <summary>그 싸움터로 간다.</summary>
        internal Action<Front> Visit = front => { };

        /// <summary>지도에서 누르는 곳이 고른 부대가 갈 곳인지</summary>
        public bool Aiming => _aiming;

        /// <param name="watched">보고 있는 싸움터. 없으면 null</param>
        public ArmyDesk(Campaign war, Hud hud, Atlas atlas, CameraRig rig, Continent land, Front watched)
        {
            _war = war;
            _watched = watched;
            _hud = hud;
            _atlas = atlas;
            _rig = rig;
            _land = land;
            _card = new Pane(hud, hud.CardSpot, atlas.List);
            atlas.Armies = Entries;
        }

        private static float ShareOf(Army army) => army.Route.Length <= 0 ? 1 : Mathf.Clamp01((float)(army.Walked / army.Route.Length));

        private string NameOf(string placeId) => _war.Map.Place(placeId).Name;

        private string Where(Army army) => army.Camped ? $"{NameOf(army.GoalId)}에 머묾 · 병량 {_war.FoodLasts(army)}턴" : $"{Korean.Toward(NameOf(army.GoalId))} {(army.Returning ? "돌아옴" : "감")} · {army.TurnsLeft}턴";

        private IEnumerable<Entry> Entries()
        {
            foreach (Front front in _war.Fronts)
                foreach (KnownUnit unit in front.Battle.ViewFor(_war.PlayerId).Units.Where(u => u.Own != null))
                    yield return new Entry
                    {
                        Face = Art.Portrait(unit.Commander.PortraitKey), Name = unit.Commander.Name, Accent = Hud.Gold, Tag = "싸우는 중", TagColor = Hud.Red,
                        Text = $"{Words.Of(unit.Profile.Branch)} {unit.Troops:N0} · {NameOf(front.PlaceId)}", Do = () =>
                        {
                            if (front == _watched) _atlas.ToField(Field.Center(unit.Coord));
                            else Visit(front);
                        },
                    };
            foreach (Army army in _war.Armies)
                yield return new Entry
                {
                    Face = Art.Portrait(army.Officers[0].PortraitKey), Name = army.Officers[0].Name, Accent = Hud.Blue, Chosen = army.Id == _chosen, Tag = army.Troops > 0 ? $"{army.Troops:N0}" : "병사 없음", TagColor = Hud.Dim,
                    Text = Where(army), Do = () => Pick(army.Id),
                };
        }

        // ── 고르기 ─────────────────────────────

        /// <summary>부대의 표지판을 눌렀으면 카드를 열고 참을 돌려준다.</summary>
        public bool Tap(Vector2 panel)
        {
            Sign sign = _signs.Values.LastOrDefault(s => s.Box.resolvedStyle.display != DisplayStyle.None && s.Box.worldBound.Contains(panel));
            if (sign == null) return false;
            if (sign.Army.Id == _chosen) Close();
            else Pick(sign.Army.Id, false);
            return true;
        }

        internal void Pick(string armyId, bool fly = true)
        {
            Opening();
            (_chosen, _aiming, _aim) = (armyId, false, null);
            Army army = _war.Armies.First(a => a.Id == armyId);
            if (fly) _rig.Fly(_land.Place(army.At) + Vector3.back * 60, 0, Mathf.Clamp(_rig.Distance, 900, 2200));
            Refresh(true);
        }

        public bool Close()
        {
            if (_chosen == null) return false;
            // 갈 곳을 고르던 중이면 그것만 그만둔다.
            if (_aiming) (_aiming, _aim) = (false, null);
            else _chosen = null;
            _atlas.Roads.Choose(new Route[0]);
            Refresh(true);
            return true;
        }

        /// <summary>고른 부대를 보낼 곳을 지도에서 눌렀다 (규칙서 RL-447).</summary>
        public void Aim(WorldPlace place)
        {
            if (place == null) return;
            _aim = place;
            Route route = _war.PlanDivert(_chosen, place.Id).Route;
            _atlas.Roads.Choose(route == null ? new Route[0] : new[] { route });
            Refresh();
        }

        /// <summary>화면 찍기에서 장수 이름으로 표지판을 찾는다.</summary>
        internal Vector2 Find(string name) => _signs.Values.First(s => s.Army.Officers[0].Name == name).Box.worldBound.center;

        // ── 보여 주기 ─────────────────────────────

        /// <summary>부대가 바뀌었을 때 표지판과 길, 카드를 다시 맞춘다.</summary>
        public void Refresh(bool open = false)
        {
            IReadOnlyList<Army> armies = _war.Armies;
            foreach (Sign gone in _signs.Values.Where(s => !armies.Contains(s.Army)).ToList())
            {
                gone.Box.RemoveFromHierarchy();
                _signs.Remove(gone.Army.Id);
            }
            var camps = new Dictionary<string, int>();
            foreach (Army army in armies)
            {
                if (!_signs.TryGetValue(army.Id, out Sign sign)) _signs[army.Id] = sign = new Sign { Army = army };
                // 돌아서면 길이 뒤집히므로 자리를 새로 잡는다.
                if (sign.Route != army.Route) sign.Shown = ShareOf(army);
                sign.Route = army.Route;
                sign.Place = 0;
                if (army.Camped) camps[army.GoalId] = (sign.Place = camps.TryGetValue(army.GoalId, out int n) ? n : 0) + 1;
                sign.Box?.RemoveFromHierarchy();
                sign.Box = Draw(army);
            }
            if (_chosen != null && !_signs.ContainsKey(_chosen)) (_chosen, _aiming, _aim) = (null, false, null);
            _atlas.Roads.March(armies.Where(a => !a.Camped).Select(Ahead));
            _card.Show(_chosen == null ? null : ArmyCard(_signs[_chosen].Army), open);
            _atlas.ShowList();
        }

        /// <summary>앞으로 갈 길</summary>
        private static IReadOnlyList<WorldPoint> Ahead(Army army)
        {
            const int Steps = 60;
            float from = ShareOf(army);
            return Enumerable.Range(0, Steps + 1).Select(i => army.Route.At(Mathf.Lerp(from, 1, i / (float)Steps))).ToList();
        }

        private VisualElement Draw(Army army)
        {
            VisualElement box = Hud.Box(_atlas.Layer, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = Hud.Ink;
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = army.Id == _chosen ? Hud.Gold : Hud.Blue;
            box.style.paddingRight = 7;
            box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            Hud.Portrait(box, Art.Portrait(army.Officers[0].PortraitKey), 30).style.marginRight = 6;
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            box.Add(words);
            Hud.Text(words, army.Name, 12, Hud.Paper, true);
            Hud.Text(words, (army.Troops > 0 ? $"{Words.Of(army.Branch)} {army.Troops:N0} · " : "") + (army.Camped ? "머묾" : $"{army.TurnsLeft}턴"), 11, army.Returning ? Hud.Dim : Hud.Gold).style.marginTop = -3;
            return box;
        }

        private Card ArmyCard(Army army)
        {
            string from = NameOf(army.FromId), goal = NameOf(army.GoalId);
            bool mine = _war.Map.Place(army.GoalId).FactionId == _war.PlayerId;
            var card = new Card
            {
                Title = army.Name, Accent = Hud.Blue,
                Lines = { army.Camped ? $"{goal}에 머물며 명령을 기다립니다. 지닌 병량을 먹고, 이곳이 공격받으면 함께 지킵니다." : army.Returning ? $"{Korean.Toward(goal)} 돌아오는 길입니다. {army.TurnsLeft}턴 뒤 닿습니다." : $"{from}에서 {Korean.Toward(goal)} {(mine ? "옮겨 가고" : "치러 가고")} 있습니다. {army.TurnsLeft}턴 뒤 닿습니다." },
            };
            if (army.Troops > 0)
            {
                card.Powers.Add(("병사", army.Troops.ToString("N0")));
                card.Powers.Add(("기력", army.Morale.ToString()));
                card.Powers.Add(("병량", $"{army.Food:N0} ({_war.FoodLasts(army)}턴)"));
                card.Lines.Insert(0, Words.Of(army.Branch) + $" · 적성 {army.Officers.Max(o => o.Aptitudes[army.Branch])}");
            }
            else card.Lines.Add("싸움에서 부대를 잃었습니다. 병사 없이 돌아옵니다.");
            if (army.Route.Posts.Count > 0) card.Lines.Add("지나는 길목: " + string.Join(", ", army.Route.Posts.Select(p => p.Name)));
            foreach (Officer officer in army.Officers)
                card.Officers.Add((Art.Portrait(officer.PortraitKey), (officer == army.Officers[0] ? "주장 " : "부장 ") + officer.Name, $"통 {officer.Stats.Lead} 무 {officer.Stats.Might} 지 {officer.Stats.Intel} · 특기 {officer.Trait.Name}"));
            if (army.Fresh) card.Rows.Add(("아직 떠나지 않았습니다. 취소하면 모두 그대로 돌아옵니다.", new List<Choice> { new Choice { Text = "보내기 취소", Do = () => Do(_war.Cancel(army.Id)) } }));
            else if (_aiming) Divert(card, army);
            else
            {
                var orders = new List<Choice> { new Choice { Text = "다른 곳으로 보내기", Strong = army.Camped, Do = () =>
                {
                    _aiming = true;
                    Refresh(true);
                } } };
                if (!army.Returning) orders.Add(new Choice { Text = army.Camped ? "가까운 도시로 돌아오게 하기" : "돌아오게 하기", Do = () => Do(_war.Recall(army.Id)) });
                card.Rows.Add((null, orders));
            }
            return card;
        }

        /// <summary>갈 곳을 고르는 동안의 줄. 고르면 걸리는 턴과 병량을 미리 보여 준다.</summary>
        private void Divert(Card card, Army army)
        {
            var stop = new Choice { Text = "그만두기", Do = () => Close() };
            if (_aim == null)
            {
                card.Rows.Add(("지도에서 갈 곳을 누르세요. 도시, 관문, 항구 어디든 됩니다.", new List<Choice> { stop }));
                return;
            }
            Diversion plan = _war.PlanDivert(army.Id, _aim.Id);
            if (plan.Error != null)
            {
                card.Rows.Add(($"{_aim.Name}: {plan.Error} 지도에서 다른 곳을 누르세요.", new List<Choice> { stop }));
                return;
            }
            bool hostile = _aim.FactionId != _war.PlayerId;
            card.Rows.Add(($"{_aim.Name}까지 {plan.Turns}턴 걸립니다." + (army.Troops == 0 ? "" : plan.Lasts < plan.Turns ? " 가는 길에 병량이 떨어집니다!" : $" 닿으면 병량이 {plan.Lasts - plan.Turns}턴 치 남습니다.")
                + (hostile ? "\n" + Words.Guard(_war.HoldAt(_aim.Id)) : ""), new List<Choice>
            {
                new Choice { Text = _aim.Name + (hostile ? " 치러 가기" : "에 보내기"), Strong = true, Do = () =>
                {
                    string error = _war.Divert(army.Id, _aim.Id);
                    (_aiming, _aim) = (false, null);
                    _atlas.Roads.Choose(new Route[0]);
                    Do(error);
                } },
                stop,
            }));
        }

        private void Do(string error)
        {
            if (error != null) _hud.Notice(error);
            Refresh();
            Changed();
        }

        public void Update(Camera camera)
        {
            _card.Box.style.display = _atlas.Wide ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_atlas.Wide) return;
            _card.Enable(!_atlas.Busy);
            foreach (Sign sign in _signs.Values)
            {
                sign.Shown = Mathf.MoveTowards(sign.Shown, ShareOf(sign.Army), Time.unscaledDeltaTime * .4f);
                if (_hud.Follow(camera, sign.Box, _land.Place(sign.Route.At(sign.Shown)), out _, out Vector2 p)) sign.Box.style.top = Mathf.Round(p.y - 8 - 38 * sign.Place);
            }
        }
    }
}
