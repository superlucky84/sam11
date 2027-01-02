using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>부대의 실제 상태. 엔진 밖에서는 볼 수 없다 (DC-35).</summary>
    internal sealed class UnitState : ICombatant
    {
        public string Id { get; }
        public string FactionId { get; }
        /// <summary>지금 부대에 있는 장수. 나간 부장은 빠진다 (DC-29).</summary>
        public IReadOnlyList<Officer> Officers { get; private set; }
        public UnitProfile Profile { get; private set; }
        public int MaxTroops { get; }
        public HexCoord Coord { get; set; }
        public int Troops { get; set; }
        public int Morale { get; set; }
        public Composure Composure { get; set; }
        public bool Focused { get; set; }
        public bool Bound { get; set; }
        public bool Opened { get; set; }
        public Supply Supply => Line?.State ?? Supply.None;

        /// <summary>병량을 대는 도시와 지금의 보급로. 나라와 따로 치르는 싸움에서는 null (규칙서 RL-460)</summary>
        public string SupplyId;
        public SupplyLine Line;
        public int Food, RemainingMove;
        /// <summary>남은 정신력 (규칙서 RL-218)</summary>
        public int Spirit;
        public bool Acted;
        /// <summary>이번 턴에 싸우거나 계략을 썼는지. 대기는 행동이지만 쉬는 것으로 친다 (규칙서 RL-220).</summary>
        public bool Worked;
        /// <summary>이번 턴에 이동했으면 이동하기 전의 칸</summary>
        public HexCoord? MovedFrom;
        public Order Order;
        /// <summary>이번 이동을 되돌릴 수 없는지. 산길에서 병사를 잃었거나(규칙서 RL-425) 옮긴 자리에서 부장을 보냈다(RL-426).</summary>
        public bool Settled;
        /// <summary>나가 있는 부장. 없으면 null (규칙서 RL-426)</summary>
        public Scout Scout { get; private set; }

        private readonly IReadOnlyList<Officer> _all;
        /// <summary>나가 있는 부장까지 이 부대의 모든 장수. 주장이 맨 앞이다.</summary>
        public IReadOnlyList<Officer> Roster => _all;
        private readonly IReadOnlyList<Tactic> _tactics;

        public Officer Commander => Officers[0];
        public string Name => Commander.Name + " 부대";

        public bool Resting => !Worked && !MovedFrom.HasValue && Composure != Composure.Confused;

        public UnitState(UnitSetup setup, IReadOnlyList<Tactic> tactics)
        {
            Id = setup.Id;
            FactionId = setup.FactionId;
            Officers = _all = setup.Deputies.Prepend(setup.Commander).ToList();
            _tactics = tactics;
            Profile = new UnitProfile(Officers, setup.Branch, tactics);
            MaxTroops = Troops = setup.Troops;
            Morale = setup.Morale;
            Food = setup.Food;
            Coord = setup.Coord;
            RemainingMove = Profile.MoveBudget;
            Spirit = Profile.Stats.Charm;
            SupplyId = setup.SupplyId;
            Line = setup.Line;
        }

        /// <summary>부장을 보내거나(scout) 다시 맞는다(null). 부대의 능력은 남은 장수로 다시 셈한다 (규칙서 RL-1103).</summary>
        public void Send(Scout scout)
        {
            Scout = scout;
            Officers = _all.Where(o => o != scout?.Officer).ToList();
            Profile = new UnitProfile(Officers, Profile.Branch, _tactics);
            if (MovedFrom.HasValue) Settled = true;
            else RemainingMove = Profile.MoveBudget;
            Spirit = System.Math.Min(Spirit, Profile.Stats.Charm);
        }
    }

    internal sealed class CastleState : ICastle
    {
        public string Id { get; }
        public string Name { get; }
        public bool IsPost { get; }
        public bool IsPort { get; }
        public HexCoord Coord { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int MaxDefense { get; }
        public bool Thick { get; }
        public (double East, double South)? Facing { get; }
        public string FactionId { get; set; }
        public int Troops { get; set; }
        public int Defense { get; set; }
        public int Towers { get; set; }
        public int Chains { get; set; }

        public CastleState(Stronghold place)
        {
            Id = place.Id;
            Name = place.Name;
            IsPost = place is Gate;
            IsPort = place is Gate gate && gate.IsPort;
            Coord = place.Coord;
            Cells = place.Footprint;
            FactionId = place.FactionId;
            Troops = place.Troops;
            Defense = place.Defense;
            MaxDefense = place.MaxDefense;
            Thick = place.Thick;
            Facing = (place as Gate)?.Facing;
            Towers = place.Towers;
            Chains = place.Chains;
        }
    }

    /// <summary>싸움터를 떠난 부대와 그 까닭. Campaign이 나라에 돌려준다 (DC-54).</summary>
    internal sealed class Departed
    {
        public UnitState Unit;
        public Departure How;
        /// <summary>들어간 거점. 들어간 것이 아니면 null</summary>
        public string CastleId;
    }

    internal enum Departure { Routed, Entered, Left }

    internal sealed class BattleState : IBattlefield
    {
        public Rules Rules { get; }
        /// <summary>모든 산길이 든 실제 지도</summary>
        public HexMap Map { get; }
        public readonly Scenario Scenario;
        public readonly IReadOnlyList<Tactic> Tactics;
        public readonly List<UnitState> Units;
        public readonly List<CastleState> Castles;
        public readonly List<WorkState> Works = new List<WorkState>();
        /// <summary>아직 나라에 돌려주지 않은, 싸움터를 떠난 부대</summary>
        public readonly List<Departed> Gone = new List<Departed>();
        /// <summary>지금까지 지은 시설의 수. 이름표를 겹치지 않게 짓는다.</summary>
        public int Built;
        /// <summary>세력마다 기질을 알아낸 적장</summary>
        public readonly Dictionary<string, HashSet<string>> KnownDispositions;
        /// <summary>세력마다 아는 산길의 이름표 (규칙서 RL-424)</summary>
        private readonly Dictionary<string, HashSet<string>> _trails;
        /// <summary>아는 산길의 묶음마다 한 번 만든 지도</summary>
        private readonly Dictionary<string, HexMap> _maps = new Dictionary<string, HexMap>();
        public int Turn = 1, Active;
        public string WinnerId;

        IReadOnlyList<ICombatant> IBattlefield.Units => Units;
        IReadOnlyList<ICastle> IBattlefield.Castles => Castles;
        IReadOnlyList<IWork> IBattlefield.Works => Works;
        public IReadOnlyList<Narrow> Narrows => Scenario.Narrows;

        public BattleState(GameData data)
        {
            Rules = data.Rules;
            Scenario = data.Scenario;
            Tactics = data.Tactics;
            Map = MapWith(Scenario.Trails);
            _trails = Scenario.Factions.ToDictionary(f => f.Id, f => new HashSet<string>(Scenario.Trails.Where(t => t.KnownBy.Contains(f.Id)).Select(t => t.Id)));
            Units = Scenario.Units.Select(u => new UnitState(u, data.Tactics)).ToList();
            Castles = Scenario.Strongholds.Select(s => new CastleState(s)).ToList();
            KnownDispositions = Scenario.Factions.ToDictionary(f => f.Id, f => new HashSet<string>());
        }

        private HexMap MapWith(IReadOnlyList<Trail> trails)
        {
            if (trails.Count == 0) return Scenario.Map;
            string key = string.Join(" ", trails.Select(t => t.Id));
            if (!_maps.TryGetValue(key, out HexMap map)) _maps[key] = map = Scenario.Map.With(trails.SelectMany(t => t.Cells), Terrain.Trail);
            return map;
        }

        /// <summary>그 세력이 아는 산길</summary>
        public IReadOnlyList<Trail> TrailsOf(string factionId) => Scenario.Trails.Where(t => _trails[factionId].Contains(t.Id)).ToList();

        public HexMap MapOf(string factionId) => MapWith(TrailsOf(factionId));

        /// <summary>산길을 기억하게 한다. 이미 기억하고 있었으면 거짓</summary>
        public bool Learn(string factionId, Trail trail) => _trails[factionId].Add(trail.Id);

        public string ActiveFactionId => Scenario.Factions[Active].Id;
        public UnitState Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
        public WorkState Work(string id) => Works.FirstOrDefault(w => w.Id == id);
        public CastleState Castle(string id) => Castles.FirstOrDefault(c => c.Id == id);
        public string FactionName(string id) => Scenario.Factions.First(f => f.Id == id).Name;
    }
}
