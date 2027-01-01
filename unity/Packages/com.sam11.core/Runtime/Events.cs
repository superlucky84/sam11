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
    }

    public sealed class UnitAttacked : BattleEvent
    {
        public string AttackerId { get; internal set; }
        public string DefenderId { get; internal set; }
        public int Damage { get; internal set; }
        public bool Crit { get; internal set; }
        public int CounterDamage { get; internal set; }
        public StanceEffect Effect { get; internal set; }
        /// <summary>맞은 부대가 흘려 물러난 칸</summary>
        public HexCoord? YieldedTo { get; internal set; }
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
        public int AttackerTroops { get; internal set; }
        public int Defense { get; internal set; }
        public int Garrison { get; internal set; }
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

    public sealed class TurnBegan : BattleEvent
    {
        public string FactionId { get; internal set; }
        public int Turn { get; internal set; }
    }

    public sealed class BattleEnded : BattleEvent
    {
        public string WinnerId { get; internal set; }
    }

    /// <summary>명령의 결과. 내릴 수 없는 명령이면 Error에 이유가 있고 아무 일도 일어나지 않는다.</summary>
    public sealed class Outcome
    {
        public string Error { get; }
        public IReadOnlyList<BattleEvent> Events { get; }
        public bool Ok => Error == null;

        internal Outcome(string error, IReadOnlyList<BattleEvent> events)
        {
            Error = error;
            Events = events;
        }
    }
}
