using System.Collections.Generic;
using System.Linq;
using Sam11.Core;

namespace Sam11.View
{
    /// <summary>화면에 쓰는 말</summary>
    public static class Words
    {
        private static readonly string[] Branches = { "검병", "창병", "극병", "노병", "기병", "충차", "정란" };
        private static readonly string[] Terrains = { "평지", "숲", "산", "강", "여울", "길", "성", "관문", "구획", "모래톱", "항구", "산길" };
        private static readonly string[] Responses = { "맞받아치기", "굳게 지키기", "흘려 물러나기" };
        private static readonly string[] Meanings = { "다 맞더라도 세게 되친다", "맞지만 덜 다치고 버틴다", "잘 피하지만 맞으면 크게 다친다" };
        private static readonly string[] Modes = { "내가 선택", "장수가 알아서" };
        private static readonly string[] Lands = { "들판", "강가", "산기슭" };
        private static readonly string[] Talents = { "통솔", "무력", "지력", "정치", "매력" };
        private static readonly string[] Yields = { "병사", "창", "극", "노", "군마", "충차", "정란", "치안", "기력" };
        private static readonly string[] Decades = { "상순", "중순", "하순" };

        public static string Of(Branch branch) => Branches[(int)branch];
        /// <summary>그 병과가 드는 무기의 이름. 검병은 들지 않고 병기는 대수로 세므로 null (규칙서 RL-431, RL-451)</summary>
        public static string Arms(Branch branch) => branch == Branch.Spear ? "창" : branch == Branch.Halberd ? "극" : branch == Branch.Bow ? "노" : branch == Branch.Cavalry ? "군마" : null;
        public static string Of(Terrain terrain) => Terrains[(int)terrain];
        public static string Of(Response response) => Responses[(int)response];
        /// <summary>대응을 고르는 방식 (규칙서 RL-224)</summary>
        public static string Of(Responding mode) => Modes[(int)mode];

        /// <summary>대응의 얻는 것과 약점 (규칙서 RL-211). 전법에 막히면 그 이유를 적는다.</summary>
        public static string About(Response response, Tactic tactic) =>
            response == Response.Yield && tactic?.Chase == true ? "이 전법은 따라잡는다"
            : response == Response.Hold && tactic?.Pierce == true ? "이 전법은 지켜도 뚫린다"
            : response == Response.Hold && tactic?.Shift == Shift.Pull ? "이 전법은 지켜도 끌려간다"
            : response == Response.Counter && tactic?.Shift == Shift.Pass ? "지나간 뒤라 반격이 닿지 않는다" : Meanings[(int)response];

        /// <summary>전법이 맞으면 생기는 일 (규칙서 RL-222)</summary>
        public static IEnumerable<string> Effects(AttackForecast f)
        {
            if (f.Tactic == null) yield break;
            if (f.Tactic.Shift != Shift.None) yield return Moved(f);
            if (f.Binds) yield return "발이 묶임";
            if (f.Opens) yield return "틈이 생김";
            if (f.Shock > 0) yield return $"기력 −{f.Shock}";
            if (f.Tactic.Awe > 0) yield return $"옆 부대 기력 −{f.Tactic.Awe}";
            if (f.ConfuseChance > 0) yield return $"혼란 {Percent(f.ConfuseChance)}";
        }

        /// <summary>그 부대와 함께 다칠 부대 (규칙서 RL-227)</summary>
        public static string Together(FactionView view, AttackForecast f) =>
            "함께 다침: " + string.Join(", ", f.Splash.Select(s => $"{view.Unit(s.UnitId).Name} −{s.Damage:N0}{(s.Troops == 0 ? " 무너짐" : "")}"));

        /// <summary>전법이 자리를 어떻게 바꾸는지 (규칙서 RL-226). 굳게 지켜서, 또는 갈 칸이 없어서 그대로일 수도 있다.</summary>
        private static string Moved(AttackForecast f)
        {
            bool held = f.Response == Response.Hold;
            switch (f.Tactic.Shift)
            {
                case Shift.Pull: return f.FoeTo.HasValue ? "한 칸 끌려옴" : "물러설 칸이 없어 끌어오지 못함";
                case Shift.Swap: return f.FoeTo.HasValue ? "서로 자리가 바뀜" : held ? "비켜 주지 않음" : "설 수 없는 땅이라 자리가 바뀌지 않음";
                case Shift.Pass: return f.SelfTo.HasValue ? "뚫고 바로 뒤 칸으로 나감" : held ? "뚫지 못함" : "뒤가 막혀 지나가지 못함";
                default: return f.FoeTo.HasValue ? f.SelfTo.HasValue ? "밀려나고 자리를 뺏김" : "한 칸 밀려남" : f.Crushed ? "밀릴 곳이 없어 더 다침" : "밀려나지 않음";
            }
        }

