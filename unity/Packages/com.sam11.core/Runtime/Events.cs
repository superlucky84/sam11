using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>엔진이 낸 사건. 화면은 이것을 차례로 재생한다 (DC-24).</summary>
    public abstract class BattleEvent
    {
        /// <summary>기록에 남길 문장. 없으면 null</summary>
        public string Text { get; internal set; }
        /// <summary>이 세력만 아는 사건. null이면 모두 안다.</summary>
        internal string Audience;
    }

    /// <summary>기록에만 남는 소식</summary>
    public sealed class Told : BattleEvent { }

    public sealed class UnitMoved : BattleEvent
    {
        public string UnitId { get; internal set; }
        public IReadOnlyList<HexCoord> Path { get; internal set; }
        /// <summary>산길을 지나며 잃은 병사와 기력 (규칙서 RL-425). 산길이 아니면 0</summary>
        public int Loss { get; internal set; }
        public int MoraleLoss { get; internal set; }
        public int Troops { get; internal set; }
    }

    /// <summary>부장이 산길을 찾으러 나갔거나(Left) 돌아왔다 (규칙서 RL-426). 제 편만 안다.</summary>
    public sealed class ScoutMoved : BattleEvent
    {
        public string UnitId { get; internal set; }
        public string OfficerId { get; internal set; }
        public bool Left { get; internal set; }
    }

    /// <summary>한 세력이 산길을 새로 알게 되었다 (규칙서 RL-424). 그 세력만 안다.</summary>
    public sealed class TrailFound : BattleEvent
    {
        public Trail Trail { get; internal set; }
    }

    public sealed class UnitAttacked : BattleEvent
    {
        public string AttackerId { get; internal set; }
        public string DefenderId { get; internal set; }
        /// <summary>일반 공격이면 null</summary>
        public Tactic Tactic { get; internal set; }
        /// <summary>혼란에 빠져 대응하지 못했으면 null</summary>
        public Response? Response { get; internal set; }
        public bool Hit { get; internal set; }
        /// <summary>빗나갔으면 0</summary>
        public int Damage { get; internal set; }
        public bool Crit { get; internal set; }
        /// <summary>맞은 부대가 반격했는지</summary>
        public bool Countered { get; internal set; }
        /// <summary>반격하지 않았거나 빗나갔으면 0</summary>
        public int CounterDamage { get; internal set; }
        /// <summary>맞은 부대가 흘려 물러난 칸</summary>
        public HexCoord? YieldedTo { get; internal set; }
        /// <summary>전법에 맞은 부대가 옮겨진 칸과 친 부대가 옮겨 간 칸 (규칙서 RL-222, RL-226)</summary>
        public HexCoord? FoeTo { get; internal set; }
        public HexCoord? SelfTo { get; internal set; }
        /// <summary>함께 다친 다른 부대 (규칙서 RL-227)</summary>
        public IReadOnlyList<Splash> Splash { get; internal set; } = System.Array.Empty<Splash>();
        /// <summary>밀릴 곳이 없어 더 다쳤는지</summary>
        public bool Crushed { get; internal set; }
        public bool Bound { get; internal set; }
        public bool Opened { get; internal set; }
        /// <summary>전법 때문에 더 잃은 기력</summary>
        public int Shock { get; internal set; }
        /// <summary>옆에서 겁에 질려 기력이 떨어진 부대</summary>
        public IReadOnlyList<string> Awed { get; internal set; } = System.Array.Empty<string>();
        public int AttackerTroops { get; internal set; }
        public int DefenderTroops { get; internal set; }
    }

    public sealed class CastleAttacked : BattleEvent
    {
        public string AttackerId { get; internal set; }
        public string CastleId { get; internal set; }
        public int WallDamage { get; internal set; }
        public int TroopsDamage { get; internal set; }
        public int CounterDamage { get; internal set; }
        /// <summary>얇은 안쪽에서 쳤는지 (규칙서 RL-427)</summary>
        public bool Behind { get; internal set; }
        public int AttackerTroops { get; internal set; }
        public int Defense { get; internal set; }
        public int Garrison { get; internal set; }
    }

    /// <summary>거점이나 화살탑이 다가온 적을 쏘았다 (규칙서 RL-403, RL-417).</summary>
    public sealed class ShotFired : BattleEvent
    {
        /// <summary>쏜 거점이나 시설</summary>
        public string ShooterId { get; internal set; }
        public string TargetId { get; internal set; }
        public int Damage { get; internal set; }
        public int TargetTroops { get; internal set; }
    }

    /// <summary>방어 시설을 짓기 시작했다 (규칙서 RL-416).</summary>
    public sealed class WorkBegun : BattleEvent
    {
        public string UnitId { get; internal set; }
        public KnownWork Work { get; internal set; }
    }

    public sealed class WorkFinished : BattleEvent
    {
        public KnownWork Work { get; internal set; }
    }

    /// <summary>시설을 쳤다. 남은 내구가 0이면 사라졌다 (규칙서 RL-419).</summary>
    public sealed class WorkHit : BattleEvent
    {
        public string AttackerId { get; internal set; }
        public int Damage { get; internal set; }
        public KnownWork Work { get; internal set; }
    }

    public sealed class CastleFell : BattleEvent
    {
        public string CastleId { get; internal set; }
        public string FactionId { get; internal set; }
    }

    public sealed class ConfusionTried : BattleEvent
    {
        public string CasterId { get; internal set; }
        public string TargetId { get; internal set; }
        public bool Worked { get; internal set; }
    }

    public sealed class UnitFocused : BattleEvent
    {
        public string UnitId { get; internal set; }
    }

    /// <summary>움직이지 않은 부대들이 쉬어 기력이 올랐다 (규칙서 RL-220).</summary>
    public sealed class UnitsRested : BattleEvent
    {
        public IReadOnlyDictionary<string, int> Gains { get; internal set; }
    }

    /// <summary>부대가 혼란에 빠졌다.</summary>
    public sealed class UnitConfused : BattleEvent
    {
        public string UnitId { get; internal set; }
    }

    public sealed class UnitRouted : BattleEvent
    {
        public string UnitId { get; internal set; }
    }

    public sealed class UnitEntered : BattleEvent
    {
        public string UnitId { get; internal set; }
        public string CastleId { get; internal set; }
    }

    /// <summary>병량이 떨어져 병사가 달아났다.</summary>
    public sealed class UnitStarved : BattleEvent
    {
        public string UnitId { get; internal set; }
        public int Loss { get; internal set; }
        public int Troops { get; internal set; }
    }

    /// <summary>지원군이 전장의 가장자리에 나타났다 (규칙서 RL-437).</summary>
    public sealed class UnitArrived : BattleEvent
    {
        public KnownUnit Unit { get; internal set; }
    }

    /// <summary>부대가 싸움터에서 물러나 떠났다 (규칙서 RL-439).</summary>
    public sealed class UnitLeft : BattleEvent
    {
        public string UnitId { get; internal set; }
        /// <summary>쫓기며 잃은 병사</summary>
        public int Loss { get; internal set; }
    }

    public sealed class TurnBegan : BattleEvent
    {
        public string FactionId { get; internal set; }
        public int Turn { get; internal set; }
    }

    public sealed class BattleEnded : BattleEvent
    {
        public string WinnerId { get; internal set; }
    }

    /// <summary>사람이 지휘하는 부대가 공격받아 대응을 묻는다 (규칙서 RL-209).</summary>
    public sealed class Question
    {
        public string AttackerId { get; }
        public string DefenderId { get; }
        /// <summary>일반 공격이면 null</summary>
        public Tactic Tactic { get; }

        internal Question(string attackerId, string defenderId, Tactic tactic)
        {
            AttackerId = attackerId;
            DefenderId = defenderId;
            Tactic = tactic;
        }
    }

    /// <summary>명령의 결과. 내릴 수 없는 명령이면 Error에 이유가 있고 아무 일도 일어나지 않는다.</summary>
    public sealed class Outcome
    {
        public string Error { get; }
        public IReadOnlyList<BattleEvent> Events { get; }
        /// <summary>대답해야 이어지는 물음. 없으면 null</summary>
        public Question Question { get; }
        public bool Ok => Error == null;

        internal Outcome(string error, IReadOnlyList<BattleEvent> events, Question question)
        {
            Error = error;
            Events = events;
            Question = question;
        }
    }
}
