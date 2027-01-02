using System.Collections.Generic;

namespace Sam11.Core
{
    /// <summary>공성 병기: 충차와 정란 (규칙서 RL-404, RL-420~423)</summary>
    public static class Engines
    {
        /// <summary>병기가 아닌, 사람이 싸우는 병과</summary>
        public static readonly IReadOnlyList<Branch> Soldiers = new[] { Branch.Sword, Branch.Spear, Branch.Halberd, Branch.Bow, Branch.Cavalry };

        public static bool IsEngine(this Branch branch) => branch == Branch.Ram || branch == Branch.Belfry;

        /// <summary>멀리 쏘는 병과인지</summary>
        public static bool Shoots(this Branch branch) => branch == Branch.Bow || branch == Branch.Belfry;

        /// <summary>병기의 적성은 지력이 정한다 (규칙서 RL-423).</summary>
        public static Aptitude Aptitude(int intel) => intel >= 90 ? Core.Aptitude.S : intel >= 75 ? Core.Aptitude.A : intel >= 60 ? Core.Aptitude.B : Core.Aptitude.C;
    }
}
