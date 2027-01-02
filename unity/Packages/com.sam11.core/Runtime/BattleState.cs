using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>부대의 실제 상태. 엔진 밖에서는 볼 수 없다 (DC-35).</summary>
    internal sealed class UnitState : ICombatant
    {
        public string Id { get; }
        public string FactionId { get; }
        public IReadOnlyList<Officer> Officers { get; }
        public UnitProfile Profile { get; }
        public int MaxTroops { get; }
        public HexCoord Coord { get; set; }
        public int Troops { get; set; }
        public int Morale { get; set; }
        public Composure Composure { get; set; }
        public bool Focused { get; set; }
        public bool Bound { get; set; }
        public bool Opened { get; set; }

        public int Food, RemainingMove;
        /// <summary>남은 정신력 (규칙서 RL-218)</summary>
        public int Spirit;
        public bool Acted;
        /// <summary>이번 턴에 싸우거나 계략을 썼는지. 대기는 행동이지만 쉬는 것으로 친다 (규칙서 RL-220).</summary>
        public bool Worked;
        /// <summary>이번 턴에 이동했으면 이동하기 전의 칸</summary>
        public HexCoord? MovedFrom;
        public Order Order;

        public Officer Commander => Officers[0];
        public string Name => Commander.Name + " 부대";

        public bool Resting => !Worked && !MovedFrom.HasValue && Composure != Composure.Confused;

        public UnitState(UnitSetup setup, IReadOnlyList<Tactic> tactics)
        {
            Id = setup.Id;
            FactionId = setup.FactionId;
            Officers = setup.Deputies.Prepend(setup.Commander).ToList();
            Profile = new UnitProfile(Officers, setup.Branch, tactics);
            MaxTroops = Troops = setup.Troops;
            Morale = setup.Morale;
            Food = setup.Food;
            Coord = setup.Coord;
            RemainingMove = Profile.MoveBudget;
            Spirit = Profile.Stats.Charm;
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
            Towers = place.Towers;
            Chains = place.Chains;
        }
    }

    internal sealed class BattleState : IBattlefield
    {
        public Rules Rules { get; }
        public HexMap Map { get; }
        public readonly Scenario Scenario;
        public readonly List<UnitState> Units;
        public readonly List<CastleState> Castles;
        public readonly List<WorkState> Works = new List<WorkState>();
        /// <summary>지금까지 지은 시설의 수. 이름표를 겹치지 않게 짓는다.</summary>
        public int Built;
        /// <summary>세력마다 기질을 알아낸 적장</summary>
        public readonly Dictionary<string, HashSet<string>> KnownDispositions;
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
            Map = Scenario.Map;
            Units = Scenario.Units.Select(u => new UnitState(u, data.Tactics)).ToList();
            Castles = Scenario.Strongholds.Select(s => new CastleState(s)).ToList();
            KnownDispositions = Scenario.Factions.ToDictionary(f => f.Id, f => new HashSet<string>());
        }

        public string ActiveFactionId => Scenario.Factions[Active].Id;
        public UnitState Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
        public WorkState Work(string id) => Works.FirstOrDefault(w => w.Id == id);
        public CastleState Castle(string id) => Castles.FirstOrDefault(c => c.Id == id);
        public string FactionName(string id) => Scenario.Factions.First(f => f.Id == id).Name;
    }
}
