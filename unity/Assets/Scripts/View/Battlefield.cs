using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Sam11.View
{
    /// <summary>전장 장면의 시작점. 데이터를 읽어 땅, 성, 병사를 세운다.</summary>
    public sealed class Battlefield : MonoBehaviour
    {
        [SerializeField] private string scenarioFile = "battle-puyang.json";
        [SerializeField] private Light sun;
        [SerializeField] private Volume volume;
        [SerializeField] private CameraRig rig;
        [SerializeField] private UIDocument document;

        private static readonly string[] BranchNames = { "검병", "창병", "극병", "노병", "기병" };
        private static readonly Dictionary<Core.Terrain, string> TerrainNames = new Dictionary<Core.Terrain, string>
        {
            [Core.Terrain.Plain] = "평지", [Core.Terrain.Forest] = "숲", [Core.Terrain.Mountain] = "산", [Core.Terrain.River] = "강",
            [Core.Terrain.Ford] = "여울", [Core.Terrain.Road] = "길", [Core.Terrain.City] = "성", [Core.Terrain.Gate] = "관문", [Core.Terrain.Plot] = "구획",
        };

        private readonly List<Squad> _squads = new List<Squad>();
        private Scenario _scenario;
        private Ground _ground;
        private Scatter _scatter;
        private HexPaint _paint;
        private Hud _hud;
        private Camera _camera;
        private UnitSetup _selected;
        private HexCoord? _hover;
        private float _frameTime = 1 / 60f, _nextStatus;

        public CameraRig Rig => rig;
        public int Soldiers => _squads.Sum(s => s.Count);

        /// <summary>병사 수의 배율. 성능을 잴 때만 바꾼다.</summary>
        public static float Density = 1;

        private void Awake()
        {
            QualitySettings.vSyncCount = 1;
            _scenario = GameData.Load(name => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name)), scenarioFile).Scenario;
            var art = new Art();
            _camera = rig.GetComponent<Camera>();
            Mood.Set(sun, art.Sky, volume);
            _ground = new Ground(_scenario);
            _ground.Build(transform, art.Ground, art.Water);
            _scatter = new Scatter(_ground, _scenario, art);
            _paint = new HexPaint(_scenario.Map, art.Ground);
            rig.Ground = _ground;
            Vector3 a = Field.Center(Hex.FromOffset(0, _scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(_scenario.Map.Width - 1, 0));
            rig.Limit = Rect.MinMaxRect(a.x, a.z, b.x, b.z);
            _hud = new Hud(document, _scenario.Name, $"{_scenario.Year}년 {_scenario.Month}월 {new[] { "상순", "중순", "하순" }[_scenario.Decade - 1]}");

            foreach (City city in _scenario.Cities) BuildCastle(city, art);
            Muster(art);
            Vector3 middle = Field.Center(Hex.FromOffset(10, 8));
            rig.Look(middle, -14, 122, true);
        }

        private Faction FactionOf(string id) => _scenario.Factions.First(f => f.Id == id);

        private void BuildCastle(City city, Art art)
        {
            Vector3 at = Field.Center(city.Coord);
            at.y = .35f;
            var castle = new GameObject(city.Name);
            castle.transform.SetParent(transform, false);
            // 모델의 정문은 모델의 오른쪽에 있다. 남쪽을 보게 돌린다.
            castle.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 90, 0));
            castle.AddComponent<MeshFilter>().sharedMesh = art.Mesh("castle");
            castle.AddComponent<MeshRenderer>().sharedMaterial = art.Building;
            Faction owner = FactionOf(city.FactionId);
            _hud.AddPlate(city.Name, $"병력 {city.Troops:N0} · 내구 {city.Defense:N0}", Field.Parse(owner.AccentColor), null, () => at + Vector3.up * 19);
        }

        private void Muster(Art art)
        {
            var motion = new SoldierMotion();
            Material soldier = Art.Load("Soldier"), cloth = Art.Load("Banner");
            soldier.SetTexture("_Bones", motion.Texture);
            foreach (UnitSetup unit in _scenario.Units)
            {
                Faction faction = FactionOf(unit.FactionId);
                var squad = new Squad(unit, faction, _ground, motion, art, soldier, cloth, Density);
                Arrange(squad);
                _squads.Add(squad);
                _hud.AddPlate(unit.Commander.Name, $"{BranchNames[(int)unit.Branch]} {unit.Troops:N0}", Field.Parse(faction.AccentColor),
                    Art.Portrait(unit.Commander.PortraitKey), () => _ground.On(squad.Centre.x, squad.Centre.z) + Vector3.up * 7.2f);
            }
        }

        /// <summary>바로 앞에 적이 있으면 맞붙고, 아니면 서 있는다.</summary>
        private void Arrange(Squad squad)
        {
            UnitSetup unit = squad.Unit;
            UnitSetup enemy = null;
            int facing = unit.Facing;
            foreach (int turn in new[] { 0, 1, 5 })
            {
                enemy = _scenario.Units.FirstOrDefault(u => u.FactionId != unit.FactionId && u.Coord == Hex.Neighbor(unit.Coord, (unit.Facing + turn) % 6));
                if (enemy == null) continue;
                facing = (unit.Facing + turn) % 6;
                break;
            }
            bool clash = enemy != null && unit.Branch != Branch.Bow;
            bool shoot = unit.Branch == Branch.Bow;
            bool horse = unit.Branch == Branch.Cavalry;
            squad.Stand(Field.Center(unit.Coord), Field.Yaw(facing), clash ? Act.Guard : Act.Idle,
                clash || shoot ? Act.Attack : Act.Idle, shoot ? 99 : horse ? 99 : 3, clash ? horse ? 1.4f : 2.4f : 0);
        }

        private void Update()
        {
            Pick();
            _paint.Apply();
            _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, .05f);
            if (Time.unscaledTime < _nextStatus) return;
            _nextStatus = Time.unscaledTime + .5f;
            _hud.SetStatus($"병사 {Soldiers:N0}명   {1 / _frameTime:0} FPS");
        }

        private void LateUpdate()
        {
            _hud.Update(_camera);
            _scatter.Draw(_camera);
            foreach (Squad squad in _squads) squad.Draw(_camera.transform.position);
        }

        private void Pick()
        {
            if (Mouse.current == null) return;
            HexCoord? hover = null;
            if (_ground.Raycast(_camera.ScreenPointToRay(Mouse.current.position.ReadValue()), out Vector3 hit))
            {
                HexCoord c = Field.At(hit.x, hit.z);
                if (_scenario.Map.Contains(c)) hover = c;
            }
            if (rig.Clicked) Select(hover.HasValue ? _scenario.Units.FirstOrDefault(u => u.Coord == hover.Value) : null, hover);
            else if (hover != _hover)
            {
                _hover = hover;
                Repaint();
            }
        }

        /// <summary>부대를 고르면 이번 턴에 갈 수 있는 칸과 칠 수 있는 적을 보여 준다.</summary>
        public void Select(UnitSetup unit, HexCoord? cell)
        {
            _selected = unit;
            _hover = cell;
            if (unit != null)
                _hud.ShowCard(Art.Portrait(unit.Commander.PortraitKey), $"{unit.Commander.Name} 부대",
                    $"{BranchNames[(int)unit.Branch]} {unit.Troops:N0}   기력 {unit.Morale}   적성 {unit.Commander.Aptitudes[unit.Branch]}",
                    $"기질 {unit.Commander.Disposition.Name}   이동력 {Movement.BaseMove(unit.Branch)}");
            else if (cell.HasValue) _hud.ShowCard(null, TerrainNames[_scenario.Map[cell.Value]], null, null);
            else _hud.ShowCard(null, null, null, null);
            Repaint();
        }

        private sealed class OnMap : IMapUnit
        {
            public string Id { get; set; }
            public string FactionId { get; set; }
            public HexCoord Coord { get; set; }
            public int Troops { get; set; }
        }

        private void Repaint()
        {
            _paint.Clear();
            if (_selected != null)
            {
                var query = new MoveQuery
                {
                    Map = _scenario.Map, FactionId = _selected.FactionId, UnitId = _selected.Id, Profile = new MoveProfile(_selected.Branch),
                    Units = _scenario.Units.Select(u => (IMapUnit)new OnMap { Id = u.Id, FactionId = u.FactionId, Coord = u.Coord, Troops = u.Troops }).ToList(),
                    BlockedCities = new HashSet<HexCoord>(_scenario.Cities.SelectMany(c => c.Footprint)),
                };
                foreach (ReachableHex reach in Movement.Reachable(_selected.Coord, Movement.BaseMove(_selected.Branch), query).Values)
                    if (reach.CanEndHere) _paint.Set(reach.Coord, Mark.Move);
                int range = _selected.Branch == Branch.Bow ? 2 : 1;
                foreach (UnitSetup enemy in _scenario.Units)
                    if (enemy.FactionId != _selected.FactionId && Hex.Distance(enemy.Coord, _selected.Coord) <= range) _paint.Set(enemy.Coord, Mark.Target);
                _paint.Set(_selected.Coord, Mark.Select);
            }
            if (_hover.HasValue && (_selected == null || _hover.Value != _selected.Coord)) _paint.Set(_hover.Value, Mark.Hover);
        }

        /// <summary>시험과 화면 찍기에서 장수 이름으로 부대를 고른다.</summary>
        public void SelectByCommander(string officerId)
        {
            UnitSetup unit = _scenario.Units.FirstOrDefault(u => u.Commander.Id == officerId);
            if (unit != null) Select(unit, unit.Coord);
        }

        private void OnDestroy()
        {
            _scatter?.Dispose();
            foreach (Squad squad in _squads) squad.Dispose();
        }
    }
}
