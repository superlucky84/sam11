using System;

namespace Sam11.Core
{
    /// <summary>
    /// 특기가 규칙에 끼어드는 곳. 수치는 traits.json의 params를 쓴다.
    /// </summary>
    internal static class TraitRules
    {
        private static double Value(Trait trait, string key) => trait.Params[key].AsDouble;

        public static void ApplyMove(Trait trait, UnitProfile unit)
        {
            switch (trait.Id)
            {
                case "unstoppable_might": unit.IgnoreZoc = true; break;
                case "swift_march": unit.MoveBudget += (int)Value(trait, "moveBudgetBonus"); break;
                case "forest_stride": unit.Move.IgnoreForestPenalty = true; break;
                case "river_crossing": unit.Move.IgnoreFordPenalty = true; break;
                case "mountain_path": unit.Move.AllowMountain = true; break;
            }
        }

        public struct AttackEffect
        {
            public double Power, Crit, Confuse;
        }

        /// <param name="foe">공성이면 null</param>
        /// <param name="terrain">맞는 쪽이 서 있는 지형</param>
        public static AttackEffect Attack(UnitProfile unit, UnitProfile foe, Terrain terrain)
        {
            var effect = new AttackEffect { Power = 1 };
            foreach (Trait trait in unit.Traits)
                switch (trait.Id)
                {
                    case "supreme_command":
                        int lead = foe == null ? 0 : Math.Max(0, unit.Stats.Lead - foe.Stats.Lead);
                        effect.Power *= Value(trait, "attackMultiplier") + lead * Value(trait, "leadBonusPerDiff");
                        break;
                    case "pike_mastery" when unit.Branch == Branch.Spear || unit.Branch == Branch.Halberd:
                        effect.Power *= Value(trait, "attackMultiplier");
                        if (foe?.Branch == Branch.Cavalry) effect.Power *= 1 + Value(trait, "antiCavalryBonus");
                        break;
                    case "eagle_eye" when unit.Branch == Branch.Bow:
                    case "unstoppable_might":
                        effect.Power *= Value(trait, "attackMultiplier");
                        break;
                    case "fierce_duelist" when foe != null && unit.Stats.Might > foe.Stats.Might:
                        effect.Power *= Value(trait, "attackMultiplier");
                        effect.Crit += Value(trait, "critBonus");
                        break;
                    case "siege_breaker" when foe == null:
                        effect.Power *= Value(trait, "siegeMultiplier");
                        break;
                    case "ambush_forest" when terrain == Terrain.Forest:
                        effect.Power *= Value(trait, "forestAttackMultiplier");
                        effect.Confuse = Value(trait, "confuseChance");
                        break;
                    case "river_crossing" when terrain == Terrain.Ford:
                        effect.Power *= Value(trait, "fordAttackMultiplier");
                        break;
                }
            return effect;
        }

        public struct TacticEffect
        {
            public double Power, Crit, Hit;
            /// <summary>밀려난 부대가 더 잃는 기력</summary>
            public int PushShock;
        }

        /// <summary>전법을 쓸 때만 작용하는 특기</summary>
        public static TacticEffect Tactic(UnitProfile unit)
        {
            var effect = new TacticEffect { Power = 1 };
            foreach (Trait trait in unit.Traits)
                switch (trait.Id)
                {
                    case "valiant_charge" when unit.Branch == Branch.Cavalry:
                        effect.Power *= Value(trait, "tacticDamageMultiplier");
                        effect.Crit += Value(trait, "critBonus");
                        break;
                    case "tactic_precision":
                        effect.Hit += Value(trait, "successBonus");
                        effect.Crit += Value(trait, "critBonus");
                        break;
                    case "shock_wave":
                        effect.PushShock += (int)Value(trait, "extraMoraleDamage");
                        break;
                }
            return effect;
        }

        private static bool IsDesperate(Trait trait, ICombatant unit) =>
            (double)unit.Troops / Math.Max(1, unit.MaxTroops) <= Value(trait, "hpThreshold");

        public static double DamageTaken(ICombatant unit)
        {
            double taken = 1;
            foreach (Trait trait in unit.Profile.Traits)
                if (trait.Id == "iron_wall" || trait.Id == "unyielding" && IsDesperate(trait, unit))
                    taken *= Value(trait, "damageTakenMultiplier");
            return taken;
        }

        /// <summary>굳게 지킬 때 피해 감소율에 더하는 값 (규칙서 RL-225)</summary>
        public static double HoldGuard(UnitProfile unit)
        {
            double bonus = 0;
            foreach (Trait trait in unit.Traits)
                if (trait.Id == "iron_wall" || trait.Id == "unyielding") bonus += Value(trait, "holdGuardBonus");
            return bonus;
        }

        public static double MoraleLoss(ICombatant unit)
        {
            double loss = 1;
            foreach (Trait trait in unit.Profile.Traits)
                if (trait.Id == "benevolent_aura" || trait.Id == "unyielding" && IsDesperate(trait, unit))
                    loss *= Value(trait, "moraleLossMultiplier");
            return loss;
        }

        private static Trait Find(UnitProfile unit, string id)
        {
            foreach (Trait trait in unit.Traits)
                if (trait.Id == id) return trait;
            return null;
        }

        public static bool ImmuneToConfusion(UnitProfile unit) => Find(unit, "calm_mind") != null;

        public static double StratagemBonus(UnitProfile caster, UnitProfile target)
        {
            Trait sage = Find(caster, "master_strategist");
            return sage != null && caster.Stats.Intel > target.Stats.Intel ? Value(sage, "stratagemSuccessBonus") : 0;
        }

        public static double MoraleCost(UnitProfile caster)
        {
            Trait discipline = Find(caster, "iron_discipline");
            return discipline == null ? 1 : Value(discipline, "moraleCostMultiplier");
        }

        /// <summary>혼란이 통하면 옆의 적 한 부대에도 번지는지</summary>
        public static bool Spreads(UnitProfile caster) => Find(caster, "chain_scheme") != null;

        public static int OwnMoraleRegen(UnitProfile unit)
        {
            Trait wind = Find(unit, "wind_reader");
            return wind == null ? 0 : (int)Value(wind, "turnMoraleRegen");
        }

        public static int AuraMoraleRegen(UnitProfile unit, int distance)
        {
            Trait banner = Find(unit, "morale_banner");
            return banner == null || distance > Value(banner, "radius") ? 0 : (int)Value(banner, "auraMoraleRegen");
        }

        public static double FoodNeed(UnitProfile unit)
        {
            Trait supply = Find(unit, "supply_master");
            return supply == null ? 1 : Value(supply, "foodConsumptionMultiplier");
        }
    }
}
