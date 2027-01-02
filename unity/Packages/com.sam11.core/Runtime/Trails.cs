using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>산을 넘는 숨은 길 (규칙서 RL-424). 이어진 산 칸들이며 양 끝으로만 드나든다.</summary>
    public sealed class Trail
    {
        public string Id, Name;
        public IReadOnlyList<HexCoord> Cells;
        /// <summary>처음부터 아는 세력</summary>
        internal IReadOnlyList<string> KnownBy;
    }

    /// <summary>산길을 찾으러 나간 부장 (규칙서 RL-426, DC-29)</summary>
    internal sealed class Scout
    {
        public Officer Officer;
        /// <summary>돌아올 턴</summary>
        public int Back;
        /// <summary>보낼 때 부대가 있던 자리. 그 둘레를 뒤진다.</summary>
        public HexCoord From;
    }

    /// <summary>산길을 찾고 지나는 규칙 (규칙서 RL-424~427)</summary>
    public static class Trails
    {
        /// <summary>부장이 돌아올 때까지 걸리는 턴</summary>
        public static int ScoutTurns(Rules rules, OfficerStats officer) =>
            officer.Intel >= rules.Trail.QuickIntel ? 1 : officer.Intel >= rules.Trail.FairIntel ? 2 : 3;

        /// <summary>그 자리에서 뒤지는 칸</summary>
        public static bool InReach(Rules rules, HexCoord from, HexCoord cell) => Hex.Distance(from, cell) <= rules.Trail.ScoutReach;

        /// <summary>산길을 그만큼 지날 때 잃는 병사</summary>
        public static int TroopsLost(Rules rules, int troops, int cells) => Rules.Round(troops * Math.Min(1, rules.Trail.TroopsLoss * cells));

        /// <summary>산길을 그만큼 지날 때 잃는 기력</summary>
        public static int MoraleLost(Rules rules, int morale, int cells) => Math.Min(morale, (int)rules.Trail.MoraleLoss * cells);

        /// <summary>그 길로 가면서 들어서는 산길의 칸 수</summary>
        public static int Count(HexMap map, HexPath path) => path.Steps.Skip(1).Count(c => map[c] == Terrain.Trail);
    }
}
