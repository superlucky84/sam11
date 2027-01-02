namespace Sam11.Core
{
    /// <summary>부대의 보급 (규칙서 RL-460, RL-461)</summary>
    public enum Supply
    {
        /// <summary>보급이 없는 싸움이다. 나라와 따로 치르는 연습 전투가 그렇다.</summary>
        None,
        Linked,
        Cut,
    }

    /// <summary>보급이 끊긴 까닭</summary>
    public enum SupplyGap
    {
        None,
        /// <summary>가장 짧은 길에 남의 관문이나 항구가 있다.</summary>
        Held,
        /// <summary>그 길의 길목이나 병량을 대는 도시가 에워싸였다.</summary>
        Siege,
        /// <summary>이어질 도시나 길이 없다.</summary>
        Lost,
    }

    /// <summary>떠나온 도시에서 부대까지 이어진 보급로 (규칙서 RL-460)</summary>
    public sealed class SupplyLine
    {
        public Supply State { get; internal set; }
        public SupplyGap Gap { get; internal set; }
        /// <summary>보급의 근거지. 아직 살피지 않았거나 도시가 없으면 null</summary>
        public WorldCity From { get; internal set; }
        /// <summary>막고 있는 길목이나 에워싸인 도시. 그런 곳이 없으면 null</summary>
        public WorldPlace Block { get; internal set; }
        /// <summary>막고 있는 나라의 이름. 남이 막은 것이 아니면 null</summary>
        public string Holder { get; internal set; }
        /// <summary>부대가 있는 곳</summary>
        public WorldPoint At { get; internal set; }
        /// <summary>가장 짧은 길의 힘 (m)</summary>
        public double Length { get; internal set; }

        /// <summary>끊긴 까닭을 적은 짧은 말. 끊기지 않았으면 null</summary>
        public string Why => Gap == SupplyGap.Held ? $"{Holder}군이 {Korean.Object(Block.Name)} 막고 있음" : Gap == SupplyGap.Siege ? $"{Korean.Subject(Block.Name)} 에워싸임"
            : Gap == SupplyGap.Lost ? "이어질 도시가 없음" : null;

        /// <summary>싸움이 열릴 때 이미 나와 있던 부대. 첫 열흘이 가면 제대로 살핀다.</summary>
        internal static SupplyLine Assumed => new SupplyLine { State = Supply.Linked };
    }
}
