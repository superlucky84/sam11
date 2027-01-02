namespace Sam11.Core
{
    public enum OrderKind { Capture, Destroy, Enter, March, Guard }

    /// <summary>부대에 정해 둔 목표 (규칙서 RL-105)</summary>
    public sealed class Order
    {
        public OrderKind Kind { get; }
        /// <summary>목표 거점이나 적 부대. 칸으로 가는 목표는 null</summary>
        public string TargetId { get; }
        public HexCoord Coord { get; }

        private Order(OrderKind kind, string targetId, HexCoord coord)
        {
            Kind = kind;
            TargetId = targetId;
            Coord = coord;
        }

        public static Order Capture(string castleId) => new Order(OrderKind.Capture, castleId, default);
        public static Order Destroy(string unitId) => new Order(OrderKind.Destroy, unitId, default);
        public static Order Enter(string castleId) => new Order(OrderKind.Enter, castleId, default);
        /// <summary>아군 거점 곁에서 다가온 적을 막는다 (규칙서 RL-117).</summary>
        public static Order Guard(string castleId) => new Order(OrderKind.Guard, castleId, default);
        public static Order March(HexCoord coord) => new Order(OrderKind.March, null, coord);

        /// <summary>이동과 입성 목표의 부대는 먼저 싸움을 걸지 않는다 (규칙서 RL-110).</summary>
        public bool Peaceful => Kind == OrderKind.Enter || Kind == OrderKind.March;
    }

    public enum ActionKind { Wait, Attack, Siege, Confuse, Enter }

    /// <summary>부대의 행동 한 번 (규칙서 RL-103)</summary>
    public readonly struct UnitAction
    {
        public readonly ActionKind Kind;
        /// <summary>상대 부대나 거점. 대기는 null</summary>
        public readonly string TargetId;
        /// <summary>공격에 쓰는 전법. 일반 공격이면 null</summary>
        public readonly string TacticId;

        private UnitAction(ActionKind kind, string targetId, string tacticId = null)
        {
            Kind = kind;
            TargetId = targetId;
            TacticId = tacticId;
        }

        public static readonly UnitAction Wait = new UnitAction(ActionKind.Wait, null);
        public static UnitAction Attack(string unitId, string tacticId = null) => new UnitAction(ActionKind.Attack, unitId, tacticId);
        public static UnitAction Siege(string castleId) => new UnitAction(ActionKind.Siege, castleId);
        public static UnitAction Confuse(string unitId) => new UnitAction(ActionKind.Confuse, unitId);
        public static UnitAction Enter(string castleId) => new UnitAction(ActionKind.Enter, castleId);
    }
}