        public static string Cost(Tactic tactic, int cost) =>
            tactic.MinMorale > tactic.MoraleCost ? $"{tactic.Name} (기력 {tactic.MinMorale}부터, {cost} 씀)" : $"{tactic.Name} (기력 {cost})";

        /// <summary>맡긴 일의 이름 (규칙서 RL-116)</summary>
        public static string Of(OrderKind kind) => kind == OrderKind.Destroy ? "계속 추격하기" : kind == OrderKind.Capture ? "이곳으로 진격하기"
            : kind == OrderKind.Enter ? "이곳으로 돌아가기" : kind == OrderKind.Guard ? "이곳을 지키기" : "이곳까지 행군하기";

        public static string Of(Disposition nature) => nature == null ? "모름" : nature.Name;

        public static string Of(GameDate date) => $"{date.Year}년 {date.Month}월 {Decades[date.Decade - 1]}";

        public static string Of(LandKind land) => Lands[(int)land];
        public static string Of(Talent talent) => Talents[(int)talent];
        /// <summary>그곳을 지키는 힘을 한 줄로</summary>
        /// <summary>기력과 정신력. 적의 정신력은 모른다 (규칙서 RL-218).</summary>
        public static string Vigor(KnownUnit unit) => $"기력 {unit.Morale}" + (unit.Own == null ? "" : $" · 정신 {unit.Own.Spirit}");

        /// <summary>내 부대의 보급 (규칙서 RL-461)</summary>
        /// <param name="lasts">지닌 병량이 버티는 턴</param>
        public static string About(SupplyLine line, int lasts) => line.State == Supply.Cut ? $"보급이 끊겼습니다: {line.Why}. 지닌 병량으로 {lasts}턴을 버팁니다."
            : $"보급이 이어져 있습니다. {(line.From == null ? "" : line.From.Name + "에서 ")}병량이 저절로 오고, 기력과 정신력이 더 빨리 돌아옵니다.";

        /// <summary>부대 카드의 한 줄</summary>
        public static string Brief(SupplyLine line) => line.State == Supply.Cut ? $"보급 끊김: {line.Why}" : $"{(line.From == null ? "" : line.From.Name + "에서 ")}보급이 와 기력과 정신력이 빨리 돌아옵니다.";

        /// <summary>그곳에 닿으면 보급이 어떻게 될지 (규칙서 RL-461)</summary>
        public static string Ahead(SupplyLine line) => line.State == Supply.Cut ? $"그곳에는 보급이 닿지 않습니다: {line.Why}. 실은 병량으로만 버팁니다."
            : $"그곳까지 보급이 이어집니다. 모자라면 {line.From.Name}에서 열흘에 {line.Cost:N0}씩 나갑니다.";

        public static string Guard(Hold hold) => $"지키는 병사 {hold.Troops:N0} · 성벽 {hold.Defense:N0}" + (hold.Thick ? " (두꺼움)" : "");

