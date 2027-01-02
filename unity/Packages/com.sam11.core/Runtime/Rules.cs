using System;
using System.Collections.Generic;
using System.Reflection;

namespace Sam11.Core
{
    public sealed class AttackRules
    {
        public double Scale, MinTroops, LeadWeight, MightWeight, GuardLeadWeight, GuardMightWeight, MinGuard, MinRatio, MaxRatio;
        public double MoraleBase, MoraleWeight, MinDamage, BowAdjacent, CritBase, CritPerMight, CritDamage, MoraleLoss, CritMoraleLoss;
    }

    /// <summary>공격이 맞을 확률 (규칙서 RL-217)</summary>
    public sealed class HitRules
    {
        public double Base, PerLead, PerMorale, Min, Max;
        /// <summary>반격일 때 더하는 값</summary>
        public double Counter;
    }

    /// <summary>정신력과 집중 (규칙서 RL-218, RL-219)</summary>
    public sealed class FocusRules
    {
        public double Cost, Regen, Hit;
        /// <summary>보급이 이어진 부대가 차례마다 되찾는 정신력 (규칙서 RL-462)</summary>
        public double SuppliedRegen;
        /// <summary>집중한 부대를 칠 때의 명중률 아래 한계</summary>
        public double Min;
        /// <summary>AI는 자기를 칠 수 있는 적이 이만큼 많을 때만 집중한다.</summary>
        public double AutoFoes;
    }

    public sealed class ResponseRules
    {
        public double CounterCounter, HoldCounter, YieldHit, YieldDamage;
        /// <summary>굳게 지킬 때의 피해 감소율 (규칙서 RL-225). 집중과 틈이 있으면 그만큼 움직인다.</summary>
        public double HoldGuard, HoldFocus, HoldOpened, HoldMax;
        /// <summary>맞받아치는 부대가 전법에 더 다치는 배율</summary>
        public double CounterTacticDamage;
        /// <summary>이 지력을 넘는 주장은 넘는 만큼 기질대로 대응하지 않는다.</summary>
        public double ReadableIntel, BlurPerIntel;
    }

    /// <summary>전법 (규칙서 RL-221, RL-222). 전법마다 다른 값은 tactics.json에 있다.</summary>
    public sealed class TacticRules
    {
        /// <summary>밀릴 곳이 없을 때 피해에 곱하는 값</summary>
        public double CrushDamage;
        /// <summary>틈이 생긴 부대를 칠 때 명중률에 더하는 값</summary>
        public double OpenHit;
        /// <summary>맡긴 부대와 AI가 전법을 견줄 때 보는 효과 하나의 값과 기력 1의 값. 병력 전체를 1로 본다.</summary>
        public double AutoEffect, AutoPrice;
        /// <summary>자리를 바꿔 얻는 것 하나의 값 (규칙서 RL-226)</summary>
        public double AutoGround;
    }

    /// <summary>쉬기 (규칙서 RL-220)</summary>
    public sealed class RestRules
    {
        public double Morale;
        /// <summary>적과 붙어 있을 때 오르는 기력</summary>
        public double Near;
        /// <summary>보급이 이어진 부대가 쉴 때 곱하는 값 (규칙서 RL-462)</summary>
        public double Supplied;
        /// <summary>AI는 기력이 이보다 낮고 적이 멀면 쉰다.</summary>
        public double AutoBelow;
    }

    /// <summary>보급이 끊긴 부대 (규칙서 RL-462)</summary>
    public sealed class CutRules
    {
        /// <summary>먹는 병량의 배율</summary>
        public double Food;
        /// <summary>열흘마다 내려가는 기력과 그렇게 내려가는 한계</summary>
        public double Morale, MoraleFloor;
        /// <summary>열흘마다 내려가는 정신력</summary>
        public double Spirit;
    }

    public sealed class SiegeRules
    {
        public double Scale, MinTroops, StatBase, LeadWeight, MightWeight, StatScale, MinDamage, TroopsDamage, MinTroopsDamage;
        public double CounterScale, CounterMaxTroops, MinCounter, CapturedDefense;
        /// <summary>성벽에서 쏘는 거리(칸)와 세기 (규칙서 RL-403)</summary>
        public double ShotRange, ShotScale, MinShot;
        /// <summary>성벽 너머에서 쏜 공격이 주는 피해의 비율 (규칙서 RL-408)</summary>
        public double Shelter;
        /// <summary>두꺼운 성벽이 맨손 공성에 받는 피해의 비율 (규칙서 RL-409)</summary>
        public double ThickWall;
        /// <summary>아군 거점에 붙어 선 노병이 더 멀리 쏘는 칸 수 (규칙서 RL-410)</summary>
        public double WallReach;
        /// <summary>그 노병이 주는 피해의 배율</summary>
        public double WallPower;
    }

    /// <summary>공성 병기 (규칙서 RL-420, RL-421). 부대끼리의 피해는 상성표에 있다.</summary>
    public sealed class EngineRules
    {
        /// <summary>성벽과 수비병에 주는 피해의 배율. 사람이 얇은 성벽을 칠 때가 1이다.</summary>
        public double RamWall, RamGarrison, BelfryWall, BelfryGarrison;
        /// <summary>충차의 지붕이 거점과 화살탑의 화살을 막고 남는 피해의 비율</summary>
        public double Roof;
        /// <summary>정란이 옆 칸의 부대에 주는 피해의 비율</summary>
        public double BelfryAdjacent;
    }

