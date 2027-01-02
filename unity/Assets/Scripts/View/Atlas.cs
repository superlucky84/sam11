using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>멀리서 본 전국 지도에 성과 나라의 이름, 세력 목록을 놓는다 (RQ-34).</summary>
    public sealed class Atlas
    {
        private sealed class Sign
        {
            public VisualElement Box;
            public Vector3 At;
            /// <summary>그 자리에서 화면 위로 띄우는 길이</summary>
            public float Lift;
            public WorldFaction Faction;
            public WorldCity City;
            /// <summary>관문이나 항구면 그 길목. 성이나 나라의 이름이면 null</summary>
            public WorldPost Post;
            /// <summary>길목의 이름. 멀리서는 감추고 표시만 남긴다.</summary>
            public Label Name;
            public VisualElement Mark;
            /// <summary>이름 옆의 [전투 중]이나 [연습]</summary>
            public Label War;
        }

        private readonly WorldMap _map;
        private readonly Domain _domain;
        private readonly Continent _land;
        private readonly Realm _realm;
        private readonly Hud _hud;
        private readonly CameraRig _rig;
        /// <summary>땅 위의 층. 그 가운데 _names에는 도시, 길목, 나라의 이름만 놓아 부대의 표지판 아래에 깔린다.</summary>
        private readonly VisualElement _layer, _names, _list, _rows;
        private readonly Pane _card;
        private readonly List<Sign> _signs = new List<Sign>();
        private readonly List<Castle> _castles = new List<Castle>();
        private readonly Passage _ways;
        private readonly Roads _roads;
        private readonly List<Outpost> _outposts = new List<Outpost>();
        private readonly List<Sign> _posts = new List<Sign>();
        private WorldPost _post;
        private WorldFaction _chosen;
        /// <summary>왼쪽 목록. 정보창이 그 아래에 뜬다.</summary>
        internal VisualElement List => _list;

        /// <summary>목록에서 보고 있는 것: 내 도시, 내 부대, 세력</summary>
        private int _tab;

        public bool Wide { get; private set; }

        /// <summary>땅 위의 이름표를 놓는 층</summary>
        internal VisualElement Layer => _layer;

        /// <summary>목록의 [도시]와 [부대]에 놓을 것을 만든다.</summary>
        internal Func<IEnumerable<Entry>> Own = Enumerable.Empty<Entry>, Armies = Enumerable.Empty<Entry>;

        /// <summary>도시와 길목의 카드에 지키는 병사를 적고 부대를 보내는 단추를 놓는다.</summary>
        internal Action<Card, WorldPlace> Offer = (card, place) => { };
        /// <summary>그곳에서 내 싸움이 벌어지고 있는지와, 남끼리 싸우고 있는지 (규칙서 RL-457)</summary>
        private readonly Func<string, bool> _fought, _rumored;
        /// <summary>군주의 얼굴</summary>
        internal Func<WorldFaction, Texture2D> Face = faction => null;

        internal Roads Roads => _roads;

        /// <summary>전장이 펼쳐져 있는지</summary>
        internal bool Fighting => _battleId != null;

        /// <summary>전투를 재생하는 중이라 명령을 받지 않는지</summary>
        internal bool Busy;

        /// <summary>고른 전장을 그 세력으로 연습한다 (규칙서 RL-118).</summary>
        internal Action<BattleSite, string> Begin = (site, side) => { };

        /// <param name="home">전장의 성. 멀어지면 다른 성과 함께 커진다. 관문에서 싸우면 null</param>
        /// <param name="gate">전장의 관문. 성에서 싸우면 null</param>
        /// <param name="battleId">전장이 펼쳐진 도시나 길목. 전국 지도만 세웠으면 null</param>
        /// <param name="fought">그곳에서 내 싸움이 벌어지고 있는지</param>
        /// <param name="rumored">그곳에서 남끼리 싸우고 있는지</param>
        /// <param name="lots">시설을 짓는 땅이 있는 도시면 그 땅, 아니면 null</param>
        public Atlas(WorldMap map, Passage ways, Domain domain, Continent land, Realm realm, Hud hud, CameraRig rig, Art art, Transform parent, Castle home, Outpost gate, string battleId,
            Func<string, bool> fought, Func<string, bool> rumored, Func<WorldCity, CityLand> lots)
        {
            _fought = fought;
            _rumored = rumored;
            _map = map;
            _ways = ways;
            _domain = domain;
            _land = land;
            _realm = realm;
            _hud = hud;
            _rig = rig;
            _layer = Hud.Box(hud.Root, 0, 0, 0, 0);
            _layer.pickingMode = PickingMode.Ignore;
            _layer.SendToBack();
            _names = Hud.Box(_layer, 0, 0, 0, 0);
            _names.pickingMode = PickingMode.Ignore;

            _roads = new Roads(ways, land, parent);
            foreach (WorldPost post in map.Posts)
                _outposts.Add(post.Id == battleId ? gate : new Outpost(map, post, land, art, parent));
            if (home != null) _castles.Add(home);
            _battleId = battleId;
            foreach (WorldCity city in map.Cities)
                if (city.Id != battleId) _castles.Add(new Castle(map, city, land, art, parent, lots(city)));
            Name();

            _list = Hud.Box(hud.Root, 16, Hud.BarHeight + 10, null, null);
            _list.style.width = 212;
            _list.style.backgroundColor = Hud.Thick;
            Hud.Pad(_list, 6, 6);
            _rows = new VisualElement();
            _card = new Pane(hud, hud.CardSpot, _list);
            ShowList();
            // 싸움이 없으면 처음부터 전국 지도다.
            Show(battleId == null);
        }

        private readonly string _battleId;

        /// <summary>도시와 길목, 나라의 이름을 지금의 주인에 맞춰 놓는다.</summary>
        private void Name()
        {
            _names.Clear();
            _signs.Clear();
            _posts.Clear();
            foreach (WorldPost post in _map.Posts) _posts.Add(PostSign(post));
            foreach (WorldCity city in _map.Cities) _signs.Add(CitySign(city, _map.Factions.First(f => f.Id == city.FactionId)));
            foreach (KeyValuePair<WorldFaction, (Vector3 At, float Lift)> spot in NameSpots(_map, _land, _realm)) _signs.Add(FactionSign(spot.Key, spot.Value.At, spot.Value.Lift));
            ShowWars();
        }

        /// <summary>남의 땅의 주인이 바뀌었다. 지도의 색과 이름을 다시 맞춘다.</summary>
        internal void Recolor()
        {
            Choose(null, null);
            _realm.Recolor();
            Name();
            ShowList();
        }

        private static Label WarMark(VisualElement box)
        {
            Label mark = Hud.Text(box, "", 10, Hud.Gold, true);
            mark.style.marginLeft = 5;
            mark.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .95f), offset = new Vector2(1, 1), blurRadius = 3 };
            return mark;
        }

        /// <summary>싸우는 중이거나 연습할 수 있는 곳이면 이름 옆에 적는다. 싸움이 벌어지거나 끝날 때마다 부른다.</summary>
        internal void ShowWars()
        {
            foreach (Sign sign in _signs.Concat(_posts).Where(s => s.War != null))
            {
                string id = sign.City?.Id ?? sign.Post.Id;
                bool fighting = id == _battleId || _fought(id), rumored = !fighting && _rumored(id);
                sign.War.text = fighting ? "전투 중" : rumored ? "남의 싸움" : "연습";
                sign.War.style.color = fighting ? Hud.Gold : rumored ? new Color(.80f, .78f, .72f) : new Color(1, .62f, .45f);
                sign.War.style.display = fighting || rumored || Battles.At(id) != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>그곳에 고를 수 있는 전장이 있으면 카드에 단추를 놓는다.</summary>
        internal void OfferBattle(Card card, string placeId)
        {
            BattleSite site = Battles.At(placeId);
            if (site == null) return;
            card.Rows.Add(($"연습: {site.Name} — 나라와 따로 치르는 가상의 싸움입니다. 하던 판은 그대로 기다립니다.",
                site.Sides.Select(side => new Choice { Text = side.Text, Do = () => Begin(site, side.FactionId) }).ToList()));
        }

        private Sign CitySign(WorldCity city, WorldFaction faction)
        {
            VisualElement box = Hud.Box(_names, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = new Color(.055f, .045f, .038f, .72f);
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = Field.Parse(faction.Color);
            box.style.translate = new Translate(Length.Percent(-50), 8);
            Hud.Pad(box, 5, 1);
            Hud.Text(box, city.Name, 12, Hud.Paper, true);
            return new Sign { Box = box, At = _land.Place(city.At), City = city, Faction = faction, War = WarMark(box) };
        }

        private Sign PostSign(WorldPost post)
        {
            WorldFaction faction = Owner(post);
            bool pass = post.Kind == PostKind.Pass;
            VisualElement box = Hud.Box(_names, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.translate = new Translate(Length.Percent(-50), 6);
            Label mark = Hud.Text(box, pass ? "關" : "港", 10, Color.white, true);
            mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.style.backgroundColor = Color.Lerp(Field.Parse(faction.Color), Color.black, .2f);
            mark.style.borderTopWidth = mark.style.borderBottomWidth = mark.style.borderLeftWidth = mark.style.borderRightWidth = 1;
            Color rim = pass ? new Color(1, .86f, .50f, .95f) : new Color(.62f, .86f, 1, .95f);
            mark.style.borderTopColor = mark.style.borderBottomColor = mark.style.borderLeftColor = mark.style.borderRightColor = rim;
            Label name = Hud.Text(box, post.Name, 11, pass ? new Color(1, .93f, .74f) : new Color(.82f, .93f, 1), true);
            name.style.marginLeft = 3;
            name.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .95f), offset = new Vector2(1, 1), blurRadius = 3 };
            return new Sign { Box = box, At = _land.Place(post.At), Faction = faction, Post = post, Name = name, Mark = mark, War = WarMark(box) };
        }

        private WorldFaction Owner(WorldPost post) => _map.Factions.First(f => f.Id == post.FactionId);

        /// <summary>나라 이름의 글자 크기. 큰 나라일수록 크다.</summary>
        public static int NameSize(WorldMap map, WorldFaction faction)
        {
            int cities = map.Cities.Count(c => c.FactionId == faction.Id);
            return cities >= 7 ? 27 : cities >= 3 ? 22 : 17;
        }

        /// <summary>이름이 화면에서 차지하는 너비와 높이 (어림)</summary>
        public static Vector2 NameRoom(WorldMap map, WorldFaction faction)
        {
            int size = NameSize(map, faction);
            return new Vector2(size + 15 + faction.Name.Length * size * 1.3f, size + 9);
        }

        public static Vector2 NameRoom(WorldCity city) => new Vector2(13 + city.Name.Length * 12, 18);

        /// <summary>성의 자리에서 도시 이름의 가운데까지. 이름은 성 아래에 있다.</summary>
        public const float CityLift = -17;

        /// <summary>
        /// 나라 이름의 자리와 화면 위로 띄우는 길이를 큰 나라부터 정한다.
        /// 땅의 넉넉한 곳에 두되, 끝까지 물러나서 볼 때 다른 이름과 겹치면 제 성의 위나 아래로 옮긴다.
        /// </summary>
        public static Dictionary<WorldFaction, (Vector3 At, float Lift)> NameSpots(WorldMap map, Continent land, Realm realm)
        {
            // 끝까지 물러난 시점(내려다보는 각도 69°, 시야각 34°, 높이 900인 화면)에서 보이는 자리
            Vector3 middle = Middle(map, land);
            Rect Around(Vector3 at, float lift, Vector2 room)
            {
                float north = at.z - middle.z, scale = 900 / (2 * Mathf.Tan(17 * Mathf.Deg2Rad) * (CameraRig.Farthest + north * Mathf.Cos(69 * Mathf.Deg2Rad)));
                room += Vector2.one * 4;
                return new Rect(new Vector2((at.x - middle.x) * scale, -north * Mathf.Sin(69 * Mathf.Deg2Rad) * scale - lift) - room / 2, room);
            }
            float Shared(Rect a, Rect b) =>
                Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

            List<Rect> taken = map.Cities.Select(c => Around(land.Place(c.At), CityLift, NameRoom(c))).ToList();
            List<(Vector3 At, float Lift)> Choices(WorldFaction faction)
            {
                List<Vector3> castles = map.Cities.Where(c => c.FactionId == faction.Id).Select(c => land.Place(c.At)).ToList();
                var choices = new List<(Vector3, float)>();
                foreach (float gap in new[] { 18, -28, 8, 30, -36, 42, -46 }) choices.AddRange(castles.Select(c => (c, gap + Mathf.Sign(gap) * NameRoom(map, faction).y / 2)));
                // 도시가 하나뿐이면 땅이 좁아, 성 가까이에 자리가 없을 때만 떨어뜨린다.
                choices.Insert(castles.Count == 1 ? choices.Count : 0, (realm.Heart(faction), 0));
                return choices;
            }
            float Crowd(WorldFaction faction, (Vector3 At, float Lift) spot) => taken.Sum(t => Shared(t, Around(spot.At, spot.Lift, NameRoom(map, faction))));

            var spots = new Dictionary<WorldFaction, (Vector3, float)>();
            // 큰 나라부터, 크기가 같으면 놓을 곳이 적은 나라부터 정한다.
            foreach ((WorldFaction faction, List<(Vector3, float)> choices) in Standing(map).Select(f => (f, Choices(f))).ToList()
                         .OrderByDescending(x => map.Cities.Count(c => c.FactionId == x.f.Id)).ThenBy(x => x.Item2.Count(c => Crowd(x.f, c) == 0)).ToList())
            {
                (Vector3 At, float Lift) best = choices.OrderBy(c => Crowd(faction, c)).First();
                spots[faction] = best;
                taken.Add(Around(best.At, best.Lift, NameRoom(map, faction)));
            }
            return spots;
        }

        /// <summary>도시가 하나라도 남은 나라</summary>
        public static IEnumerable<WorldFaction> Standing(WorldMap map) => map.Factions.Where(f => map.Cities.Any(c => c.FactionId == f.Id));

        private Sign FactionSign(WorldFaction faction, Vector3 at, float lift)
        {
            int size = NameSize(_map, faction);
            VisualElement box = Hud.Box(_names, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            Label seal = Hud.Text(box, faction.Hanja, size - 3, Color.white, true);
            seal.style.backgroundColor = Color.Lerp(Field.Parse(faction.Color), Color.black, .28f);
            seal.style.width = seal.style.height = size + 9;
            seal.style.unityTextAlign = TextAnchor.MiddleCenter;
            seal.style.marginRight = 6;
            seal.style.borderTopWidth = seal.style.borderBottomWidth = seal.style.borderLeftWidth = seal.style.borderRightWidth = 1;
            seal.style.borderTopColor = seal.style.borderBottomColor = seal.style.borderLeftColor = seal.style.borderRightColor = new Color(1, .92f, .75f, .75f);
            Label name = Hud.Text(box, faction.Name, size, new Color(1, .97f, .90f), true);
            name.style.letterSpacing = size * .35f;
            name.style.textShadow = new TextShadow { color = new Color(0, 0, 0, .95f), offset = new Vector2(1, 2), blurRadius = 5 };
            return new Sign { Box = box, At = at, Lift = lift, Faction = faction };
        }

        /// <summary>도시가 모두 화면에 들어오는 가운데. 왼쪽 목록과 비스듬한 시점 때문에 조금 비켜 잡는다.</summary>
        public static Vector3 Middle(WorldMap map, Continent land)
        {
            var from = new WorldPoint(map.Cities.Min(c => c.At.X) - 1800, map.Cities.Min(c => c.At.Z) - 500);
            return (land.Place(from) + land.Place(new WorldPoint(map.Cities.Max(c => c.At.X), map.Cities.Max(c => c.At.Z)))) / 2;
        }

        // ── 조작 ─────────────────────────────

        /// <summary>전장과 전국 지도를 오간다. 싸움이 없으면 내 도시와 전국을 오간다.</summary>
        public void Toggle()
        {
            if (_battleId == null && _rig.Goal.Distance > PostNames) _rig.Fly(_rig.Home, 0, CityDesk.Visit);
            else if (_battleId != null && Wide) ToField(_rig.Home);
            else _rig.Fly(_rig.Whole, 0, CameraRig.Farthest);
        }

        /// <summary>그 도시나 길목의 자리</summary>
        public Vector3 Find(string name) => _signs.Concat(_posts).First(s => (s.City?.Name ?? s.Post?.Name) == name).At;

        public void ToField(Vector3 focus) => _rig.Fly(focus, -14, 122);

        /// <summary>그 자리에 이름이 보이는 도시. 없으면 null</summary>
        public WorldCity CityAt(Vector2 panel) =>
            _signs.FirstOrDefault(s => s.City != null && s.Box.resolvedStyle.display != DisplayStyle.None && s.Box.worldBound.Contains(panel))?.City;

        /// <summary>그 자리에 이름이나 성이 보이는 도시. 없으면 null</summary>
        public WorldCity CityAt(Vector2 panel, Vector3? ground)
        {
            WorldCity named = CityAt(panel);
            if (named != null || !ground.HasValue) return named;
            WorldPoint at = _land.ToMap(ground.Value);
            return _map.Cities.FirstOrDefault(c => c.At.DistanceTo(at) < Castle.Radius * 1.2f * Castle.Scale(_rig.Distance));
        }

        /// <summary>그 자리에 이름이나 모델이 보이는 도시나 길목. 없으면 null</summary>
        public WorldPlace PlaceAt(Vector2 panel, Vector3? ground) => (WorldPlace)CityAt(panel) ?? PostAt(panel, ground) ?? (WorldPlace)CityAt(panel, ground);

        /// <summary>지도에서 누른 곳. 성의 이름을 누르면 그 성, 땅을 누르면 그 땅을 지배하는 나라를 고른다.</summary>
        public void Tap(Vector2 panel, Vector3? ground)
        {
            WorldPost post = PostAt(panel, ground);
            if (post != null)
            {
                Choose(post == _post ? null : post);
                return;
            }
            Sign sign = _signs.Where(s => s.Box.resolvedStyle.display != DisplayStyle.None && s.Box.worldBound.Contains(panel)).OrderBy(s => s.City == null).FirstOrDefault();
            WorldCity city = sign?.City ?? (sign == null && ground.HasValue ? _domain.At(_land.ToMap(ground.Value)) : null);
            WorldFaction faction = sign?.Faction ?? _map.Factions.FirstOrDefault(f => f.Id == city?.FactionId);
            Choose(faction == _chosen && city == null ? null : faction, city);
        }

        /// <summary>그 자리에 이름이나 모델이 보이는 길목. 없으면 null</summary>
        private WorldPost PostAt(Vector2 panel, Vector3? ground)
        {
            Sign sign = _posts.FirstOrDefault(s => s.Box.resolvedStyle.display != DisplayStyle.None && s.Box.worldBound.Contains(panel));
            if (sign != null || !ground.HasValue) return sign?.Post;
            WorldPoint at = _land.ToMap(ground.Value);
            return _map.Posts.FirstOrDefault(p => p.At.DistanceTo(at) < 11 * Castle.Scale(_rig.Distance));
        }

        /// <summary>길목을 골라 어디를 잇는지, 막히면 얼마나 돌아가는지 보여 준다 (RL-808).</summary>
        private void Choose(WorldPost post)
        {
            Choose(null, null);
            if (post == null) return;
            _post = post;
            List<Road> roads = _ways.Roads.Where(r => r.Route.Posts.Contains(post)).OrderBy(r => r.Route.Length).ToList();
            _roads.Choose(roads.Select(r => r.Route));
            Road main = roads[0];
            Route around = _ways.Between(main.From, main.To, post);
            string pair = $"{main.From.Name}에서 {Korean.Toward(main.To.Name)}";
            var card = new Card
            {
                Title = $"{post.Name} ({post.Hanja})", Accent = Field.Parse(Owner(post).Color),
                Powers = { ("길목", post.Kind == PostKind.Pass ? "관문" : "항구"), ("주인", Owner(post).Name), ("딸린 도시", post.City.Name) },
                Lines =
                {
                    post.Kind == PostKind.Pass ? "높은 산줄기를 넘는 고개입니다. 이곳이 아니면 산을 넘지 못합니다." : "큰 강을 건너는 배가 드나듭니다. 이곳이 아니면 배를 타지 못합니다.",
                    around == null ? $"막히면 {pair} 갈 길이 없습니다." : $"막히면 {pair} {around.Length / main.Route.Length:0.0}배 먼 길로 돌아가야 합니다.",
                    "지나는 길: " + string.Join(", ", roads.Select(r => $"{r.From.Name}–{r.To.Name}")),
                },
            };
            Offer(card, post);
            OfferBattle(card, post.Id);
            _card.Show(card, true);
        }

        public bool Cancel()
        {
            if (_post != null)
            {
                Choose(null, null);
                return true;
            }
            if (_chosen == null) return false;
            Choose(null, null);
            return true;
        }

        private void Choose(WorldFaction faction, WorldCity city)
        {
            if (faction != _chosen) _realm.Choose(faction);
            _chosen = faction;
            _post = null;
            _roads.Choose(_ways.Roads.Where(r => r.From == city || r.To == city).Select(r => r.Route));
            ShowList();
            if (faction == null)
            {
                _card.Close();
                return;
            }
            List<string> cities = _map.Cities.Where(c => c.FactionId == faction.Id).Select(c => c.Name).ToList();
            var card = new Card
            {
                Face = Face(faction), Title = faction.Name + "군", Accent = Field.Parse(faction.Color),
                Powers = { ("도시", cities.Count.ToString()), ("지배하는 땅", $"{_realm.Share(faction) * 100:0}%") },
                Lines = { string.Join(", ", cities) },
            };
            if (city != null)
            {
                card.Lines.Insert(0, $"{city.Name}({city.Hanja})의 땅" + (city.Then == null ? "" : $". 이때의 이름은 {city.Then}입니다."));
                card.Lines.Add("이웃: " + string.Join(", ", _ways.Roads.Where(r => r.From == city || r.To == city).OrderBy(r => r.Route.Length)
                    .Select(r => r.Other(city).Name + (r.Route.Posts.Count == 0 ? "" : $"({string.Join("·", r.Route.Posts.Select(p => p.Name))})"))));
                Offer(card, city);
                OfferBattle(card, city.Id);
            }
            _card.Show(card, true);
        }

        /// <summary>왼쪽 목록. [도시], [부대], [세력]을 오간다 (RQ-32).</summary>
        public void ShowList()
        {
            _list.Clear();
            VisualElement head = Hud.Row(_list);
            head.style.marginBottom = 5;
            void Tab(string name, int tab) => Hud.Press(head, new Choice { Text = name, Chosen = _tab == tab, Do = () =>
            {
                _tab = tab;
                ShowList();
            } });
            List<Entry> own = Own().ToList(), armies = Armies().ToList();
            Tab($"도시 {own.Count}", 0);
            Tab($"부대 {armies.Count}", 1);
            Tab($"세력 {Standing(_map).Count()}", 2);
            _rows.Clear();
            _list.Add(_rows);
            if (_tab < 2)
            {
                foreach (Entry entry in _tab == 0 ? own : armies) _rows.Add(Hud.Item(entry));
                if (_tab == 1 && armies.Count == 0) Hud.Text(_rows, "나가 있는 부대가 없습니다.", 11, Hud.Dim);
                return;
            }
            foreach ((WorldFaction faction, int cities) in Standing(_map).Select(f => (f, _map.Cities.Count(c => c.FactionId == f.Id))).OrderByDescending(x => x.Item2))
            {
                var row = new Button(() =>
                {
                    bool again = faction == _chosen;
                    Choose(again ? null : faction, null);
                    if (!again) _rig.Look(_signs.First(s => s.City == null && s.Faction == faction).At);
                }) { name = faction.Name };
                Hud.Dress(row, false, faction == _chosen);
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginRight = 0;
                row.style.marginBottom = 1;
                row.style.borderLeftWidth = 6;
                row.style.borderLeftColor = Field.Parse(faction.Color);
                Hud.Pad(row, 8, 1);
                Hud.Text(row, faction.Name, 13, Hud.Paper, true).style.flexGrow = 1;
                Hud.Text(row, $"도시 {cities}", 11, Hud.Dim);
                _rows.Add(row);
            }
        }

        /// <summary>이보다 멀면 길목의 이름을 감추고 표시만 남긴다.</summary>
        private const float PostNames = 5200;

        private void Show(bool wide)
        {
            Wide = wide;
            _hud.ShowBattle(!wide);
            _roads.Show(wide);
            _list.style.display = _card.Box.style.display = _layer.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Update(Camera camera)
        {
            float distance = _rig.Distance;
            if (_rig.Away != Wide) Show(!Wide);
            foreach (Castle castle in _castles) castle.Follow(distance);
            foreach (Outpost outpost in _outposts) outpost.Follow(distance);
            _roads.Follow(distance);
            if (!Wide) return;
            bool named = distance < PostNames;
            foreach (Sign sign in _posts)
            {
                if (!_hud.Follow(camera, sign.Box, sign.At + Vector3.back * (34 * Castle.Scale(distance) / Castle.Grown), out _, out Vector2 at)) continue;
                sign.Box.style.top = Mathf.Round(at.y);
                sign.Name.style.display = named || sign.Post == _post ? DisplayStyle.Flex : DisplayStyle.None;
                sign.War.style.fontSize = named ? 10 : 9;
                sign.Mark.style.fontSize = named ? 10 : 1;
                sign.Mark.style.width = sign.Mark.style.height = named ? 16 : 8;
            }
            float names = Mathf.InverseLerp(900, 1500, distance);
            // 가까이서는 도시 이름이 성을 가리지 않게 남쪽 성벽 아래로 내린다.
            Vector3 below = Vector3.back * (Castle.Radius * 1.25f * Castle.Scale(distance) * Mathf.InverseLerp(4200, 1100, distance));
            foreach (Sign sign in _signs)
            {
                if (!_hud.Follow(camera, sign.Box, sign.City == null ? sign.At : sign.At + below, out _, out Vector2 p)) continue;
                sign.Box.style.top = Mathf.Round(p.y - sign.Lift);
                if (sign.City == null) sign.Box.style.opacity = names;
            }
        }
    }
}