        /// <summary>맡긴 일로 얻는 것</summary>
        public static string Of(Yield yield) => Yields[(int)yield];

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
                    Percent(f.HitChance), $"{f.Damage:N0}{(f.Kills ? " 무너짐" : f.Guard > 0 ? $" (−{Percent(f.Guard)})" : "")}", Counter(f),
                };
        }

        public static string Counter(AttackForecast f) => f.CounterDamage > 0 ? $"{Percent(f.CounterChance)} · {f.CounterDamage:N0}" : "없음";

        /// <summary>표에 넣지 않은 나머지 결과</summary>
        public static IEnumerable<string> Notes(FactionView view, IReadOnlyList<AttackForecast> forecasts)
        {
            AttackForecast any = forecasts[0];
            yield return $"맞으면 회심 {Percent(any.CritChance)}" + (any.Tactic == null && any.ConfuseChance > 0 ? $",  혼란 {Percent(any.ConfuseChance)}" : "");
            if (any.Boat < 1) yield return $"물 위의 싸움이라 피해가 {Percent(1 - any.Boat)} 줄었습니다. 노병은 줄지 않습니다.";
            if (any.OnWall) yield return $"성벽에 올라 쏘아 피해가 {view.Rules.Siege.WallPower:0.#}배입니다.";
            if (any.Sheltered) yield return $"성벽이 가려 피해가 {Percent(1 - view.Rules.Siege.Shelter)} 줄어듭니다.";
            if (any.Tactic != null)
                foreach (IGrouping<string, AttackForecast> same in forecasts.GroupBy(f => string.Join(", ", Effects(f))))
                    yield return (same.Count() == forecasts.Count ? "맞으면 " : string.Join("·", same.Select(f => Of(f.Response.Value))) + "면 ") + same.Key;
            if (any.Splash.Count > 0) yield return "맞으면 " + Together(view, any);
            else if (any.Tactic?.Line > 0) yield return "바로 뒤에 선 적이 없어 노린 부대만 찌릅니다.";
            else if (any.Tactic?.Spread > 0) yield return "옆에 붙어 선 적이 없어 노린 부대만 맞습니다.";
            if (forecasts.Any(f => f.Silenced)) yield return any.Tactic.Shift == Shift.Pass ? "뚫고 지나가면 반격하지 못합니다." : "맞아서 밀려나면 반격하지 못합니다.";
            if (any.Likelihood == null) yield return "적장의 기질을 알아내면 가능성이 보입니다.";
        }

        /// <summary>병기 부대가 하는 일과 약점 (규칙서 RL-420~423). 병기가 아니면 없다.</summary>
        public static IEnumerable<string> About(FactionView view, Branch branch)
        {
            EngineRules rules = view.Rules.Engine;
            if (branch == Branch.Ram) yield return $"성벽에 붙어 들이받습니다. 성벽을 크게 깎고 수비병은 거의 못 줄입니다. 화살에는 {Percent(1 - rules.Roof)} 덜 다칩니다.";
            else if (branch == Branch.Belfry) yield return $"세 칸 밖에서 성벽 너머의 수비병을 쏩니다. 옆 칸의 적에게는 힘이 {Percent(rules.BelfryAdjacent)}입니다.";
            else yield break;
            yield return "숲, 여울, 산, 강에 못 갑니다. 흘려 물러나지 못하고 전법이 없습니다. 무력 대신 지력으로 싸웁니다.";
        }

        /// <summary>방어 시설이 하는 일 (규칙서 RL-416~418)</summary>
        public static IEnumerable<string> About(FactionView view, WorkKind kind)
        {
            if (kind == WorkKind.Tower)
            {
                yield return $"주인의 차례가 끝날 때 {view.Rules.Siege.ShotRange}칸 안의 적 하나를 쏩니다. 배를 탄 적에게는 {view.Rules.Works.TowerBoat:0.#}배로 아픕니다.";
                yield return "둘레에서 적의 이동이 멈추고, 이 칸에는 누구도 들어가지 못합니다.";
            }
            else
            {
                yield return "적의 배가 지나가지 못합니다. 주인의 배는 지나가되 이 칸에 멈추지 못합니다.";
                yield return "옆 칸에서만 끊을 수 있고, 노병은 절반의 힘만 냅니다.";
            }
        }

        /// <summary>지은 시설의 주인과 내구</summary>
        public static string State(KnownWork work, string owner) =>
            $"{owner}   내구 {work.Defense:N0} / {work.MaxDefense:N0}" + (work.Done ? "" : "   짓는 중 (주인의 다음 차례에 완성)");

        public static string Percent(double chance) => $"{chance * 100:0}%";

        /// <summary>강, 모래톱, 산길이 하는 일 (규칙서 RL-411, RL-412, RL-425). 산에는 산길의 소문을 적는다.</summary>
        public static IEnumerable<string> About(FactionView view, Terrain terrain)
        {
            if (terrain == Terrain.River && !view.Castles.Any(c => c.IsPort)) yield return "항구가 없어 건너지 못합니다.";
            else if (terrain == Terrain.River)
            {
                yield return "배를 타고 다닙니다. 제 편 항구에서 타고, 모래톱이나 제 편 항구에 내립니다.";
                yield return $"물 위에서는 피해를 {Percent(view.Rules.Terrain[terrain] - 1)} 더 받고, 노병만 제 힘을 냅니다.";
            }
            else if (terrain == Terrain.Shore)
            {
                yield return "배를 댈 수 있는 모래톱입니다. 내리면 그 턴의 이동이 끝나고, 다시 배를 타지는 못합니다.";
                yield return $"여기 선 부대는 피해를 {Percent(view.Rules.Terrain[terrain] - 1)} 더 받습니다.";
            }
            else if (terrain == Terrain.Trail)
            {
                yield return $"산을 넘어 관문의 뒤로 가는 길입니다. 한 턴에 세 칸을 가고, 한 칸마다 병사 {Percent(view.Rules.Trail.TroopsLoss)}와 기력 {view.Rules.Trail.MoraleLoss:0}을 잃습니다.";
                yield return $"여기 선 부대는 피해를 {Percent(view.Rules.Terrain[terrain] - 1)} 더 받고 물러나지 못합니다. 공성 병기는 못 갑니다.";
            }
            else if (terrain == Terrain.Mountain && view.TrailRumor && view.Trails.Count == 0)
                yield return "이 둘레의 산에 숨은 길이 있다는 소문이 돕니다. 부장을 보내 찾을 수 있습니다.";
        }

        /// <summary>산길로 가면서 잃는 것 (규칙서 RL-425)</summary>
        public static string Toll(FactionView view, KnownUnit unit, int steps) =>
            $"산길을 {steps}칸 지나며 병사 {Trails.TroopsLost(view.Rules, unit.Troops, steps):N0}명과 기력 {Korean.Object(Trails.MoraleLost(view.Rules, unit.Morale, steps).ToString())} 잃습니다. 이동을 취소할 수 없습니다.";

        /// <summary>부장이 나간 동안 부대가 잃는 것 (규칙서 RL-426)</summary>
        public static string Without(KnownUnit unit, KnownOfficer officer)
        {
            var lost = new List<string>();
            void Drop(string name, System.Func<OfficerStats, int> of)
            {
                int now = unit.Officers.Max(o => of(o.Stats)), then = unit.Officers.Where(o => o != officer).Max(o => of(o.Stats));
                if (then < now) lost.Add($"{name} {now}→{then}");
            }
            Drop("통솔", s => s.Lead);
            Drop("무력", s => s.Might);
            Drop("지력", s => s.Intel);
            lost.Add($"특기 {officer.Trait.Name} 없음");
            return string.Join(", ", lost);
        }

        /// <summary>싸움을 시작할 때 산길에 대해 아는 것</summary>
        public static string Rumor(FactionView view) => view.Trails.Count > 0
            ? $"우리만 아는 길이 있습니다: {string.Join(", ", view.Trails.Select(t => t.Name))}. 적이 부장을 보내면 찾아낼 수 있습니다."
            : "이 둘레의 산에 숨은 길이 있다는 소문이 돕니다. 부대의 [산길 찾기]로 부장을 보내 알아보세요.";

        /// <summary>배를 탄 부대에게 알리는 말 (규칙서 RL-413)</summary>
        public static string Aboard(FactionView view, KnownUnit unit)
        {
            string open = $"배를 탔습니다. 피해를 {Percent(view.Rules.Terrain[Terrain.River] - 1)} 더 받습니다.";
            double power = view.Rules.Boat[unit.Profile.Branch];
            return power < 1 ? open + $" 주는 피해가 {Percent(1 - power)} 줄고 전법을 못 씁니다." : open;
        }

        /// <summary>적 성이나 화살탑의 화살이 닿는 자리에 선 부대에게 알리는 말 (규칙서 RL-403, RL-417)</summary>
        public static string Covered(FactionView view, IShooter shooter, KnownUnit unit) =>
            $"{shooter.Title()}의 화살이 닿는 자리입니다. 겨누면 −{Combat.ShotDamage(view, shooter, unit):N0}";

        /// <summary>거점의 성벽이 하는 일 (규칙서 RL-403, RL-407, RL-409, RL-410)</summary>
        public static IEnumerable<string> About(FactionView view, KnownCastle castle)
        {
            SiegeRules rules = view.Rules.Siege;
            bool ours = castle.FactionId == view.FactionId;
            yield return $"{(ours ? "우리" : "저쪽")} 차례가 끝날 때 성벽에서 {rules.ShotRange}칸 안의 적 하나를 쏩니다.";
            if (castle.IsPort) yield return ours ? "우리 부대는 여기서 배를 타고 내립니다. 이 칸에 멈추지는 못합니다." : "배에서도 칠 수 있지만, 함락은 뭍에 내린 부대만 합니다.";
            else if (castle.IsPost) yield return ours ? "우리 부대는 지나갈 수 있지만 이 칸에 멈추지는 못합니다." : "함락하기 전에는 지나가지 못합니다.";
            if (castle.Thick) yield return $"성벽이 두껍습니다. 충차나 정란이 아니면 피해가 {Percent(1 - rules.ThickWall)} 줄어듭니다." + (castle.Facing.HasValue ? " 안쪽은 두껍지 않습니다." : "");
            if (ours) yield return $"바로 옆에 선 노병은 성벽에 올라 {2 + rules.WallReach}칸까지 쏘고 피해가 {rules.WallPower:0.#}배입니다.";
        }

        public static IEnumerable<string> Of(SiegeForecast f)
        {
            yield return $"성벽 −{f.WallDamage:N0},  수비병 −{f.TroopsDamage:N0}" + (f.Behind ? "  (뒤쪽이라 두껍지 않음)" : "");
            yield return f.Falls ? "함락됩니다!" : f.CounterDamage > 0 ? $"성벽의 반격 {f.CounterDamage:N0}" : "성벽의 반격이 닿지 않습니다.";
            if (f.Afloat) yield return "배에서는 함락하지 못합니다. 뭍에 내린 부대가 쳐야 합니다.";
        }
    }
}
