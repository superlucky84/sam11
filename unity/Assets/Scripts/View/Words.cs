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
        private static readonly string[] Responses = { "맞받아치기", "굳게 지키기", "흘려 물러나기" };
        private static readonly string[] Meanings = { "다 맞더라도 세게 되친다", "덜 다치고 약하게 되친다", "잘 피하지만 맞으면 크게 다친다" };
        private static readonly string[] Decades = { "상순", "중순", "하순" };

        public static string Of(Branch branch) => Branches[(int)branch];
        public static string Of(Terrain terrain) => Terrains[(int)terrain];
        public static string Of(Response response) => Responses[(int)response];
        /// <summary>대응의 얻는 것과 약점 (규칙서 RL-211)</summary>
        public static string About(Response response) => Meanings[(int)response];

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

        /// <summary>그 기질의 주장이 가장 자주 하는 대응</summary>
        public static string Usual(Disposition nature)
        {
            string even = Most(nature.Even), outnumbered = Most(nature.Outnumbered);
            return even == outnumbered ? even : $"{even}, 밀리면 {outnumbered}";
        }

        private static string Most(IReadOnlyDictionary<Response, double> odds) => Of(odds.OrderByDescending(o => o.Value).First().Key);

        /// <summary>적의 대응마다 한 줄씩, 공격의 결과를 적은 표 (규칙서 RL-213)</summary>
        public static IEnumerable<string[]> Table(IReadOnlyList<AttackForecast> forecasts)
        {
            yield return new[] { "적의 대응", "가능성", "명중", "피해", "받을 반격" };
            foreach (AttackForecast f in forecasts)
                yield return new[]
                {
                    f.Response.HasValue ? Of(f.Response.Value) : "대응 못 함", f.Likelihood.HasValue ? Percent(f.Likelihood.Value) : "?",
                    Percent(f.HitChance), $"{f.Damage:N0}{(f.Kills ? " 무너짐" : "")}", Counter(f),
                };
        }

        public static string Counter(AttackForecast f) => f.CounterDamage > 0 ? $"{Percent(f.CounterChance)} · {f.CounterDamage:N0}" : "없음";

        /// <summary>표에 넣지 않은 나머지 결과</summary>
        public static IEnumerable<string> Notes(IReadOnlyList<AttackForecast> forecasts)
        {
            AttackForecast any = forecasts[0];
            yield return $"맞으면 회심 {Percent(any.CritChance)}" + (any.ConfuseChance > 0 ? $",  혼란 {Percent(any.ConfuseChance)}" : "");
            if (any.Likelihood == null) yield return "적장의 기질을 알아내면 가능성이 보입니다.";
        }

        public static string Percent(double chance) => $"{chance * 100:0}%";

        public static IEnumerable<string> Of(SiegeForecast f)
        {
            yield return $"성벽 −{f.WallDamage:N0},  수비병 −{f.TroopsDamage:N0}";
            yield return f.Falls ? "성이 함락됩니다!" : $"성의 반격 {f.CounterDamage:N0}";
        }
    }
}
