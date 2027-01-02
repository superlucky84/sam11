using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>혼란 상태 (규칙서 RL-215). Alert는 막 정신을 차려 다시 혼란에 빠지지 않는 때다.</summary>
    public enum Composure { Steady, Confused, Alert }

    /// <summary>싸움 계산에 필요한 부대의 정보. 맡긴 일처럼 감춰야 하는 값은 넣지 않는다.</summary>
    public interface ICombatant : IMapUnit
    {
        UnitProfile Profile { get; }
        int MaxTroops { get; }
        int Morale { get; }
        Composure Composure { get; }
        /// <summary>집중하고 있는지 (규칙서 RL-219)</summary>
        bool Focused { get; }
        /// <summary>발이 묶여 이동하지도 흘려 물러나지도 못하는지 (규칙서 RL-222)</summary>
        bool Bound { get; }
        /// <summary>틈이 생겨 더 잘 맞는지 (규칙서 RL-222)</summary>
        bool Opened { get; }
        /// <summary>보급이 이어졌는지 (규칙서 RL-461)</summary>
        Supply Supply { get; }
    }

    public interface ICastle : IShooter
    {
        string Name { get; }
        /// <summary>관문이나 항구면 참. 주인의 부대가 지나갈 수 있다 (규칙서 RL-407, RL-415).</summary>
        bool IsPost { get; }
        /// <summary>강둑에 붙어 배를 타고 내리는 항구면 참</summary>
        bool IsPort { get; }
        HexCoord Coord { get; }
        int Troops { get; }
        int Defense { get; }
        int MaxDefense { get; }
        /// <summary>성벽이 두꺼워 맨손으로는 잘 허물지 못하는지 (규칙서 RL-409)</summary>
        bool Thick { get; }
        /// <summary>관문이 보는 방향 (Hex.Directions의 번호). 성과 항구는 null (규칙서 RL-427)</summary>
        (double East, double South)? Facing { get; }
        /// <summary>남은 재료로 지을 수 있는 화살탑과 쇠사슬의 수 (규칙서 RL-416)</summary>
        int Towers { get; }
        int Chains { get; }
    }

    /// <summary>
    /// 전장의 모습. 실제 상태와 세력이 아는 정보(FactionView)가 모두 이 모양이라,
    /// 미리보기와 실제 판정이 같은 계산을 쓴다 (DC-35).
    /// </summary>
    public interface IBattlefield
    {
        Rules Rules { get; }
        HexMap Map { get; }
        /// <summary>그 세력이 아는 지도. 모르는 산길은 산이다 (규칙서 RL-424, DC-53).</summary>
        HexMap MapOf(string factionId);
        IReadOnlyList<ICombatant> Units { get; }
        IReadOnlyList<ICastle> Castles { get; }
        IReadOnlyList<IWork> Works { get; }
        IReadOnlyList<Narrow> Narrows { get; }
    }

    /// <summary>주장과 부장을 합친 부대의 능력 (규칙서 RL-201)</summary>
    public sealed class UnitProfile
    {
        public Branch Branch { get; }
        public OfficerStats Stats { get; }
        public Aptitude Aptitude { get; }
        public IReadOnlyList<Trait> Traits { get; }
        /// <summary>쓸 수 있는 전법. 병과의 기본 전법이 맨 앞이다 (규칙서 RL-203).</summary>
        public IReadOnlyList<Tactic> Tactics { get; }
        /// <summary>병과의 전법이지만 적성이 모자라 아직 쓰지 못하는 것</summary>
        public IReadOnlyList<Tactic> Locked { get; }
        public MoveProfile Move { get; }
        public int MoveBudget { get; internal set; }
        public bool IgnoreZoc { get; internal set; }
        public int Range => Branch == Branch.Belfry ? 3 : Branch == Branch.Bow ? 2 : 1;
        /// <summary>싸움에 쓰는 힘. 병기는 무력 대신 지력으로 다룬다 (규칙서 RL-423).</summary>
        public int Force => Branch.IsEngine() ? Stats.Intel : Stats.Might;

        public UnitProfile(IReadOnlyList<Officer> officers, Branch branch, IReadOnlyList<Tactic> tactics)
        {
            Branch = branch;
            Stats = new OfficerStats
            {
                Lead = officers.Max(o => o.Stats.Lead),
                Might = officers.Max(o => o.Stats.Might),
                Intel = officers.Max(o => o.Stats.Intel),
                Politics = officers.Max(o => o.Stats.Politics),
                Charm = officers.Max(o => o.Stats.Charm),
            };
            Aptitude = officers.Max(o => o.Aptitudes[branch]);
            Traits = officers.Select(o => o.Trait).Distinct().ToList();
            List<Tactic> mine = tactics.Where(t => t.Branch == branch && (t.OfficerId == null || officers.Any(o => o.Id == t.OfficerId)))
                .OrderBy(t => t.OfficerId != null).ToList();
            Tactics = mine.Where(t => Aptitude >= t.Aptitude).ToList();
            Locked = mine.Where(t => Aptitude < t.Aptitude).ToList();
            Move = new MoveProfile(branch);
            MoveBudget = Movement.BaseMove(branch);
            foreach (Trait trait in Traits) TraitRules.ApplyMove(trait, this);
        }
    }

    public static class Battlefields
    {
        public static int Distance(HexCoord from, IShooter place) => place.Cells.Min(c => Hex.Distance(from, c));

        /// <summary>차례 끝에 쏘는 것들. 이 순서대로 쏜다.</summary>
        public static IEnumerable<IShooter> Shooters(this IBattlefield field) => field.Castles.Concat<IShooter>(field.Works);

        /// <summary>"복양성", "호로관", "연진 항구"처럼 부르는 이름</summary>
        public static string Title(this ICastle castle) => castle.IsPort ? castle.Name + " 항구" : castle.IsPost ? castle.Name : castle.Name + "성";

        public static string Title(this IShooter place) => place is ICastle castle ? castle.Title() : Works.Name(((IWork)place).Kind);

        /// <summary>그 칸이 관문의 안쪽인지. 성과 항구는 늘 아니다 (규칙서 RL-427).</summary>
        public static bool Behind(this ICastle castle, HexCoord coord)
        {
            if (!castle.Facing.HasValue) return false;
            (double x, double y) = Hex.ToPlane(coord - castle.Coord, 1);
            return x * castle.Facing.Value.East + y * castle.Facing.Value.South < -1e-6;
        }

        /// <summary>그 칸에 서면 배를 탄 것인지 (규칙서 RL-411)</summary>
        public static bool Afloat(this IBattlefield field, HexCoord coord) => field.Map.TryGet(coord, out Terrain terrain) && terrain == Terrain.River;

        /// <summary>여러 턴이 걸리더라도 그 칸까지 길이 이어지는지. 부대와 거점이 막는 것은 보지 않는다.</summary>
        public static bool Leads(this IBattlefield field, ICombatant unit, HexCoord to) =>
            Movement.TravelCostField(field.MapOf(unit.FactionId), unit.Coord, unit.Profile.Move, outward: true).ContainsKey(to);

        public static ICombatant UnitAt(this IBattlefield field, HexCoord coord) =>
            field.Units.FirstOrDefault(u => u.Coord == coord);

        public static ICastle CastleAt(this IBattlefield field, HexCoord coord) =>
            field.Castles.FirstOrDefault(c => c.Cells.Contains(coord));

        /// <summary>밀려나거나 물러나 들어설 수 있는 칸인지. 물과 뭍을 넘나들지 않고(규칙서 RL-413), 좁은 산길로는 들어서지 못한다 (RL-425).</summary>
        public static bool IsFree(this IBattlefield field, HexCoord coord, ICombatant mover) => field.CanStand(coord, mover) && field.UnitAt(coord) == null;

        /// <summary>그 칸에 선 부대가 비켜 주면 들어설 수 있는지</summary>
        public static bool CanStand(this IBattlefield field, HexCoord coord, ICombatant mover) =>
            field.Map.TryGet(coord, out Terrain terrain)
            && Movement.TerrainCost(terrain == Terrain.Trail ? Terrain.Mountain : terrain, mover.Profile.Move) != Movement.Impassable && field.Afloat(coord) == field.Afloat(mover.Coord)
            && field.CastleAt(coord) == null && field.WorkAt(coord) == null;

        public static MoveQuery Query(this IBattlefield field, ICombatant mover) => new MoveQuery
        {
            Map = field.MapOf(mover.FactionId),
            Units = field.Units,
            FactionId = mover.FactionId,
            UnitId = mover.Id,
            Profile = mover.Profile.Move,
            IgnoreZoc = mover.Profile.IgnoreZoc,
            BlockedCities = new HashSet<HexCoord>(field.Castles
                .Where(c => !c.IsPost || c.FactionId != mover.FactionId).SelectMany(c => c.Cells)
                .Concat(field.Works.Where(w => w.Kind == WorkKind.Tower || w.FactionId != mover.FactionId).SelectMany(w => w.Cells))),
            OpenGates = new HashSet<HexCoord>(field.Castles
                .Where(c => c.IsPost && c.FactionId == mover.FactionId).SelectMany(c => c.Cells)
                .Concat(field.Works.Where(w => w.Kind == WorkKind.Chain && w.FactionId == mover.FactionId).SelectMany(w => w.Cells))),
            HostileCities = new HashSet<HexCoord>(field.Castles
                .Where(c => c.FactionId != mover.FactionId && c.Troops > 0).SelectMany(c => c.Cells)
                .Concat(field.Works.Where(w => w.Kind == WorkKind.Tower && w.FactionId != mover.FactionId).SelectMany(w => w.Cells))),
        };
    }
}
