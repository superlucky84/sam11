using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>공격받은 부대가 태세로 얻은 결과</summary>
    public enum StanceEffect { None, Counter, Hold, Yield, YieldBlocked }

    public sealed class AttackForecast
    {
        /// <summary>이 계산에 쓴 상대의 태세. 혼란이면 null</summary>
        public Stance? Stance;
        public StanceEffect Effect;
        public int Damage;
        public int CritDamage;
        public double CritChance;
        public int CounterDamage;
        public double ConfuseChance;
        /// <summary>상대가 흘려 물러날 칸</summary>
        public HexCoord? YieldTo;
    }

    public sealed class SiegeForecast
    {
        public int WallDamage;
        public int TroopsDamage;
        public int CounterDamage;
        public bool Falls;
    }

    public sealed class ConfuseForecast
    {
        public int MoraleCost;
        public double Chance;
    }

    /// <summary>
    /// 전투 공식 (규칙서 17장). 난수를 쓰지 않는다.
    /// 상대의 태세는 부르는 쪽이 준다. 실제 판정은 진짜 태세를, 미리보기는 예상 태세를 넣는다.
    /// </summary>
    public static class Combat
    {
        /// <summary>태세를 따로 정하지 않은 부대의 대응 (규칙서 RL-210)</summary>
        public static Stance DefaultStance(Disposition disposition, ICombatant attacker, ICombatant defender) =>
            defender.Troops < attacker.Troops ? disposition.StanceOutnumbered : disposition.StanceEven;

        public static bool InRange(ICombatant attacker, HexCoord target)
        {
            int distance = Hex.Distance(attacker.Coord, target);
            return distance >= 1 && distance <= attacker.Profile.Range;
        }

        public static bool InRange(ICombatant attacker, ICastle castle) =>
            Battlefields.Distance(attacker.Coord, castle) <= attacker.Profile.Range;

        public static AttackForecast Attack(IBattlefield field, ICombatant attacker, ICombatant defender, Stance? stance)
        {
            StanceRules rules = field.Rules.Stance;
            var forecast = new AttackForecast { Stance = stance };
            double taken = 1, counter = 0;
            switch (stance)
            {
                case Stance.Counter:
                    forecast.Effect = StanceEffect.Counter;
                    counter = rules.CounterCounter;
                    break;
                case Stance.Hold:
                    forecast.Effect = StanceEffect.Hold;
                    taken = rules.HoldDamage;
                    counter = rules.HoldCounter;
                    break;
                case Stance.Yield:
                    forecast.YieldTo = YieldTo(field, attacker, defender);
                    forecast.Effect = forecast.YieldTo.HasValue ? StanceEffect.Yield : StanceEffect.YieldBlocked;
                    if (forecast.YieldTo.HasValue) taken = rules.YieldDamage;
                    break;
            }

            int distance = Hex.Distance(attacker.Coord, defender.Coord);
            double close = attacker.Profile.Branch == Branch.Bow && distance == 1 ? field.Rules.Attack.BowAdjacent : 1;
            TraitRules.AttackEffect effect = TraitRules.Attack(attacker.Profile, defender.Profile, field.Map[defender.Coord]);
            forecast.Damage = Damage(field, attacker, defender, close * taken, effect.Power);
            forecast.CritDamage = Rules.Round(forecast.Damage * field.Rules.Attack.CritDamage);
            int might = attacker.Profile.Stats.Might - defender.Profile.Stats.Might;
            forecast.CritChance = Math.Max(.02, Math.Min(.95,
                field.Rules.Attack.CritBase + Math.Max(0, might * field.Rules.Attack.CritPerMight) + effect.Crit));
            if (defender.Composure == Composure.Steady && !TraitRules.ImmuneToConfusion(defender.Profile))
                forecast.ConfuseChance = effect.Confuse;
            if (counter > 0 && defender.Troops > forecast.Damage && distance <= defender.Profile.Range)
                forecast.CounterDamage = Damage(field, defender, attacker, counter,
                    TraitRules.Attack(defender.Profile, attacker.Profile, field.Map[attacker.Coord]).Power);
            return forecast;
        }

        private static double Power(AttackRules rules, OfficerStats stats) => stats.Lead * rules.LeadWeight + stats.Might * rules.MightWeight;

        private static double Guard(AttackRules rules, OfficerStats stats) =>
            Math.Max(rules.MinGuard, stats.Lead * rules.GuardLeadWeight + stats.Might * rules.GuardMightWeight);

        /// <summary>적성과 기력이 공격에 곱하는 값</summary>
        private static double Readiness(Rules rules, ICombatant unit) => rules.Aptitude[unit.Profile.Aptitude]
            * (rules.Attack.MoraleBase + unit.Morale / 100.0 * rules.Attack.MoraleWeight);

        /// <summary>화면에 보여 주는 공격력 (규칙서 RL-216). 병력은 들어 있지 않다.</summary>
        public static int AttackPower(Rules rules, ICombatant unit) =>
            Rules.Round(Power(rules.Attack, unit.Profile.Stats) * Readiness(rules, unit));

        /// <summary>화면에 보여 주는 방어력 (규칙서 RL-216)</summary>
        public static int DefensePower(Rules rules, ICombatant unit) =>
            Rules.Round(Guard(rules.Attack, unit.Profile.Stats) / TraitRules.DamageTaken(unit));

        private static int Damage(IBattlefield field, ICombatant from, ICombatant to, double factor, double traits)
        {
            AttackRules rules = field.Rules.Attack;
            double damage = Math.Sqrt(Math.Max(rules.MinTroops, from.Troops)) * rules.Scale
                * Math.Max(rules.MinRatio, Math.Min(rules.MaxRatio, Power(rules, from.Profile.Stats) / Guard(rules, to.Profile.Stats)))
                * Readiness(field.Rules, from)
                * field.Rules.Matchup[from.Profile.Branch][to.Profile.Branch]
                * field.Rules.Terrain[field.Map[to.Coord]]
                * factor;
            return Math.Max((int)rules.MinDamage, Rules.Round(damage * traits * TraitRules.DamageTaken(to)));
        }

        /// <summary>흘려 물러날 칸. 공격자에게서 멀어지고, 다른 적과 떨어져 있고, 곧은 방향인 칸을 먼저 고른다.</summary>
        private static HexCoord? YieldTo(IBattlefield field, ICombatant attacker, ICombatant defender)
        {
            if (defender.YieldSpent) return null;
            int distance = Hex.Distance(attacker.Coord, defender.Coord);
            HexCoord straight = defender.Coord * 2 - attacker.Coord;
            int Score(HexCoord c) =>
                field.Units.Count(u => u.FactionId != defender.FactionId && Hex.Distance(u.Coord, c) <= 1) * 10
                - (c == straight ? 1 : 0);
            return Hex.Directions.Select(d => defender.Coord + d)
                .Where(c => Hex.Distance(attacker.Coord, c) == distance + 1 && field.IsFree(c, defender))
                .OrderBy(Score).ThenBy(c => c.Q).ThenBy(c => c.R).Cast<HexCoord?>().FirstOrDefault();
        }

        public static SiegeForecast Siege(IBattlefield field, ICombatant attacker, ICastle castle)
        {
            SiegeRules rules = field.Rules.Siege;
            OfficerStats stats = attacker.Profile.Stats;
            double power = rules.StatBase + (stats.Lead * rules.LeadWeight + stats.Might * rules.MightWeight) / rules.StatScale;
            var forecast = new SiegeForecast
            {
                WallDamage = Math.Max((int)rules.MinDamage, Rules.Round(
                    Math.Sqrt(Math.Max(rules.MinTroops, attacker.Troops)) * rules.Scale * power
                    * field.Rules.Aptitude[attacker.Profile.Aptitude]
                    * TraitRules.Attack(attacker.Profile, null, Terrain.City).Power)),
            };
            forecast.TroopsDamage = Math.Max((int)rules.MinTroopsDamage, Rules.Round(forecast.WallDamage * rules.TroopsDamage));
            forecast.Falls = castle.Defense <= forecast.WallDamage || castle.Troops <= forecast.TroopsDamage;
            if (!forecast.Falls)
                forecast.CounterDamage = Math.Max((int)rules.MinCounter,
                    Rules.Round(Math.Sqrt(Math.Min(castle.Troops, rules.CounterMaxTroops)) * rules.CounterScale));
            return forecast;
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

        public static ConfuseForecast Confuse(IBattlefield field, ICombatant caster, ICombatant target, Stance? stance)
        {
            ConfuseRules rules = field.Rules.Confuse;
            double chance = rules.Base
                + (caster.Profile.Stats.Intel - target.Profile.Stats.Intel) * rules.PerIntel
                + TraitRules.StratagemBonus(caster.Profile, target.Profile)
                + (stance == Stance.Hold ? rules.HoldBonus : 0);
            return new ConfuseForecast
            {
                MoraleCost = ConfuseCost(field, caster),
                Chance = TraitRules.ImmuneToConfusion(target.Profile) ? 0 : Math.Max(rules.Min, Math.Min(rules.Max, chance)),
            };
        }
    }
}
