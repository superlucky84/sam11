using System.Collections.Generic;
using System.Linq;
using Sam11.Core;

namespace Sam11.View
{
    /// <summary>화면에 쓰는 말</summary>
    public static class Words
    {
        private static readonly string[] Branches = { "검병", "창병", "극병", "노병", "기병" };
        private static readonly string[] Terrains = { "평지", "숲", "산", "강", "여울", "길", "성", "관문", "구획" };
        private static readonly string[] Stances = { "맞받아치기", "굳게 지키기", "흘려 물러나기" };
        private static readonly string[] Decades = { "상순", "중순", "하순" };

        public static string Of(Branch branch) => Branches[(int)branch];
        public static string Of(Terrain terrain) => Terrains[(int)terrain];
        public static string Of(Stance stance) => Stances[(int)stance];

        /// <summary>맡긴 일의 이름 (규칙서 RL-116)</summary>
        public static string Of(OrderKind kind) => kind == OrderKind.Destroy ? "계속 추격하기" : kind == OrderKind.Capture ? "성으로 진격하기"
            : kind == OrderKind.Enter ? "성으로 돌아가기" : "이곳까지 행군하기";

        public static string Of(Disposition nature) => nature == null ? "모름" : nature.Name;

        /// <summary>시나리오가 시작한 날에서 지난 턴만큼 나아간 날짜 (한 턴은 열흘)</summary>
        public static string Date(Scenario scenario, int turn)
        {
            int decades = (scenario.Year * 12 + scenario.Month - 1) * 3 + scenario.Decade - 1 + turn - 1;
            return $"{decades / 36}년 {decades / 3 % 12 + 1}월 {Decades[decades % 3]}";
        }

        public static string Natural(Disposition nature) => nature.StanceEven == nature.StanceOutnumbered
            ? Of(nature.StanceEven)
            : $"{Of(nature.StanceEven)}, 밀리면 {Of(nature.StanceOutnumbered)}";

        public static IEnumerable<string> Of(IReadOnlyList<AttackForecast> forecasts, int troops)
        {
            if (forecasts.Count > 1) yield return "적장의 기질을 아직 몰라 셋 중 무엇으로 나올지 모릅니다.";
            foreach (AttackForecast f in forecasts)
            {
                string stance = f.Stance.HasValue ? Of(f.Stance.Value) : "혼란으로 대응 못 함";
                string after = f.Effect == StanceEffect.YieldBlocked ? "물러날 곳 없음"
                    : f.YieldTo.HasValue ? "한 칸 물러남" : f.CounterDamage > 0 ? $"반격 {f.CounterDamage:N0}" : "반격 없음";
                yield return $"{stance}:  피해 {f.Damage:N0}{(f.Damage >= troops ? " (무너짐)" : "")},  {after}";
            }
            AttackForecast any = forecasts[0];
            yield return $"회심 {Percent(any.CritChance)}" + (any.ConfuseChance > 0 ? $",  혼란 {Percent(any.ConfuseChance)}" : "");
        }

        private static string Percent(double chance) => $"{chance * 100:0}%";

        public static IEnumerable<string> Of(SiegeForecast f)
        {
            yield return $"성벽 −{f.WallDamage:N0},  수비병 −{f.TroopsDamage:N0}";
            yield return f.Falls ? "성이 함락됩니다!" : $"성의 반격 {f.CounterDamage:N0}";
        }

        /// <summary>가능성의 범위. 하나뿐이면 그 값만 쓴다.</summary>
        public static string Of(IReadOnlyList<ConfuseForecast> forecasts)
        {
            double low = forecasts.Min(f => f.Chance), high = forecasts.Max(f => f.Chance);
            return high - low < .005 ? Percent(low) : $"{Percent(low)}~{Percent(high)}";
        }
    }
}
