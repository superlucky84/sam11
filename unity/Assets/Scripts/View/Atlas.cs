using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>멀리서 본 전국 지도에 성과 나라의 이름, 세력 목록을 놓는다 (RQ-34).</summary>
    public sealed class Atlas
    {
        /// <summary>이보다 멀면 전투 화면 대신 전국 지도를 조작한다.</summary>
        private const float From = 620;

        private sealed class Sign
        {
            public VisualElement Box;
            public Vector3 At;
            /// <summary>그 자리에서 화면 위로 띄우는 길이</summary>
            public float Lift;
            public WorldFaction Faction;
            public WorldCity City;
        }

        private readonly WorldMap _map;
        private readonly Domain _domain;
        private readonly Continent _land;
        private readonly Realm _realm;
        private readonly Hud _hud;
        private readonly CameraRig _rig;
        private readonly VisualElement _layer, _list, _card, _back;
        private readonly List<Sign> _signs = new List<Sign>();
        private readonly List<Transform> _castles = new List<Transform>();
        private WorldFaction _chosen;

        public bool Wide { get; private set; }

        /// <param name="home">전장의 성. 멀어지면 다른 성과 함께 커진다.</param>
        public Atlas(WorldMap map, Domain domain, Continent land, Realm realm, Hud hud, CameraRig rig, Art art, Transform parent, Transform home, string battleCityId)
        {
            _map = map;
            _domain = domain;
            _land = land;
            _realm = realm;
            _hud = hud;
            _rig = rig;
            _layer = Hud.Box(hud.Root, 0, 0, 0, 0);
            _layer.pickingMode = PickingMode.Ignore;
            _layer.SendToBack();

            _castles.Add(home);
            foreach (WorldCity city in map.Cities)
            {
                WorldFaction faction = map.Factions.First(f => f.Id == city.FactionId);
                if (city.Id != battleCityId) _castles.Add(Raise(city, art, parent));
                _signs.Add(CitySign(city, faction, city.Id == battleCityId));
            }
            foreach (KeyValuePair<WorldFaction, (Vector3 At, float Lift)> spot in NameSpots(map, land, realm)) _signs.Add(FactionSign(spot.Key, spot.Value.At, spot.Value.Lift));

            _list = Hud.Box(hud.Root, 16, Hud.BarHeight + 10, null, null);
            _list.style.width = 176;
            _list.style.backgroundColor = Hud.Thick;
            Hud.Pad(_list, 6, 6);
            _card = Hud.Box(hud.Root, 206, null, null, 16);
            _back = Hud.Box(hud.Root, null, null, 16, 16);
            Hud.Press(_back, new Choice { Text = "전장으로 (M)", Strong = true, Do = Toggle }).style.fontSize = 16;
            ShowList();
            Show(false);
        }

        private Transform Raise(WorldCity city, Art art, Transform parent)
        {
            var castle = new GameObject(city.Name);
            castle.transform.SetParent(parent, false);
            castle.transform.SetPositionAndRotation(_land.Place(city.At), Quaternion.Euler(0, 90, 0));
            castle.AddComponent<MeshFilter>().sharedMesh = art.Mesh("castle");
            var renderer = castle.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.Building;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return castle.transform;
        }

        private Sign CitySign(WorldCity city, WorldFaction faction, bool fighting)
        {
            VisualElement box = Hud.Box(_layer, 0, 0, null, null);
            box.pickingMode = PickingMode.Ignore;
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = new Color(.055f, .045f, .038f, .72f);
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = Field.Parse(faction.Color);
            box.style.translate = new Translate(Length.Percent(-50), 8);
            Hud.Pad(box, 5, 1);
            Hud.Text(box, city.Name, 12, Hud.Paper, true);
            if (fighting) Hud.Text(box, "전투 중", 10, Hud.Gold, true).style.marginLeft = 5;
            return new Sign { Box = box, At = _land.Place(city.At), City = city, Faction = faction };
        }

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
                foreach (float gap in new[] { 18, -28, 8, 30, -36 }) choices.AddRange(castles.Select(c => (c, gap + Mathf.Sign(gap) * NameRoom(map, faction).y / 2)));
                // 도시가 하나뿐이면 땅이 좁아, 성 가까이에 자리가 없을 때만 떨어뜨린다.
                choices.Insert(castles.Count == 1 ? choices.Count : 0, (realm.Heart(faction), 0));
                return choices;
            }
            float Crowd(WorldFaction faction, (Vector3 At, float Lift) spot) => taken.Sum(t => Shared(t, Around(spot.At, spot.Lift, NameRoom(map, faction))));

            var spots = new Dictionary<WorldFaction, (Vector3, float)>();
            // 큰 나라부터, 크기가 같으면 놓을 곳이 적은 나라부터 정한다.
            foreach ((WorldFaction faction, List<(Vector3, float)> choices) in map.Factions.Select(f => (f, Choices(f))).ToList()
                         .OrderByDescending(x => map.Cities.Count(c => c.FactionId == x.f.Id)).ThenBy(x => x.Item2.Count(c => Crowd(x.f, c) == 0)).ToList())
            {
                (Vector3 At, float Lift) best = choices.OrderBy(c => Crowd(faction, c)).First();
                spots[faction] = best;
                taken.Add(Around(best.At, best.Lift, NameRoom(map, faction)));
            }
            return spots;
        }

        private Sign FactionSign(WorldFaction faction, Vector3 at, float lift)
        {
            int size = NameSize(_map, faction);
            VisualElement box = Hud.Box(_layer, 0, 0, null, null);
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
            var from = new WorldPoint(map.Cities.Min(c => c.At.X) - 500, map.Cities.Min(c => c.At.Z) - 440);
            return (land.Place(from) + land.Place(new WorldPoint(map.Cities.Max(c => c.At.X), map.Cities.Max(c => c.At.Z)))) / 2;
        }

        // ── 조작 ─────────────────────────────

        /// <summary>전장과 전국 지도를 오간다.</summary>
        public void Toggle()
        {
            if (Wide) ToField(_rig.Home);
            else _rig.Fly(_rig.Whole, 0, CameraRig.Farthest);
        }

        public void ToField(Vector3 focus) => _rig.Fly(focus, -14, 122);

        /// <summary>지도에서 누른 곳. 성의 이름을 누르면 그 성, 땅을 누르면 그 땅을 지배하는 나라를 고른다.</summary>
        public void Tap(Vector2 panel, Vector3? ground)
        {
            Sign sign = _signs.Where(s => s.Box.resolvedStyle.display != DisplayStyle.None && s.Box.worldBound.Contains(panel)).OrderBy(s => s.City == null).FirstOrDefault();
            WorldCity city = sign?.City ?? (sign == null && ground.HasValue ? _domain.At(_land.ToMap(ground.Value)) : null);
            WorldFaction faction = sign?.Faction ?? _map.Factions.FirstOrDefault(f => f.Id == city?.FactionId);
            Choose(faction == _chosen && city == null ? null : faction, city);
        }

        public bool Cancel()
        {
            if (_chosen == null) return false;
            Choose(null, null);
            return true;
        }

        private void Choose(WorldFaction faction, WorldCity city)
        {
            if (faction != _chosen) _realm.Choose(faction);
            _chosen = faction;
            ShowList();
            _card.Clear();
            if (faction == null) return;
            List<string> cities = _map.Cities.Where(c => c.FactionId == faction.Id).Select(c => c.Name).ToList();
            var card = new Card
            {
                Face = faction.LordId == null ? null : Art.Portrait(faction.LordId), Title = faction.Name + "군", Accent = Field.Parse(faction.Color),
                Powers = { ("도시", cities.Count.ToString()), ("지배하는 땅", $"{_realm.Share(faction) * 100:0}%") },
                Lines = { string.Join(", ", cities) },
            };
            if (city != null) card.Lines.Insert(0, $"{city.Name}({city.Hanja})의 땅");
            _card.Add(Hud.Build(card));
        }

        private void ShowList()
        {
            _list.Clear();
            Hud.Text(_list, $"{_map.Year}년 세력 {_map.Factions.Count}", 13, Hud.Gold, true).style.marginBottom = 5;
            foreach ((WorldFaction faction, int cities) in _map.Factions.Select(f => (f, _map.Cities.Count(c => c.FactionId == f.Id))).OrderByDescending(x => x.Item2))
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
                _list.Add(row);
            }
        }

        private void Show(bool wide)
        {
            Wide = wide;
            _hud.ShowBattle(!wide);
            _list.style.display = _card.style.display = _back.style.display = _layer.style.display = wide ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Update(Camera camera)
        {
            float distance = _rig.Distance;
            if (distance > From != Wide) Show(!Wide);
            float grow = Mathf.Clamp(distance / 900, 1, 6.2f);
            foreach (Transform castle in _castles) castle.localScale = Vector3.one * grow;
            if (!Wide) return;
            float names = Mathf.InverseLerp(900, 1500, distance);
            foreach (Sign sign in _signs)
            {
                if (!_hud.Follow(camera, sign.Box, sign.At, out _, out Vector2 p)) continue;
                sign.Box.style.top = Mathf.Round(p.y - sign.Lift);
                if (sign.City == null) sign.Box.style.opacity = names;
            }
        }
    }
}