    /// <summary>방어 시설 (규칙서 RL-416~419)</summary>
    public sealed class WorkRules
    {
        /// <summary>거점에서 이만큼 떨어진 칸까지 짓는다.</summary>
        public double Reach;
        public double TowerDefense, ChainDefense;
        /// <summary>짓는 동안의 내구 비율</summary>
        public double Unfinished;
        /// <summary>화살탑에서 쏘는 병사의 수와 배를 쏠 때의 배율</summary>
        public double TowerTroops, TowerBoat;
        /// <summary>노병이 쇠사슬을 끊는 힘의 비율</summary>
        public double ChainBow;
        /// <summary>맡긴 부대와 AI가 시설을 부수는 한 턴을 이동 몇 턴으로 보는지. 여럿이 함께 치므로 1보다 작다.</summary>
        public double AutoDelay;
    }

    /// <summary>숨은 산길 (규칙서 RL-425, RL-426)</summary>
    public sealed class TrailRules
    {
        /// <summary>한 칸 들어설 때마다 잃는 병사의 비율과 기력</summary>
        public double TroopsLoss, MoraleLoss;
        /// <summary>보낸 부장이 뒤지는 거리</summary>
        public double ScoutReach;
        /// <summary>한 턴, 두 턴 만에 돌아오는 지력. 그보다 낮으면 세 턴 걸린다.</summary>
        public double QuickIntel, FairIntel;
    }

    public sealed class ConfuseRules
    {
        public double MoraleCost, MinMoraleCost, Range, Base, PerIntel, Min, Max;
        /// <summary>맡긴 부대가 싸우기 전에 계략을 쓸 만하다고 보는 확률</summary>
        public double AutoMin;
    }

    public sealed class TurnRules
    {
        public double TroopsPerFood, MinFood, StarveLoss, MinStarveLoss, StarveMorale, CastleRepair;
        /// <summary>적과 맞닿은 채 싸움터에서 물러나면 쫓기며 잃는 병사의 몫 (규칙서 RL-439)</summary>
        public double RetreatLoss;
    }

    public sealed class JudgeRules
    {
        /// <summary>무너진 부대를 보고 기력이 바뀌는 거리</summary>
        public double FallenRadius;
        /// <summary>신중이 병력을 견주는 거리</summary>
        public double ThreatRadius;
        /// <summary>의심이 낯선 적을 살피는 거리</summary>
        public double WatchRadius;
    }

    /// <summary>전투 수치 (규칙서 17장). 원본은 rules.json이다.</summary>
    public sealed class Rules
    {
        public IReadOnlyDictionary<Aptitude, double> Aptitude { get; private set; }
        /// <summary>공격하는 병과 → 맞는 병과 → 피해 배율</summary>
        public IReadOnlyDictionary<Branch, Dictionary<Branch, double>> Matchup { get; private set; }
        /// <summary>서 있는 지형에 따라 받는 피해의 배율</summary>
        public IReadOnlyDictionary<Terrain, double> Terrain { get; private set; }
        /// <summary>물 위에서 싸울 때 치는 병과의 피해 배율 (규칙서 RL-413)</summary>
        public IReadOnlyDictionary<Branch, double> Boat { get; private set; }
        public AttackRules Attack { get; private set; }
        public HitRules Hit { get; private set; }
        public FocusRules Focus { get; private set; }
        public ResponseRules Response { get; private set; }
        public TacticRules Tactic { get; private set; }
        public RestRules Rest { get; private set; }
        public CutRules Cut { get; private set; }
        public SiegeRules Siege { get; private set; }
        public EngineRules Engine { get; private set; }
        public WorkRules Works { get; private set; }
        public TrailRules Trail { get; private set; }
        public ConfuseRules Confuse { get; private set; }
        public TurnRules Turn { get; private set; }
        public JudgeRules Judge { get; private set; }

        public static Rules Read(JsonValue json) => new Rules
        {
            Aptitude = GameData.ReadTable<Aptitude, double>(json["aptitude"], v => v.AsDouble),
            Matchup = GameData.ReadTable<Branch, Dictionary<Branch, double>>(
                json["matchup"], row => GameData.ReadTable<Branch, double>(row, v => v.AsDouble)),
            Terrain = GameData.ReadTable<Terrain, double>(json["terrain"], v => v.AsDouble),
            Boat = GameData.ReadTable<Branch, double>(json["boat"], v => v.AsDouble),
            Attack = Numbers<AttackRules>(json["attack"]),
            Hit = Numbers<HitRules>(json["hit"]),
            Focus = Numbers<FocusRules>(json["focus"]),
            Response = Numbers<ResponseRules>(json["response"]),
            Tactic = Numbers<TacticRules>(json["tactic"]),
            Rest = Numbers<RestRules>(json["rest"]),
            Cut = Numbers<CutRules>(json["cut"]),
            Siege = Numbers<SiegeRules>(json["siege"]),
            Engine = Numbers<EngineRules>(json["engine"]),
            Works = Numbers<WorkRules>(json["works"]),
            Trail = Numbers<TrailRules>(json["trail"]),
            Confuse = Numbers<ConfuseRules>(json["confuse"]),
            Turn = Numbers<TurnRules>(json["turn"]),
            Judge = Numbers<JudgeRules>(json["judge"]),
        };

        /// <summary>이름이 같은 값을 모두 채운다. 빠진 값이 있으면 오류가 난다.</summary>
        internal static T Numbers<T>(JsonValue json) where T : new()
        {
            object target = new T();
            foreach (FieldInfo field in typeof(T).GetFields())
                field.SetValue(target, json[char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1)].AsDouble);
            return (T)target;
        }

        /// <summary>0.5에서 올리는 반올림</summary>
        public static int Round(double value) => (int)Math.Floor(value + .5);
    }
}
