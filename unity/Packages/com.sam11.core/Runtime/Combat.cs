using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>상대가 한 가지로 대응했을 때의 공격 결과</summary>
    public sealed class AttackForecast
    {
        /// <summary>맞는 부대가 성벽에 가렸는지, 쏘는 노병이 성벽에 올랐는지 (규칙서 RL-408, RL-410)</summary>
        public bool Sheltered, OnWall;
        /// <summary>물 위의 싸움이라 치는 쪽이 내는 힘의 비율. 뭍이면 1 (규칙서 RL-413)</summary>
        public double Boat;
        /// <summary>일반 공격이면 null</summary>
        public Tactic Tactic;
        /// <summary>혼란에 빠져 대응하지 못하면 null</summary>
        public Response? Response;
        /// <summary>이 대응이 나올 가능성. 상대의 기질을 모르면 null (규칙서 RL-213)</summary>
        public double? Likelihood;
        /// <summary>굳게 지키면 늘 1이다.</summary>
        public double HitChance;
        /// <summary>굳게 지켜 줄어드는 피해의 비율. 피해에 이미 들어 있다 (규칙서 RL-225).</summary>
        public double Guard;
        /// <summary>맞았을 때의 피해</summary>
        public int Damage;
        public int CritDamage;
        /// <summary>맞았을 때 회심일 확률</summary>
        public double CritChance;
        /// <summary>맞았을 때 혼란에 빠뜨릴 확률</summary>
        public double ConfuseChance;
        /// <summary>회심이 아니어도 맞으면 무너지는지</summary>
        public bool Kills;
        /// <summary>반격하지 못하면 0</summary>
        public int CounterDamage;
        public double CounterChance;
        /// <summary>빗나갔을 때 상대가 물러날 칸</summary>
        public HexCoord? YieldTo;

        // 전법이 맞았을 때 생기는 일 (규칙서 RL-222, RL-226, RL-227)
        /// <summary>맞은 부대가 옮겨질 칸과 친 부대가 옮겨 갈 칸. 그대로면 null</summary>
        public HexCoord? FoeTo, SelfTo;
        /// <summary>함께 다칠 다른 부대</summary>
        public IReadOnlyList<Splash> Splash = Array.Empty<Splash>();
        /// <summary>밀릴 곳이 없어 더 다치는지. 피해에 이미 들어 있다.</summary>
        public bool Crushed;
        public bool Binds, Opens;
        /// <summary>맞은 부대가 더 잃는 기력</summary>
        public int Shock;
        /// <summary>맞으면 반격이 닿지 않는지. 밀려났거나, 친 부대가 지나간 뒤다.</summary>
        public bool Silenced;

        /// <summary>여러 번 싸웠을 때 평균으로 주는 피해</summary>
        public double ExpectedDamage => HitChance * (Damage + CritChance * (CritDamage - Damage));
        /// <summary>여러 번 싸웠을 때 평균으로 받는 반격</summary>
        public double ExpectedCounter => CounterChance * CounterDamage * (Kills || Silenced ? 1 - HitChance : 1);

        /// <summary>전법의 효과가 몇 개 몫인지. 맡긴 부대와 AI가 어림할 때 쓴다.</summary>
        internal double Effects => Kills ? 0 : (Tactic?.Push == true && FoeTo.HasValue ? 1 : 0) + (Binds ? 1 : 0) + (Opens ? 1 : 0)
            + (Shock + (Tactic?.Awe ?? 0)) / 15.0 + ConfuseChance * 3;
    }

    /// <summary>노린 부대와 함께 다치는 부대 (규칙서 RL-227)</summary>
    public sealed class Splash
    {
        public string UnitId { get; internal set; }
        public int Damage { get; internal set; }
        /// <summary>다친 뒤에 남는 병력. 0이면 무너진다.</summary>
        public int Troops { get; internal set; }
    }

    public sealed class SiegeForecast
    {
        public int WallDamage;
        public int TroopsDamage;
        public int CounterDamage;
        public bool Falls;
        /// <summary>두꺼운 관문을 얇은 안쪽에서 치는지 (규칙서 RL-427)</summary>
        public bool Behind;
        /// <summary>배에서 치는지. 배에서는 함락하지 못한다 (규칙서 RL-414).</summary>
        public bool Afloat;
    }

    /// <summary>거점이나 화살탑이 차례 끝에 쏠 부대 (규칙서 RL-403, RL-417)</summary>
    public sealed class ShotForecast
    {
        public string ShooterId, TargetId;
        public int Damage;
    }

    public sealed class ConfuseForecast
    {
        public int MoraleCost;
        public double Chance;
    }

    /// <summary>싸움터에서 물러나면 일어날 일</summary>
    public sealed class RetreatForecast
    {
        /// <summary>물러날 수 없으면 그 이유</summary>
        public string Error;
        /// <summary>맞닿은 적에게 쫓기는지</summary>
        public bool Chased;
        public int Loss;
    }

    /// <summary>
    /// 전투 공식 (규칙서 17장). 난수를 쓰지 않는다.
    /// 상대의 대응은 부르는 쪽이 준다. 실제 판정은 정해진 대응을, 미리보기는 나올 수 있는 대응을 모두 넣는다.
    /// </summary>
    public static class Combat
    {
        /// <summary>공격받은 부대가 고를 수 있는 대응 (규칙서 RL-212). 혼란이면 비어 있다.</summary>
        public static IReadOnlyList<Response> Choices(IBattlefield field, ICombatant attacker, ICombatant defender)
        {
            var choices = new List<Response>();
            if (defender.Composure == Composure.Confused) return choices;
            if (InRange(field, defender, attacker.Coord)) choices.Add(Response.Counter);
            choices.Add(Response.Hold);
            if (!defender.Bound && !defender.Profile.Branch.IsEngine() && YieldTo(field, attacker, defender).HasValue) choices.Add(Response.Yield);
            return choices;
        }

        /// <summary>주장에게 맡겼을 때 각 대응이 나올 가능성 (규칙서 RL-210, RL-214)</summary>
        public static IReadOnlyDictionary<Response, double> Likelihood(
            IBattlefield field, ICombatant attacker, ICombatant defender, Disposition nature, int intel)
        {
            ResponseRules rules = field.Rules.Response;
            IReadOnlyDictionary<Response, double> usual = defender.Troops < attacker.Troops ? nature.Outnumbered : nature.Even;
            double blur = Math.Max(0, Math.Min(1, (intel - rules.ReadableIntel) * rules.BlurPerIntel));
            double Odds(Response r) => usual[r] + (1.0 / usual.Count - usual[r]) * blur;
            IReadOnlyList<Response> choices = Choices(field, attacker, defender);
            double total = choices.Sum(Odds);
            return choices.ToDictionary(r => r, r => Odds(r) / total);
        }

        /// <summary>나올 수 있는 결과들의 평균. 가능성을 모르면 고르게 나온다고 본다.</summary>
        public static double Average(IReadOnlyList<AttackForecast> forecasts, Func<AttackForecast, double> value) =>
            forecasts.Sum(f => value(f) * (f.Likelihood ?? 1.0 / forecasts.Count));

        /// <summary>그 칸에서 공격이 닿는 거리. 아군 거점에 붙어 선 노병은 성벽에 올라 더 멀리 쏜다 (규칙서 RL-410).</summary>
        public static int Reach(IBattlefield field, ICombatant unit, HexCoord from) =>
            unit.Profile.Range + (OnWall(field, unit, from) ? (int)field.Rules.Siege.WallReach : 0);

        /// <summary>그 칸에 서면 아군 거점의 성벽에 올라 쏘는 노병인지 (규칙서 RL-410)</summary>
        public static bool OnWall(IBattlefield field, ICombatant unit, HexCoord from) =>
            unit.Profile.Branch == Branch.Bow && !field.Afloat(from) && field.Castles.Any(c => c.FactionId == unit.FactionId && Battlefields.Distance(from, c) <= 1);

        public static bool InRange(IBattlefield field, ICombatant attacker, HexCoord target)
        {
            int distance = Hex.Distance(attacker.Coord, target);
            return distance >= 1 && distance <= Reach(field, attacker, attacker.Coord);
        }

        public static bool InRange(IBattlefield field, ICombatant attacker, ICastle castle) =>
            Battlefields.Distance(attacker.Coord, castle) <= Reach(field, attacker, attacker.Coord);

        /// <summary>전법에 드는 기력</summary>
        public static int TacticCost(ICombatant unit, Tactic tactic) => Rules.Round(tactic.MoraleCost * TraitRules.MoraleCost(unit.Profile));

        /// <summary>물 위의 싸움에서 그 부대가 내는 힘의 비율. 둘 다 뭍에 있으면 1 (규칙서 RL-413)</summary>
        internal static double Boat(IBattlefield field, ICombatant from, HexCoord target) =>
            field.Afloat(from.Coord) || field.Afloat(target) ? field.Rules.Boat[from.Profile.Branch] : 1;

        /// <summary>그 칸에서 전법을 쓸 수 있는지. 배 위에서는 노병만 쓴다 (규칙서 RL-413).</summary>
        public static bool HasFooting(IBattlefield field, ICombatant unit, HexCoord from) => unit.Profile.Branch == Branch.Bow || !field.Afloat(from);

        public const string NoFooting = "배 위에서는 노병만 전법을 씁니다.";

        /// <summary>지금 자리에서 전법을 쓸 수 없으면 이유, 쓸 수 있으면 null</summary>
        public static string TacticError(IBattlefield field, ICombatant unit, Tactic tactic) =>
            TacticError(unit, tactic) ?? (HasFooting(field, unit, unit.Coord) ? null : NoFooting);

        /// <summary>기력이 모자라 전법을 쓸 수 없으면 이유, 쓸 수 있으면 null</summary>
        public static string TacticError(ICombatant unit, Tactic tactic)
        {
            int need = tactic.MinMorale > tactic.MoraleCost ? tactic.MinMorale : TacticCost(unit, tactic);
            return unit.Morale < need ? $"기력이 {need} 있어야 합니다." : null;
        }

        /// <summary>지금 쉬면 오를 기력 (규칙서 RL-220)</summary>
        public static int RestGain(IBattlefield field, ICombatant unit)
        {
            bool near = field.Units.Any(u => u.FactionId != unit.FactionId && Hex.Distance(u.Coord, unit.Coord) == 1);
            RestRules rules = field.Rules.Rest;
            return Math.Min(100 - unit.Morale, (int)((near ? rules.Near : rules.Morale) * (unit.Supply == Supply.Linked ? rules.Supplied : 1)));
        }

        /// <summary>차례가 돌아올 때마다 되찾는 정신력 (규칙서 RL-218, RL-462)</summary>
        public static int SpiritRegen(Rules rules, ICombatant unit) =>
            (int)(unit.Supply == Supply.Linked ? rules.Focus.SuppliedRegen : unit.Supply == Supply.Cut ? -rules.Cut.Spirit : rules.Focus.Regen);

        /// <param name="response">혼란에 빠져 대응하지 못하면 null</param>
        /// <param name="tactic">일반 공격이면 null</param>
        public static AttackForecast Attack(IBattlefield field, ICombatant attacker, ICombatant defender, Response? response, Tactic tactic = null)
        {
            ResponseRules rules = field.Rules.Response;
            TraitRules.TacticEffect skill = tactic == null ? new TraitRules.TacticEffect { Power = 1 } : TraitRules.Tactic(attacker.Profile);
            var forecast = new AttackForecast
            {
                Tactic = tactic, Response = response, HitChance = HitChance(field.Rules, attacker, defender, skill.Hit),
            };
            double taken = 1, counter = 0;
            switch (response)
            {
                case Response.Counter:
                    counter = rules.CounterCounter;
                    if (tactic != null) taken = rules.CounterTacticDamage;
                    break;
                case Response.Hold:
                    forecast.HitChance = 1;
                    if (tactic?.Pierce != true) forecast.Guard = HoldGuard(field.Rules, defender);
                    taken = 1 - forecast.Guard;
                    counter = rules.HoldCounter;
                    break;
                case Response.Yield:
                    forecast.YieldTo = YieldTo(field, attacker, defender);
                    if (tactic?.Chase != true) forecast.HitChance *= rules.YieldHit;
                    taken = rules.YieldDamage;
                    break;
            }

            if (tactic != null)
            {
                taken *= tactic.Power * skill.Power;
                forecast.Binds = tactic.Bind;
                forecast.Opens = tactic.Open;
                forecast.Shock = tactic.Shock;
                // 굳게 지키면 자리를 지키지만, 걸어 당기는 것은 버티지 못한다.
                if (response != Response.Hold || tactic.Pierce || tactic.Shift == Shift.Pull)
                {
                    (forecast.FoeTo, forecast.SelfTo) = Relocate(field, attacker, defender, tactic.Shift);
                    if (tactic.Push && !forecast.FoeTo.HasValue)
                    {
                        forecast.Crushed = true;
                        taken *= field.Rules.Tactic.CrushDamage;
                    }
                    if (forecast.FoeTo.HasValue || forecast.Crushed) forecast.Shock += skill.PushShock;
                }
            }

            forecast.Sheltered = Sheltered(field, attacker, defender);
            forecast.OnWall = OnWall(field, attacker, attacker.Coord);
            forecast.Boat = Boat(field, attacker, defender.Coord);
            double close = Close(field.Rules, attacker, defender);
            TraitRules.AttackEffect effect = TraitRules.Attack(attacker.Profile, defender.Profile, field.Map[defender.Coord]);
            forecast.Damage = Damage(field, attacker, defender, close * taken, effect.Power);
            forecast.CritDamage = Rules.Round(forecast.Damage * field.Rules.Attack.CritDamage);
            forecast.Kills = forecast.Damage >= defender.Troops;
            if (tactic?.Line > 0 || tactic?.Spread > 0) forecast.Splash = Around(field, attacker, defender, tactic, close * tactic.Power * skill.Power);
            int might = attacker.Profile.Force - defender.Profile.Force;
            forecast.CritChance = Math.Max(.02, Math.Min(.95,
                field.Rules.Attack.CritBase + Math.Max(0, might * field.Rules.Attack.CritPerMight) + effect.Crit + skill.Crit));
            if (defender.Composure == Composure.Steady && !TraitRules.ImmuneToConfusion(defender.Profile))
                forecast.ConfuseChance = Math.Max(effect.Confuse, tactic?.Confuse ?? 0);
            if (counter > 0 && InRange(field, defender, attacker.Coord))
            {
                forecast.CounterChance = HitChance(field.Rules, defender, attacker, field.Rules.Hit.Counter);
                // 바로 옆에서는 정란도 힘을 내지 못한다.
                if (defender.Profile.Branch == Branch.Belfry) counter *= Close(field.Rules, defender, attacker);
                forecast.CounterDamage = Damage(field, defender, attacker, counter,
                    TraitRules.Attack(defender.Profile, attacker.Profile, field.Map[attacker.Coord]).Power);
                HexCoord foe = forecast.FoeTo ?? defender.Coord;
                forecast.Silenced = tactic?.Shift == Shift.Pass && forecast.SelfTo.HasValue
                    || Hex.Distance(foe, forecast.SelfTo ?? attacker.Coord) > Reach(field, defender, foe);
            }
            return forecast;
        }

        /// <summary>전법이 맞으면 적과 내가 갈 칸 (규칙서 RL-222, RL-226)</summary>
        private static (HexCoord? Foe, HexCoord? Self) Relocate(IBattlefield field, ICombatant attacker, ICombatant defender, Shift shift)
        {
            HexCoord mine = attacker.Coord, foe = defender.Coord, behind = foe * 2 - mine, back = mine * 2 - foe;
            // 발이 묶이면 저를 옮기지 못한다.
            bool enters = !attacker.Bound && field.CanStand(foe, attacker), pulls = !attacker.Bound && field.CanStand(mine, defender);
            switch (shift)
            {
                case Shift.Push: return (field.IsFree(behind, defender) ? behind : (HexCoord?)null, null);
                case Shift.Shove when field.IsFree(behind, defender): return (behind, enters ? foe : (HexCoord?)null);
                case Shift.Pull when pulls && field.IsFree(back, attacker): return (mine, back);
                case Shift.Swap when pulls && enters: return (mine, foe);
                case Shift.Pass when enters && field.IsFree(behind, attacker): return (null, behind);
                default: return (null, null);
            }
        }

        /// <summary>노린 부대와 함께 다칠 적 부대들 (규칙서 RL-227)</summary>
        private static IReadOnlyList<Splash> Around(IBattlefield field, ICombatant attacker, ICombatant defender, Tactic tactic, double factor)
        {
            HexCoord behind = defender.Coord * 2 - attacker.Coord;
            double Share(HexCoord c) => tactic.Line > 0 && c == behind ? tactic.Line : tactic.Spread > 0 && Hex.Distance(c, defender.Coord) == 1 ? tactic.Spread : 0;
            return field.Units.Where(u => u.FactionId != attacker.FactionId && u.Id != defender.Id && Share(u.Coord) > 0).Select(u =>
            {
                int damage = Math.Min(u.Troops, Damage(field, attacker, u, factor * Share(u.Coord), TraitRules.Attack(attacker.Profile, u.Profile, field.Map[u.Coord]).Power));
                return new Splash { UnitId = u.Id, Damage = damage, Troops = u.Troops - damage };
            }).ToList();
        }

        /// <summary>쏘는 부대가 옆 칸의 적을 칠 때 내는 힘의 비율</summary>
        private static double Close(Rules rules, ICombatant from, ICombatant to) => Hex.Distance(from.Coord, to.Coord) > 1 ? 1
            : from.Profile.Branch == Branch.Bow ? rules.Attack.BowAdjacent : from.Profile.Branch == Branch.Belfry ? rules.Engine.BelfryAdjacent : 1;

        /// <summary>굳게 지킬 때의 피해 감소율 (규칙서 RL-225)</summary>
        public static double HoldGuard(Rules rules, ICombatant defender)
        {
            ResponseRules r = rules.Response;
            double guard = r.HoldGuard + TraitRules.HoldGuard(defender.Profile);
            if (defender.Focused) guard += r.HoldFocus;
            if (defender.Opened) guard -= r.HoldOpened;
            return Math.Max(0, Math.Min(r.HoldMax, guard));
        }

        private static double HitChance(Rules rules, ICombatant from, ICombatant to, double bonus)
        {
            HitRules hit = rules.Hit;
            double chance = Math.Max(hit.Min, Math.Min(hit.Max, hit.Base + bonus
                + (from.Profile.Stats.Lead - to.Profile.Stats.Lead) * hit.PerLead + (from.Morale - to.Morale) * hit.PerMorale));
            if (from.Focused) chance += rules.Focus.Hit;
            if (to.Focused) chance -= rules.Focus.Hit;
            if (to.Opened) chance += rules.Tactic.OpenHit;
            return Math.Max(rules.Focus.Min, Math.Min(1, chance));
        }

        /// <summary>싸움터에서 물러나면 잃는 것 (규칙서 RL-439)</summary>
        public static RetreatForecast Retreat(IBattlefield field, ICombatant unit, bool acted)
        {
            bool chased = field.Units.Any(u => u.FactionId != unit.FactionId && u.Troops > 0 && Hex.Distance(u.Coord, unit.Coord) == 1);
            return new RetreatForecast
            {
                Error = unit.Composure == Composure.Confused ? "혼란에 빠져 물러나지 못합니다." : unit.Bound ? "발이 묶여 물러나지 못합니다." : acted ? "이번 턴에 이미 행동했습니다." : null,
                Chased = chased, Loss = chased ? Rules.Round(unit.Troops * field.Rules.Turn.RetreatLoss) : 0,
            };
        }

        /// <summary>부대가 열흘에 먹는 병량. 싸울 때나 길을 갈 때나 같고, 보급이 끊기면 는다 (규칙서 RL-433, RL-462).</summary>
        public static int Upkeep(Rules rules, int troops, UnitProfile unit, Supply supply = Supply.None) =>
            Math.Max((int)rules.Turn.MinFood, Rules.Round(troops / rules.Turn.TroopsPerFood * TraitRules.FoodNeed(unit) * (supply == Supply.Cut ? rules.Cut.Food : 1)));

        /// <summary>보급이 끊겨 내려간 기력 (규칙서 RL-462). 이미 한계보다 낮으면 그대로다.</summary>
        public static int Wane(Rules rules, int morale) => Math.Min(morale, Math.Max((int)rules.Cut.MoraleFloor, morale - (int)rules.Cut.Morale));

        /// <summary>병량이 떨어져 열흘에 달아나는 병사</summary>
        public static int Starved(Rules rules, int troops) => Math.Min(troops, Math.Max((int)rules.Turn.MinStarveLoss, Rules.Round(troops * rules.Turn.StarveLoss)));

        /// <summary>집중할 수 없으면 이유, 할 수 있으면 null (규칙서 RL-219)</summary>
        public static string FocusError(Rules rules, ICombatant unit, int spirit) =>
            unit.Composure == Composure.Confused ? "혼란에 빠져 명령을 듣지 못합니다."
            : unit.Focused ? "이미 집중하고 있습니다."
            : spirit < rules.Focus.Cost ? $"정신력이 {rules.Focus.Cost} 있어야 합니다." : null;

        private static double Power(AttackRules rules, UnitProfile unit) => unit.Stats.Lead * rules.LeadWeight + unit.Force * rules.MightWeight;

        private static double Guard(AttackRules rules, UnitProfile unit) =>
            Math.Max(rules.MinGuard, unit.Stats.Lead * rules.GuardLeadWeight + unit.Force * rules.GuardMightWeight);

        /// <summary>적성과 기력이 공격에 곱하는 값</summary>
        private static double Readiness(Rules rules, ICombatant unit) => rules.Aptitude[unit.Profile.Aptitude]
            * (rules.Attack.MoraleBase + unit.Morale / 100.0 * rules.Attack.MoraleWeight);

        /// <summary>화면에 보여 주는 공격력 (규칙서 RL-216). 병력은 들어 있지 않다.</summary>
        public static int AttackPower(Rules rules, ICombatant unit) =>
            Rules.Round(Power(rules.Attack, unit.Profile) * Readiness(rules, unit));

        /// <summary>화면에 보여 주는 방어력 (규칙서 RL-216)</summary>
        public static int DefensePower(Rules rules, ICombatant unit) =>
            Rules.Round(Guard(rules.Attack, unit.Profile) / TraitRules.DamageTaken(unit));

        private static int Damage(IBattlefield field, ICombatant from, ICombatant to, double factor, double traits)
        {
            AttackRules rules = field.Rules.Attack;
            double damage = Math.Sqrt(Math.Max(rules.MinTroops, from.Troops)) * rules.Scale
                * Math.Max(rules.MinRatio, Math.Min(rules.MaxRatio, Power(rules, from.Profile) / Guard(rules, to.Profile)))
                * Readiness(field.Rules, from)
                * field.Rules.Matchup[from.Profile.Branch][to.Profile.Branch]
                * field.Rules.Terrain[field.Map[to.Coord]]
                * (Sheltered(field, from, to) ? field.Rules.Siege.Shelter : 1)
                * (OnWall(field, from, from.Coord) ? field.Rules.Siege.WallPower : 1)
                * Boat(field, from, to.Coord)
                * factor;
            return Math.Max((int)rules.MinDamage, Rules.Round(damage * traits * TraitRules.DamageTaken(to)));
        }

        /// <summary>
        /// 맞는 부대가 제 편 거점의 성벽 너머에 있는지. 두 부대 사이의 칸이 모두 그 거점이어야 한다 (규칙서 RL-408).
        /// 성벽만큼 높은 정란은 너머로 내려다보고 쏜다 (RL-421).
        /// </summary>
        public static bool Sheltered(IBattlefield field, ICombatant from, ICombatant to) =>
            from.Profile.Branch != Branch.Belfry && Hex.Distance(from.Coord, to.Coord) == 2
            && Hex.Directions.Select(d => to.Coord + d).Where(c => Hex.Distance(c, from.Coord) == 1)
                .All(c => field.CastleAt(c)?.FactionId == to.FactionId);

        /// <summary>흘려 물러날 칸. 공격자에게서 멀어지고, 다른 적과 떨어져 있고, 곧은 방향인 칸을 먼저 고른다.</summary>
        private static HexCoord? YieldTo(IBattlefield field, ICombatant attacker, ICombatant defender)
        {
            int distance = Hex.Distance(attacker.Coord, defender.Coord);
            HexCoord straight = defender.Coord * 2 - attacker.Coord;
            int Score(HexCoord c) =>
                field.Units.Count(u => u.FactionId != defender.FactionId && Hex.Distance(u.Coord, c) <= 1) * 10
                - (c == straight ? 1 : 0);
            return Hex.Directions.Select(d => defender.Coord + d)
                .Where(c => Hex.Distance(attacker.Coord, c) == distance + 1 && field.IsFree(c, defender))
                .OrderBy(Score).ThenBy(c => c.Q).ThenBy(c => c.R).Cast<HexCoord?>().FirstOrDefault();
        }

        /// <summary>성벽이나 시설을 한 번 쳐서 깎는 내구</summary>
        internal static int WallDamage(Rules rules, ICombatant attacker, double factor) => OnWalls(rules, attacker, Blow(rules, attacker, factor));

        private static int OnWalls(Rules rules, ICombatant attacker, int blow) => attacker.Profile.Branch == Branch.Ram ? Rules.Round(blow * rules.Engine.RamWall)
            : attacker.Profile.Branch == Branch.Belfry ? Rules.Round(blow * rules.Engine.BelfryWall) : blow;

        /// <summary>한 번 치는 힘. 사람이 치면 그대로 얇은 성벽이 깎이는 내구다.</summary>
        private static int Blow(Rules all, ICombatant attacker, double factor)
        {
            SiegeRules rules = all.Siege;
            UnitProfile unit = attacker.Profile;
            double power = rules.StatBase + (unit.Stats.Lead * rules.LeadWeight + unit.Force * rules.MightWeight) / rules.StatScale;
            return Math.Max((int)rules.MinDamage, Rules.Round(Math.Sqrt(Math.Max(rules.MinTroops, attacker.Troops)) * rules.Scale * power
                * all.Aptitude[attacker.Profile.Aptitude] * TraitRules.Attack(attacker.Profile, null, Terrain.City).Power * factor));
        }

        public static SiegeForecast Siege(IBattlefield field, ICombatant attacker, ICastle castle)
        {
            SiegeRules rules = field.Rules.Siege;
            Branch branch = attacker.Profile.Branch;
            bool behind = castle.Thick && castle.Behind(attacker.Coord);
            int blow = Blow(field.Rules, attacker, (castle.Thick && !behind && !branch.IsEngine() ? rules.ThickWall : 1) * Boat(field, attacker, attacker.Coord));
            double men = branch == Branch.Ram ? field.Rules.Engine.RamGarrison : branch == Branch.Belfry ? field.Rules.Engine.BelfryGarrison : 1;
            var forecast = new SiegeForecast { Behind = behind, Afloat = field.Afloat(attacker.Coord), WallDamage = OnWalls(field.Rules, attacker, blow) };
            forecast.TroopsDamage = Math.Max((int)rules.MinTroopsDamage, Rules.Round(blow * rules.TroopsDamage * men));
            if (forecast.Afloat)
            {
                // 뭍에 내린 부대만 함락할 수 있다.
                forecast.WallDamage = Math.Min(forecast.WallDamage, Math.Max(0, castle.Defense - 1));
                forecast.TroopsDamage = Math.Min(forecast.TroopsDamage, Math.Max(0, castle.Troops - 1));
            }
            else forecast.Falls = castle.Defense <= forecast.WallDamage || castle.Troops <= forecast.TroopsDamage;
            // 성벽의 화살이 닿지 않는 곳에서 쏘면 반격을 받지 않는다 (규칙서 RL-421).
            if (!forecast.Falls && Battlefields.Distance(attacker.Coord, castle) <= rules.ShotRange)
                forecast.CounterDamage = Math.Max((int)rules.MinCounter,
                    Rules.Round(Math.Sqrt(Math.Min(castle.Troops, rules.CounterMaxTroops)) * rules.CounterScale
                        * (forecast.Afloat ? field.Rules.Terrain[Terrain.River] : 1)));
            return forecast;
        }

        /// <summary>그 칸에 선 적을 거점이나 화살탑이 쏠 수 있는지 (규칙서 RL-403, RL-417)</summary>
        public static bool Covers(Rules rules, IShooter from, HexCoord coord) =>
            Archers(rules, from) > 0 && Battlefields.Distance(coord, from) <= rules.Siege.ShotRange;

        private static double Archers(Rules rules, IShooter from) => from is ICastle castle ? Math.Min(castle.Troops, rules.Siege.CounterMaxTroops)
            : from is IWork work && work.Kind == WorkKind.Tower && work.Done ? rules.Works.TowerTroops : 0;

        /// <summary>쏠 부대와 피해. 성벽이나 탑에 가까운 부대, 병력이 많은 부대 순으로 고른다. 쏠 수 없으면 null (규칙서 RL-403)</summary>
        public static ShotForecast Shoot(IBattlefield field, IShooter from)
        {
            ICombatant target = field.Units.Where(u => u.FactionId != from.FactionId && Covers(field.Rules, from, u.Coord))
                .OrderBy(u => Battlefields.Distance(u.Coord, from)).ThenByDescending(u => u.Troops)
                .ThenBy(u => u.Id, StringComparer.Ordinal).FirstOrDefault();
            return target == null ? null : new ShotForecast { ShooterId = from.Id, TargetId = target.Id, Damage = ShotDamage(field, from, target) };
        }

        /// <summary>거점이나 화살탑의 화살이 그 자리의 부대에 주는 피해. 늘 맞는다.</summary>
        public static int ShotDamage(IBattlefield field, IShooter from, ICombatant target)
        {
            SiegeRules rules = field.Rules.Siege;
            return Math.Min(target.Troops, Math.Max((int)rules.MinShot, Rules.Round(
                Math.Sqrt(Archers(field.Rules, from)) * rules.ShotScale * (from is IWork && field.Afloat(target.Coord) ? field.Rules.Works.TowerBoat : 1)
                * (target.Profile.Branch == Branch.Ram ? field.Rules.Engine.Roof : 1)
                * field.Rules.Terrain[field.Map[target.Coord]] * TraitRules.DamageTaken(target))));
        }

        /// <summary>혼란 계략을 쓸 수 없으면 이유, 쓸 수 있으면 null</summary>
        public static string ConfuseError(IBattlefield field, ICombatant caster, ICombatant target)
        {
            if (Hex.Distance(caster.Coord, target.Coord) > field.Rules.Confuse.Range) return "계략이 닿지 않는 거리입니다.";
            if (target.Composure == Composure.Confused) return "이미 혼란에 빠져 있습니다.";
            if (target.Composure == Composure.Alert) return "막 정신을 차려 지금은 속지 않습니다.";
            int cost = ConfuseCost(field, caster);
            return caster.Morale < cost ? $"기력이 {cost} 있어야 합니다." : null;
        }

        private static int ConfuseCost(IBattlefield field, ICombatant caster) => Math.Max(
            (int)field.Rules.Confuse.MinMoraleCost,
            Rules.Round(field.Rules.Confuse.MoraleCost * TraitRules.MoraleCost(caster.Profile)));

        public static ConfuseForecast Confuse(IBattlefield field, ICombatant caster, ICombatant target)
        {
            ConfuseRules rules = field.Rules.Confuse;
            double chance = rules.Base
                + (caster.Profile.Stats.Intel - target.Profile.Stats.Intel) * rules.PerIntel
                + TraitRules.StratagemBonus(caster.Profile, target.Profile);
            return new ConfuseForecast
            {
                MoraleCost = ConfuseCost(field, caster),
                Chance = TraitRules.ImmuneToConfusion(target.Profile) ? 0 : Math.Max(rules.Min, Math.Min(rules.Max, chance)),
            };
        }
    }
}
