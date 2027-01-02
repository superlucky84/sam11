using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>전장에 짓는 방어 시설 (규칙서 RL-416~419)</summary>
    public enum WorkKind { Tower, Chain }

    /// <summary>주인의 차례가 끝날 때 가까운 적 하나를 쏘는 것: 거점과 화살탑 (규칙서 RL-403, RL-417)</summary>
    public interface IShooter
    {
        string Id { get; }
        string FactionId { get; }
        IReadOnlyList<HexCoord> Cells { get; }
    }

    public interface IWork : IShooter
    {
        WorkKind Kind { get; }
        int Defense { get; }
        int MaxDefense { get; }
        /// <summary>다 지었는지. 짓는 동안에도 자리는 막는다.</summary>
        bool Done { get; }
    }

    /// <summary>쇠사슬을 칠 수 있는 물목 (규칙서 RL-418). 이어진 강 칸들이다.</summary>
    public sealed class Narrow
    {
        public string Name;
        public IReadOnlyList<HexCoord> Cells;
    }

    internal sealed class WorkState : IWork
    {
        public string Id { get; }
        public WorkKind Kind { get; }
        public string FactionId { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int MaxDefense { get; }
        public int Defense { get; set; }
        public bool Done { get; set; }

        public WorkState(string id, WorkKind kind, string factionId, IReadOnlyList<HexCoord> cells, int maxDefense, int defense)
        {
            Id = id;
            Kind = kind;
            FactionId = factionId;
            Cells = cells;
            MaxDefense = maxDefense;
            Defense = defense;
        }
    }

    public sealed class KnownWork : IWork
    {
        public string Id { get; }
        public WorkKind Kind { get; }
        public string FactionId { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int Defense { get; }
        public int MaxDefense { get; }
        public bool Done { get; }

        internal KnownWork(IWork work)
        {
            Id = work.Id;
            Kind = work.Kind;
            FactionId = work.FactionId;
            Cells = work.Cells;
            Defense = work.Defense;
            MaxDefense = work.MaxDefense;
            Done = work.Done;
        }
    }

    /// <summary>방어 시설을 짓고 부수는 규칙 (규칙서 RL-416~419)</summary>
    public static class Works
    {
        public static string Name(WorkKind kind) => kind == WorkKind.Tower ? "화살탑" : "쇠사슬";

        public static IWork WorkAt(this IBattlefield field, HexCoord coord) => field.Works.FirstOrDefault(w => w.Cells.Contains(coord));

        public static Narrow NarrowAt(this IBattlefield field, HexCoord coord) => field.Narrows.FirstOrDefault(n => n.Cells.Contains(coord));

        /// <summary>그 거점에 남은 재료로 지을 수 있는 수</summary>
        private static int Stock(ICastle castle, WorkKind kind) => kind == WorkKind.Tower ? castle.Towers : castle.Chains;

        /// <summary>그 세력이 더 지을 수 있는 수</summary>
        public static int Stock(this IBattlefield field, string factionId, WorkKind kind) =>
            field.Castles.Where(c => c.FactionId == factionId).Sum(c => Stock(c, kind));

        /// <summary>그 칸을 골라 지으면 차지할 칸들. 지을 수 없는 땅이면 null</summary>
        private static IReadOnlyList<HexCoord> Site(IBattlefield field, WorkKind kind, HexCoord at)
        {
            if (kind == WorkKind.Chain) return field.NarrowAt(at)?.Cells;
            return field.Map.TryGet(at, out Terrain terrain) && (terrain == Terrain.Plain || terrain == Terrain.Plot) ? new[] { at } : null;
        }

        /// <summary>재료를 내줄 거점. 너무 멀거나 재료가 없으면 null</summary>
        private static ICastle Supplier(IBattlefield field, string factionId, WorkKind kind, IReadOnlyList<HexCoord> cells) =>
            field.Castles.Where(c => c.FactionId == factionId && Stock(c, kind) > 0 && cells.Min(cell => Battlefields.Distance(cell, c)) <= field.Rules.Works.Reach)
                .OrderBy(c => cells.Min(cell => Battlefields.Distance(cell, c))).FirstOrDefault();

        /// <summary>부대가 어디에 서든 그곳에 지을 수 없으면 이유, 지을 수 있으면 null</summary>
        public static string SiteError(IBattlefield field, ICombatant builder, WorkKind kind, HexCoord at)
        {
            if (field.Stock(builder.FactionId, kind) == 0) return $"{Korean.Object(Name(kind))} 지을 재료가 없습니다.";
            IReadOnlyList<HexCoord> cells = Site(field, kind, at);
            if (cells == null) return kind == WorkKind.Tower ? "화살탑은 들판에만 짓습니다." : "쇠사슬은 물목에만 칩니다.";
            if (cells.Any(c => field.WorkAt(c) != null)) return "이미 지은 자리입니다.";
            if (cells.Any(c => field.Units.Any(u => u.Id != builder.Id && u.Coord == c)))
                return kind == WorkKind.Tower ? "다른 부대가 서 있습니다." : "물목에 배가 들어와 있습니다.";
            return Supplier(field, builder.FactionId, kind, cells) == null ? $"거점에서 {field.Rules.Works.Reach}칸 안에만 짓습니다." : null;
        }

        /// <summary>그 칸에 선 부대가 지을 수 없으면 이유, 지을 수 있으면 null</summary>
        public static string BuildError(IBattlefield field, ICombatant builder, HexCoord from, WorkKind kind, HexCoord at)
        {
            if (field.Afloat(from)) return "배 위에서는 짓지 못합니다.";
            string error = SiteError(field, builder, kind, at);
            return error ?? (Site(field, kind, at).Min(c => Hex.Distance(from, c)) == 1 ? null : "바로 옆 칸에만 지을 수 있습니다.");
        }

        /// <summary>BuildError가 null일 때만 부른다. 재료를 쓰고 세운 시설을 돌려준다.</summary>
        internal static WorkState Build(BattleState state, UnitState builder, WorkKind kind, HexCoord at)
        {
            WorkRules rules = state.Rules.Works;
            IReadOnlyList<HexCoord> cells = Site(state, kind, at);
            var castle = (CastleState)Supplier(state, builder.FactionId, kind, cells);
            if (kind == WorkKind.Tower) castle.Towers--;
            else castle.Chains--;
            int most = (int)(kind == WorkKind.Tower ? rules.TowerDefense : rules.ChainDefense);
            var work = new WorkState($"work-{++state.Built}", kind, builder.FactionId, cells, most, Rules.Round(most * rules.Unfinished));
            state.Works.Add(work);
            return work;
        }

        /// <summary>다음 제 차례가 되어 다 지어진다. 그동안 깎인 내구는 깎인 대로 남는다.</summary>
        internal static void Complete(WorkState work, WorkRules rules)
        {
            work.Done = true;
            work.Defense += work.MaxDefense - Rules.Round(work.MaxDefense * rules.Unfinished);
        }

        /// <summary>그 칸에서 시설을 칠 수 있는지. 쇠사슬은 바로 옆에서만 끊는다 (규칙서 RL-419).</summary>
        public static bool InReach(IBattlefield field, ICombatant unit, HexCoord from, IWork work) =>
            Battlefields.Distance(from, work) <= (work.Kind == WorkKind.Chain ? 1 : Combat.Reach(field, unit, from));

        /// <summary>한 번 쳐서 깎을 내구 (규칙서 RL-419)</summary>
        public static int Raze(IBattlefield field, ICombatant attacker, IWork work)
        {
            double way = work.Kind == WorkKind.Tower ? Combat.Boat(field, attacker, attacker.Coord)
                : attacker.Profile.Branch == Branch.Bow ? field.Rules.Works.ChainBow : 1;
            return Math.Min(work.Defense, Combat.WallDamage(field.Rules, attacker, way));
        }
    }
}
