using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>
    /// 길 위의 내 부대와 길목에 머무는 부대를 전국 지도에 보이고, 누르면 카드에서 취소하거나 돌아오게 하거나 다른 곳으로 보내는 곳 (규칙서 RL-435, RL-446, RL-447, DC-54).
    /// 가까이 온 남의 부대도 보인다 (규칙서 RL-455).
    /// </summary>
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

        /// <summary>남의 부대의 표지판. 열흘이 가면 본 자리에서 본 자리로 움직인다.</summary>
        private sealed class Threat
        {
            public Sighting Seen;
            public VisualElement Box;
            public WorldPoint From;
            public float Moved;
            /// <summary>함께 오는 부대 가운데 몇째인지. 표지판을 그만큼 쌓아 올린다.</summary>
            public int Place;
            public WorldPoint At => WorldPoint.Mix(From, Seen.At, Moved);
        }

        private readonly Campaign _war;
        private readonly Hud _hud;
        private readonly Atlas _atlas;
        private readonly CameraRig _rig;
        private readonly Continent _land;
        private readonly Pane _card;
        private readonly Dictionary<string, Sign> _signs = new Dictionary<string, Sign>();
        private readonly Dictionary<string, Threat> _threats = new Dictionary<string, Threat>();
        private string _chosen;
        /// <summary>카드를 연 남의 부대. 없으면 null</summary>
        private string _foe;
        /// <summary>고른 부대를 보낼 다른 곳을 지도에서 고르는 중인지와, 고른 곳</summary>
        private bool _aiming;
        private WorldPlace _aim;
        private readonly Front _watched;
        /// <summary>보급로를 보고 있는 부대. 길 위의 부대이거나 싸움터의 부대다. 없으면 null (규칙서 RL-461)</summary>
        private string _traced;
        /// <summary>병량을 대는 도시와 막힌 곳에 붙는 표시. 없으면 null</summary>
        private (VisualElement Box, WorldPoint At)? _base, _gap;

        /// <summary>부대를 물리거나 돌아오게 해 나라의 살림이 바뀌었을 때 부른다.</summary>
        internal Action Changed = () => { };
        /// <summary>다른 창을 닫아야 할 때 부른다.</summary>
        internal Action Opening = () => { };
        /// <summary>그 싸움터로 간다.</summary>
        internal Action<Front> Visit = front => { };
        /// <summary>그곳으로 지원군을 보낼 도시에서 부대를 꾸린다.</summary>
        internal Action<WorldPlace> Reinforce = place => { };
        /// <summary>그곳으로 지원군을 보낼 수 있는지</summary>
        internal Func<WorldPlace, bool> CanReinforce = place => false;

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
                        Text = $"{Words.Of(unit.Profile.Branch)} {unit.Troops:N0} · {NameOf(front.PlaceId)}", Supply = unit.Supply, Chosen = unit.Id == _traced, Do = () =>
                        {
                            if (front == _watched) _atlas.ToField(Field.Center(unit.Coord));
                            else Visit(front);
                        },
                    };
            foreach (Army army in _war.Armies)
                yield return new Entry
                {
                    Face = Art.Portrait(army.Officers[0].PortraitKey), Name = army.Officers[0].Name, Accent = Hud.Blue, Chosen = army.Id == _chosen, Tag = army.Troops > 0 ? $"{army.Troops:N0}" : "병사 없음", TagColor = Hud.Dim,
                    Text = Where(army), Supply = _war.LineOf(army)?.State ?? Supply.None, Do = () => Pick(army.Id),
                };
        }

        // ── 고르기 ─────────────────────────────

        /// <summary>부대의 표지판을 눌렀으면 카드를 열고 참을 돌려준다.</summary>
        public bool Tap(Vector2 panel)
        {
            bool Under(VisualElement box) => box.resolvedStyle.display != DisplayStyle.None && box.worldBound.Contains(panel);
            Sign sign = _signs.Values.LastOrDefault(s => Under(s.Box));
            if (sign == null)
            {
                if (!(_threats.Values.LastOrDefault(t => Under(t.Box)) is Threat threat)) return false;
                if (threat.Seen.ArmyId == _foe) Close();
                else Spot(threat.Seen.ArmyId, false);
                return true;
            }
            if (sign.Army.Id == _chosen) Close();
            else Pick(sign.Army.Id, false);
            return true;
        }

        internal void Pick(string armyId, bool fly = true)
        {
            Opening();
            (_chosen, _foe, _aiming, _aim, _traced) = (armyId, null, false, null, null);
            Army army = _war.Armies.First(a => a.Id == armyId);
            if (fly) _rig.Fly(_land.Place(army.At) + Vector3.back * 60, 0, Mathf.Clamp(_rig.Distance, 900, 2200));
            Refresh(true);
        }

        /// <summary>남의 부대의 카드를 연다.</summary>
        internal void Spot(string armyId, bool fly = true)
        {
            Opening();
            (_chosen, _foe, _traced) = (null, armyId, null);
            if (fly) _rig.Fly(_land.Place(_threats[armyId].Seen.At) + Vector3.back * 60, 0, Mathf.Clamp(_rig.Distance, 900, 2200));
            Refresh(true);
        }

        public bool Close()
        {
            if (_chosen == null && _foe == null && _traced == null) return false;
            // 갈 곳을 고르던 중이면 그것만 그만둔다.
            if (_aiming) (_aiming, _aim) = (false, null);
            else _chosen = _foe = _traced = null;
            _atlas.Roads.Choose(new Route[0]);
            Refresh(true);
            return true;
        }

        /// <summary>보급로를 지도에 선으로 그리고, 근거지와 부대가 함께 보이게 물러난다 (규칙서 RL-461).</summary>
        internal void Trace(string id)
        {
            if (_war.Armies.All(a => a.Id != id))
            {
                // 싸움터의 부대는 지도에 표지판이 없으므로 따로 카드를 연다.
                Opening();
                _chosen = _foe = null;
            }
            _traced = id;
            Refresh(true);
            if (!(Supplied(id) is (_, SupplyLine line, _) && line.From != null)) return;
            Vector3 from = _land.Place(line.From.At), to = _land.Place(line.At);
            float wide = Mathf.Max(Mathf.Abs(from.x - to.x) * .9f, Mathf.Abs(from.z - to.z) * 1.5f);
            _rig.Fly((from + to) / 2 + Vector3.back * (wide * .06f), 0, Mathf.Clamp(wide * 1.25f + 500, 1000, CameraRig.Farthest));
        }

        private void Untrace()
        {
            _traced = null;
            Refresh();
        }

        /// <summary>그 부대의 이름과 보급. 싸움터에 있으면 그 싸움도 준다. 그런 부대가 없거나 보급이 없으면 null</summary>
        private (string Name, SupplyLine Line, Front Front)? Supplied(string id)
        {
            if (id == null) return null;
            if (_war.Armies.FirstOrDefault(a => a.Id == id) is Army army) return army.Troops == 0 ? ((string, SupplyLine, Front)?)null : (army.Name, _war.LineOf(army), null);
            foreach (Front front in _war.Fronts)
                if (front.Battle.ViewFor(_war.PlayerId).Unit(id) is KnownUnit unit && unit.Own?.Line != null) return (unit.Name, unit.Own.Line, front);
            return null;
        }

        private void DrawSupply()
        {
            _base?.Box.RemoveFromHierarchy();
            _gap?.Box.RemoveFromHierarchy();
            _base = _gap = null;
            var none = new WorldPoint[0];
            Route route = null;
            if (!(Supplied(_traced) is (_, SupplyLine line, _)) || (route = _war.RouteOf(line)) == null)
            {
                _traced = null;
                _atlas.Roads.Supply(none, none);
                return;
            }
            bool cut = line.State == Supply.Cut;
            WorldPoint stop = line.Block?.At ?? line.From.At;
            int at = !cut ? route.Line.Count - 1 : Enumerable.Range(0, route.Line.Count).OrderBy(i => route.Line[i].DistanceTo(stop)).First();
            _atlas.Roads.Supply(route.Line.Take(at + 1).ToList(), cut ? route.Line.Skip(at).ToList() : none);
            bool shut = cut && (line.Block == null || line.Block == line.From);
            _base = (Flag(shut ? Hud.Red : Hud.Green, $"{line.From.Name} · 보급 근거지", shut ? line.Why : cut ? $"{line.Block.Name}에서 끊겼습니다" : "보급이 이어져 있습니다"), line.From.At);
            if (cut && !shut) _gap = (Flag(Hud.Red, "보급 막힘", line.Why), line.Block.At);
        }

        private VisualElement Flag(Color color, string name, string about)
        {
            VisualElement box = Hud.Box(_atlas.Layer, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.backgroundColor = Hud.Ink;
            box.style.borderBottomWidth = 3;
            box.style.borderBottomColor = color;
            box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            Hud.Pad(box, 8, 2);
            Hud.Text(box, name, 13, color, true);
            Hud.Text(box, about, 11, Hud.Paper).style.marginTop = -3;
            return box;
        }

        /// <summary>싸움터에 있는 부대의 보급로를 보는 카드</summary>
        private Card SupplyCard((string Name, SupplyLine Line, Front Front) seen)
        {
            var card = new Card { Title = seen.Name + "의 보급로", Accent = seen.Line.State == Supply.Cut ? Hud.Red : Hud.Green, Lines = { $"{seen.Front.Place.Name}에서 싸우는 중입니다." } };
            KnownUnit unit = seen.Front.Battle.ViewFor(_war.PlayerId).Unit(_traced);
            card.Powers.Add(("병량", $"{unit.Own.Food:N0} ({unit.Own.Food / Combat.Upkeep(seen.Front.Data.Rules, unit.Troops, unit.Profile, unit.Supply)}턴)"));
            card.Lines.Add(Words.About(seen.Line));
            card.Rows.Add((null, new List<Choice>
            {
                new Choice { Text = "전장으로", Strong = true, Do = () =>
                {
                    Close();
                    if (seen.Front == _watched) _atlas.ToField(Field.Center(unit.Coord));
                    else Visit(seen.Front);
                } },
                new Choice { Text = "보급로 끄기", Do = () => Close() },
            }));
            return card;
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
        internal Vector2 Find(string name) => (_signs.Values.FirstOrDefault(s => s.Army.Officers[0].Name == name)?.Box ?? _threats.Values.First(t => t.Seen.Leader.Name == name).Box).worldBound.center;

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
            IReadOnlyList<Sighting> seen = _war.Sightings;
            foreach (string gone in _threats.Keys.Where(id => seen.All(s => s.ArmyId != id)).ToList())
            {
                _threats[gone].Box.RemoveFromHierarchy();
                _threats.Remove(gone);
            }
            const double Together = 60;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting sighting = seen[i];
                if (!_threats.TryGetValue(sighting.ArmyId, out Threat threat)) _threats[sighting.ArmyId] = threat = new Threat { Seen = sighting, From = sighting.At };
                if (sighting.At.DistanceTo(threat.Seen.At) > 1) (threat.From, threat.Moved) = (threat.At, 0);
                threat.Seen = sighting;
                threat.Place = seen.Take(i).Count(s => s.At.DistanceTo(sighting.At) < Together);
                threat.Box?.RemoveFromHierarchy();
                threat.Box = Draw(sighting);
            }
            if (_chosen != null && !_signs.ContainsKey(_chosen)) (_chosen, _aiming, _aim) = (null, false, null);
            if (_foe != null && !_threats.ContainsKey(_foe)) _foe = null;
            _atlas.Roads.March(armies.Where(a => !a.Camped).Select(a => a.Ahead), seen.Where(s => s.Ahead != null).Select(s => s.Ahead));
            DrawSupply();
            _card.Show(_chosen != null ? ArmyCard(_signs[_chosen].Army) : _foe != null ? FoeCard(_threats[_foe].Seen) : Supplied(_traced) is var traced && traced.HasValue ? SupplyCard(traced.Value) : null, open);
            _atlas.ShowList();
        }

        private WorldFaction Side(Sighting seen) => _war.Map.Factions.First(f => f.Id == seen.FactionId);

        private VisualElement Draw(Sighting seen)
        {
            WorldFaction side = Side(seen);
            bool coming = seen.Goal != null;
            return Plate(seen.Leader, seen.ArmyId == _foe ? Hud.Gold : Field.Parse(side.Color), $"{side.Name}군 {seen.Leader.Name}", coming ? $"{Korean.Toward(seen.Goal.Name)} {seen.Turns}턴 · 약 {seen.Troops:N0}" : $"{Words.Of(seen.Branch)} 약 {seen.Troops:N0}", coming ? Hud.Red : Hud.Dim);
        }

        private Card FoeCard(Sighting seen)
        {
            WorldFaction side = Side(seen);
            var card = new Card
            {
                Face = Art.Portrait(seen.Leader.PortraitKey), Title = $"{side.Name}군 {seen.Leader.Name}", Accent = Field.Parse(side.Color),
                Powers = { ("병과", Words.Of(seen.Branch)), ("병사", $"약 {seen.Troops:N0}") },
                Lines = { seen.Goal == null ? "어디로 가는지는 알 수 없습니다. 우리 땅으로 오는 길은 아닙니다." : $"{Korean.Toward(seen.Goal.Name)} 쳐들어오고 있습니다. {seen.Turns}턴 뒤 닿습니다." },
            };
            if (seen.Goal == null) return card;
            card.Powers.Add(("닿기까지", $"{seen.Turns}턴"));
            card.Lines.Add($"{seen.Goal.Name}: {Words.Guard(_war.HoldAt(seen.Goal.Id))}");
            card.Lines.Add(seen.Goal is WorldCity ? "적이 닿으면 이 도시에서 쉬던 장수들이 나와 맞섭니다. 일하는 장수는 나오지 못합니다." : "적이 닿으면 이곳에 머무는 부대와 수비병이 지킵니다.");
            var orders = new List<Choice>();
            if (CanReinforce(seen.Goal)) orders.Add(new Choice { Text = $"{seen.Goal.Name}에 부대 보내기", Strong = true, Do = () => Reinforce(seen.Goal) });
            orders.Add(new Choice { Text = $"{seen.Goal.Name} 보기", Do = () => _rig.Fly(_land.Place(seen.Goal.At) + Vector3.back * 26, 0, Mathf.Clamp(_rig.Distance, 500, 1400)) });
            card.Rows.Add((null, orders));
            return card;
        }

        private VisualElement Draw(Army army) => Plate(army.Officers[0], army.Id == _chosen ? Hud.Gold : Hud.Blue, army.Name,
            (army.Troops > 0 ? $"{Words.Of(army.Branch)} {army.Troops:N0} · " : "") + (army.Camped ? "머묾" : $"{army.TurnsLeft}턴"), army.Returning ? Hud.Dim : Hud.Gold, _war.LineOf(army)?.State ?? Supply.None);

        private VisualElement Plate(Officer leader, Color edge, string name, string about, Color color, Supply supply = Supply.None)
        {
            VisualElement box = Hud.Box(_atlas.Layer, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = Hud.Ink;
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = edge;
            box.style.paddingRight = 7;
            box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
            Hud.Portrait(box, Art.Portrait(leader.PortraitKey), 30).style.marginRight = 6;
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            box.Add(words);
            VisualElement top = Hud.Row(words);
            top.pickingMode = PickingMode.Ignore;
            Hud.Text(top, name, 12, Hud.Paper, true);
            Hud.SupplyMark(top, supply);
            Hud.Text(words, about, 11, color).style.marginTop = -3;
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
                if (_war.LineOf(army) is SupplyLine line)
                {
                    bool seen = _traced == army.Id;
                    card.Rows.Add((Words.About(line), new List<Choice> { new Choice { Text = seen ? "보급로 끄기" : "보급로 보기", Chosen = seen, Do = () =>
                    {
                        if (seen) Untrace();
                        else Trace(army.Id);
                    } } }));
                }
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
                + (plan.Line != null && (hostile || _aim is WorldPost) ? "\n" + Words.Ahead(plan.Line) : "") + (hostile ? "\n" + Words.Guard(_war.HoldAt(_aim.Id)) : ""), new List<Choice>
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
            foreach ((VisualElement box, WorldPoint at) in new[] { _base, _gap }.Where(f => f.HasValue).Select(f => f.Value))
                if (_hud.Follow(camera, box, _land.Place(at), out _, out Vector2 p)) box.style.top = Mathf.Round(p.y - 44);
            foreach (Threat threat in _threats.Values)
            {
                threat.Moved = Mathf.MoveTowards(threat.Moved, 1, Time.unscaledDeltaTime * 1.2f);
                if (_hud.Follow(camera, threat.Box, _land.Place(threat.At), out _, out Vector2 p)) threat.Box.style.top = Mathf.Round(p.y - 8 - 38 * threat.Place);
            }
        }
    }
}
