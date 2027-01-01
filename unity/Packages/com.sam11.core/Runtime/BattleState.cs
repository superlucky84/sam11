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
        public bool YieldSpent { get; set; }

        public int Food, RemainingMove;
        public bool Acted;
        /// <summary>이번 턴에 이동했으면 이동하기 전의 칸</summary>
        public HexCoord? MovedFrom;
        /// <summary>직접 정한 태세. null이면 기질을 따른다.</summary>
        public Stance? Stance;
        public Order Order;
        /// <summary>적과 한 번이라도 맞붙어 기질을 들켰는지</summary>
        public bool Exposed;

        public Officer Commander => Officers[0];
        public string Name => Commander.Name + " 부대";

        public UnitState(UnitSetup setup)
        {
            Id = setup.Id;
            FactionId = setup.FactionId;
            Officers = setup.Deputies.Prepend(setup.Commander).ToList();
            Profile = new UnitProfile(Officers, setup.Branch);
            MaxTroops = Troops = setup.Troops;
            Morale = setup.Morale;
            Food = setup.Food;
            Coord = setup.Coord;
            RemainingMove = Profile.MoveBudget;
        }
    }

    internal sealed class CastleState : ICastle
    {
        public string Id { get; }
        public string Name { get; }
        public HexCoord Coord { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int MaxDefense { get; }
        public string FactionId { get; set; }
        public int Troops { get; set; }
        public int Defense { get; set; }

        public CastleState(City city)
        {
            Id = city.Id;
            Name = city.Name;
            Coord = city.Coord;
            Cells = city.Footprint;
            FactionId = city.FactionId;
            Troops = city.Troops;
            Defense = city.Defense;
            MaxDefense = city.MaxDefense;
        }
    }

    internal sealed class BattleState : IBattlefield
    {
        public Rules Rules { get; }
        public HexMap Map { get; }
        public readonly Scenario Scenario;
        public readonly List<UnitState> Units;
        public readonly List<CastleState> Castles;
        /// <summary>세력마다 기질을 알아낸 적장</summary>
        public readonly Dictionary<string, HashSet<string>> KnownDispositions;
        public int Turn = 1, Active;
        public string WinnerId;

        IReadOnlyList<ICombatant> IBattlefield.Units => Units;
        IReadOnlyList<ICastle> IBattlefield.Castles => Castles;

        public BattleState(GameData data)
        {
            Rules = data.Rules;
            Scenario = data.Scenario;
            Map = Scenario.Map;
            Units = Scenario.Units.Select(u => new UnitState(u)).ToList();
            Castles = Scenario.Cities.Select(c => new CastleState(c)).ToList();
            KnownDispositions = Scenario.Factions.ToDictionary(f => f.Id, f => new HashSet<string>());
        }

        public string ActiveFactionId => Scenario.Factions[Active].Id;
        public UnitState Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
        public CastleState Castle(string id) => Castles.FirstOrDefault(c => c.Id == id);
        public string FactionName(string id) => Scenario.Factions.First(f => f.Id == id).Name;
    }
}
