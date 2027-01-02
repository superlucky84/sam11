using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class NationTests
    {
        private static readonly WorldMap Map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
        private static readonly GameData Data = GameData.Load(TestFiles.ReadData, "battle-puyang.json");

        private static Nation New(uint seed = 7) => new Nation(TestFiles.ReadData, Map, Data.Officers, seed);

        private static readonly string[] Nobody = new string[0];

        /// <summary>시설을 모두 허문 나라. 놓는 자리를 시험이 정한다.</summary>
        private static Nation Empty()
        {
            Nation nation = New();
            foreach (NationCity city in nation.Cities)
                foreach (Site site in city.Sites.Where(s => s.Facility != null)) nation.Demolish(city.Id, site.Plot.Index);
            return nation;
        }

        private static void Finish(Nation nation)
        {
            for (int i = 0; nation.Tasks.Count > 0; i++)
            {
                Assert.IsTrue(i < 40, "일이 끝나지 않는다");
                nation.Pass();
            }
        }

        private static void Put(Nation nation, string city, int plot, string facility, string officer = "xun_yu")
        {
            Assert.IsNull(nation.Build(city, plot, facility, new[] { officer }), facility);
            Finish(nation);
        }

        // ── 땅 ─────────────────────────────

        [Test]
        public void 모든_도시에_지을_땅이_있고_물이나_다른_도시와_겹치지_않는다()
        {
            foreach (WorldCity city in Map.Cities)
            {
                var land = new CityLand(Map, city);
                Assert.IsTrue(land.Plots.Count >= 9, $"{city.Name}: 땅 {land.Plots.Count}");
                foreach (Plot plot in land.Plots)
                {
                    Assert.IsTrue(Map.ToWater(plot.At, out _) >= CityLand.Inner, $"{city.Name} {plot.Coord}: 물에 걸친다");
                    Assert.IsTrue(Map.Cities.Where(c => c != city).All(c => c.At.DistanceTo(plot.At) > city.At.DistanceTo(plot.At)), $"{city.Name} {plot.Coord}: 다른 도시에 더 가깝다");
                    Assert.IsTrue(plot.Neighbors.Count > 0, $"{city.Name} {plot.Coord}: 이웃이 없다");
                    Assert.IsTrue(plot.Neighbors.All(n => land.Plots[n].Neighbors.Contains(plot.Index)), $"{city.Name} {plot.Coord}: 이웃이 서로를 모른다");
                    Assert.AreEqual(plot, land.At(plot.At), $"{city.Name} {plot.Coord}: 누른 자리");
                    Assert.AreEqual(plot.Land == LandKind.Waterside, plot.Bank.HasValue, city.Name);
                }
            }
        }

        [Test]
        public void 도시마다_땅의_종류가_다르다()
        {
            int Count(string name, LandKind kind) => new CityLand(Map, Map.Cities.Single(c => c.Name == name)).Plots.Count(p => p.Land == kind);
            // 낙양은 강과 산을 끼고, 진류와 허창은 들판이 넓고 산이 없다.
            Assert.IsTrue(Count("낙양", LandKind.Foothill) >= 3);
            Assert.IsTrue(Count("낙양", LandKind.Waterside) >= 3);
            Assert.AreEqual(0, Count("진류", LandKind.Foothill));
            Assert.AreEqual(0, Count("허창", LandKind.Foothill));
            Assert.IsTrue(Count("진류", LandKind.Field) >= 10);
        }

        [Test]
        public void 땅은_다시_만들어도_같다()
        {
            WorldCity city = Map.Cities.Single(c => c.Name == "허창");
            Assert.AreEqual(new CityLand(Map, city).Plots.Select(p => $"{p.Coord} {p.Land}"), new CityLand(Map, city).Plots.Select(p => $"{p.Coord} {p.Land}"));
        }

        // ── 시작 자료 ─────────────────────────────

        [Test]
        public void 시작할_때의_날짜와_장수가_전장과_어긋나지_않는다()
        {
            Nation nation = New();
            Assert.AreEqual(new GameDate(Data.Scenario.Year, Data.Scenario.Month, Data.Scenario.Decade), nation.Date);
            var away = new HashSet<string>(Data.Scenario.Units.SelectMany(u => u.Deputies.Append(u.Commander)).Select(o => o.Id));
            foreach (Steward steward in nation.Stewards)
            {
                Assert.IsFalse(away.Contains(steward.Officer.Id), $"{steward.Officer.Name}은 전장에 있다");
                Assert.AreEqual(nation.FactionId, steward.Officer.FactionId, steward.Officer.Name);
            }
            Assert.AreEqual(Map.Cities.Where(c => c.FactionId == nation.FactionId).Select(c => c.Id).OrderBy(x => x), nation.Cities.Select(c => c.Id).OrderBy(x => x));
        }

        [Test]
        public void 수치_자료의_짝과_일이_모두_쓰인다()
        {
            Civics rules = New().Rules;
            foreach (Facility facility in rules.Facilities)
                Assert.IsTrue(facility.MonthlyGold + facility.Harvest > 0 || rules.Jobs.Any(j => j.Facility == facility) || rules.Links.Any(l => l.With == facility), $"{facility.Name}: 쓸모가 없다");
            // 이어지는 두 시설은 서로 이웃한 땅에 지을 수 있어야 한다. 산기슭과 강가는 들판 곁에 있다.
            foreach (Link link in rules.Links) Assert.IsTrue(link.Bonus > 0 && link.Facility != link.With, link.Name);
        }

        // ── 짓기 ─────────────────────────────

        [Test]
        public void 시설은_땅의_종류에_맞게만_짓는다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("luoyang");
            int At(LandKind kind) => city.Sites.First(s => s.Plot.Land == kind).Plot.Index;
            string Error(string facility, LandKind kind) => nation.PlanBuild("luoyang", At(kind), facility, new[] { "dian_wei" }).Error;
            Assert.IsNull(Error("mine", LandKind.Foothill));
            Assert.IsNotNull(Error("mine", LandKind.Field));
            Assert.IsNull(Error("dock", LandKind.Waterside));
            Assert.IsNotNull(Error("dock", LandKind.Foothill));
            Assert.IsNotNull(Error("farm", LandKind.Foothill));
            Assert.IsNotNull(nation.PlanBuild("luoyang", At(LandKind.Field), "farm", Nobody).Error, "장수가 없다");
        }

        [Test]
        public void 정치가_높은_장수가_빨리_짓고_셋까지_거든다()
        {
            Nation nation = Empty();
            int Turns(params string[] officers) => nation.PlanBuild("xuchang", 0, "market", officers).Turns;
            // 순욱(정치 97)은 220의 일을 세 턴에, 조홍(60)은 네 턴에 한다.
            Assert.AreEqual(3, Turns("xun_yu"));
            Assert.AreEqual(4, Turns("cao_hong"));
            // 진류의 두 사람이 거들면 두 턴이지만, 오는 데 한 턴이 든다.
            Assert.AreEqual(3, Turns("xun_yu", "xun_you", "cheng_yu"));
            Assert.IsTrue(nation.PlanBuild("xuchang", 0, "market", new[] { "xun_yu", "xun_you" }).Travels);
            Assert.IsNotNull(nation.PlanBuild("xuchang", 0, "market", new[] { "xun_yu", "xun_you", "cheng_yu", "cao_hong" }).Error);
        }

        [Test]
        public void 미리_본_턴에_완성되고_수입도_미리_본_만큼_는다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("xuchang");
            Ledger before = nation.LedgerOf(city);
            CivicPlan plan = nation.PlanBuild("xuchang", 0, "market", new[] { "xun_yu" });
            int gold = city.Gold, calm = city.Order;
            Assert.IsNull(nation.Build("xuchang", 0, "market", new[] { "xun_yu" }));
            Assert.AreEqual(gold - plan.Gold, city.Gold);
            Assert.AreEqual(plan.Turns, nation.TaskAt("xuchang", 0).TurnsLeft);
            Assert.IsNotNull(nation.PlanBuild("xuchang", 1, "farm", new[] { "xun_yu" }).Error, "일하는 장수");
            Assert.IsNotNull(nation.PlanBuild("xuchang", 0, "farm", new[] { "cao_hong" }).Error, "짓는 중인 땅");
            for (int i = 1; i < plan.Turns; i++) Assert.IsFalse(nation.Pass().Any(e => e.Kind == CivicEventKind.Built));
            int order = city.Order;
            city.Order = calm;
            Assert.AreEqual(before.MonthlyGold, nation.LedgerOf(city).MonthlyGold, "짓는 동안에는 수입이 없다");
            city.Order = order;
            CivicEvent built = nation.Pass().Single(e => e.Kind == CivicEventKind.Built);
            Assert.AreEqual(0, built.Plot.Value);
            Assert.IsNull(nation.Stewards.First(s => s.Officer.Id == "xun_yu").Task);
            // 달이 바뀌며 치안이 내려갔을 수 있어, 그 치안에서 시장이 있을 때와 없을 때를 견준다.
            int with = nation.LedgerOf(city).MonthlyGold, worth = nation.Worth("xuchang", 0).MonthlyGold;
            nation.Demolish("xuchang", 0);
            Assert.AreEqual(nation.PlanBuild("xuchang", 0, "market", new[] { "xun_yu" }).MonthlyGold, with - nation.LedgerOf(city).MonthlyGold);
            Assert.AreEqual(with - nation.LedgerOf(city).MonthlyGold, worth);
        }

        [Test]
        public void 이웃한_짝은_이어져_더_거두고_같은_짝은_한_번만_이어진다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("xuchang");
            city.Gold = 100000;
            Site farm = city.Sites.First(s => s.Plot.Land == LandKind.Field && s.Plot.Neighbors.Count(n => city.Sites[n].Plot.Land == LandKind.Field) >= 3);
            List<int> around = farm.Plot.Neighbors.Where(n => city.Sites[n].Plot.Land == LandKind.Field).ToList();
            CivicPlan alone = nation.PlanBuild("xuchang", farm.Plot.Index, "farm", new[] { "xun_yu" });
            Assert.AreEqual(0, alone.Links.Count);
            Put(nation, "xuchang", farm.Plot.Index, "farm");

            CivicPlan granary = nation.PlanBuild("xuchang", around[0], "granary", new[] { "xun_yu" });
            Assert.AreEqual("곳간", granary.Links.Single().Link.Name);
            Assert.AreEqual(farm.Plot.Index, granary.Links.Single().Plot);
            Assert.IsTrue(granary.Harvest > 0);
            Put(nation, "xuchang", around[0], "granary");
            Assert.AreEqual(1, nation.LinksAt(city, farm).Count);

            // 곡창을 하나 더 두어도 그 농장은 더 나아지지 않는다.
            CivicPlan second = nation.PlanBuild("xuchang", around[1], "granary", new[] { "xun_yu" });
            Assert.AreEqual(0, second.Harvest);
            Assert.AreEqual(0, second.Links.Count);
            // 병영은 다른 짝이라 함께 이어진다 (둔전).
            CivicPlan barracks = nation.PlanBuild("xuchang", around[1], "barracks", new[] { "xun_yu" });
            Assert.AreEqual("둔전", barracks.Links.Single().Link.Name);
            Assert.IsTrue(barracks.Harvest > 0 && barracks.Harvest < granary.Harvest);
        }

        [Test]
        public void 강가의_농장은_더_많이_거둔다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("luoyang");
            int Harvest(LandKind kind) => nation.PlanBuild("luoyang", city.Sites.First(s => s.Plot.Land == kind).Plot.Index, "farm", new[] { "dian_wei" }).Harvest;
            Assert.IsTrue(Harvest(LandKind.Waterside) > Harvest(LandKind.Field));
        }

        [Test]
        public void 다른_도시의_장수는_한_턴_걸려_와서_머문다()
        {
            Nation nation = New();
            Steward steward = nation.Stewards.First(s => s.Officer.Id == "xun_you");
            Site site = nation.City("luoyang").Sites.First(s => s.Facility == null && s.Plot.Land == LandKind.Field);
            CivicPlan plan = nation.PlanBuild("luoyang", site.Plot.Index, "granary", new[] { "xun_you" });
            Assert.IsTrue(plan.Travels);
            Assert.AreEqual(1 + 2, plan.Turns);
            Assert.IsNull(nation.Build("luoyang", site.Plot.Index, "granary", new[] { "xun_you" }));
            Assert.AreEqual("chenliu", steward.CityId);
            nation.Pass();
            Assert.AreEqual("luoyang", steward.CityId);
            Assert.IsFalse(site.Built);
            nation.Pass();
            nation.Pass();
            Assert.IsTrue(site.Built);
            Assert.AreEqual("luoyang", steward.CityId);
        }

        [Test]
        public void 특기가_있는_장수가_옮기면_줄고_느는_수입을_미리_본_그대로다()
        {
            Nation nation = New();
            NationCity from = nation.City("xuchang"), to = nation.City("luoyang");
            int plot = to.Sites.First(s => s.Facility == null && s.Plot.Land == LandKind.Field).Plot.Index;
            // 순욱의 특기는 있는 도시의 금과 병량을 1.2배로 늘린다.
            CivicPlan plan = nation.PlanBuild("luoyang", plot, "market", new[] { "xun_yu" });
            (NationCity city, int gold, int harvest) = plan.Left.Single();
            Assert.AreEqual(from, city);
            Ledger before = nation.LedgerOf(from), there = nation.LedgerOf(to);
            Assert.IsNull(nation.Build("luoyang", plot, "market", new[] { "xun_yu" }));
            Finish(nation);
            from.Order = 82;
            to.Order = 52;
            Assert.AreEqual(before.MonthlyGold - gold, nation.LedgerOf(from).MonthlyGold);
            Assert.AreEqual(before.Harvest - harvest, nation.LedgerOf(from).Harvest);
            Assert.AreEqual(there.MonthlyGold + plan.MonthlyGold, nation.LedgerOf(to).MonthlyGold);
            Assert.AreEqual(there.Harvest + plan.Harvest, nation.LedgerOf(to).Harvest);
            Assert.AreEqual(0, nation.PlanBuild("xuchang", 0, "market", new[] { "xun_you" }).Left.Count, "특기가 수입과 관계없는 장수");
        }

        // ── 장수 자동 고르기 ─────────────────────────────

        /// <summary>장수를 모두 한 도시에 모은 나라. 땅은 모두 비어 있고 치안은 좋다.</summary>
        private static Nation Gathered(string city, params string[] officers)
        {
            Nation nation = Empty();
            foreach (Steward s in nation.Stewards) s.CityId = officers.Contains(s.Officer.Id) ? city : nation.Cities.First(c => c.Id != city).Id;
            nation.City(city).Order = 90;
            return nation;
        }

        private static string Who(Advice advice) => string.Join(" ", advice.OfficerIds);

        private static int Field(Nation nation, string city) => nation.City(city).Sites.First(s => s.Facility == null && s.Plot.Land == LandKind.Field).Plot.Index;

        [Test]
        public void 땅이_비어_있으면_장수가_셋이어도_시장_하나에_한_명만_고른다()
        {
            Nation nation = Gathered("xuchang", "xun_yu", "cao_hong", "xun_you");
            // 순유가 지어도 순욱과 같은 턴에 끝난다.
            Assert.AreEqual("xun_you", Who(nation.AdviseBuild("xuchang", Field(nation, "xuchang"), "market")));
            nation = Gathered("xuchang", "xun_yu", "cao_hong", "dian_wei");
            Advice advice = nation.AdviseBuild("xuchang", Field(nation, "xuchang"), "market");
            Assert.AreEqual("xun_yu", Who(advice));
            StringAssert.Contains("조홍, 전위를 남겨 둡니다", advice.Reason);
        }

        [Test]
        public void 같은_턴에_끝나면_정치가_높은_장수를_아껴_둔다()
        {
            Nation nation = Gathered("xuchang", "xun_yu", "cao_hong");
            Advice advice = nation.AdviseBuild("xuchang", Field(nation, "xuchang"), "granary");
            Assert.AreEqual("cao_hong", Who(advice));
            StringAssert.Contains("순욱을 아껴 둡니다", advice.Reason);
        }

        [Test]
        public void 금이_모자라_다른_일을_못하면_함께_짓는다()
        {
            Nation nation = Gathered("xuchang", "xun_yu", "cao_hong", "xun_you");
            int plot = Field(nation, "xuchang");
            nation.City("xuchang").Gold = nation.Find("market").Gold + 100;
            Advice advice = nation.AdviseBuild("xuchang", plot, "market");
            Assert.IsTrue(advice.OfficerIds.Count > 1);
            int Turns(params string[] hands) => nation.PlanBuild("xuchang", plot, "market", hands).Turns;
            Assert.IsTrue(Turns(advice.OfficerIds.ToArray()) < Turns("xun_yu"), "거들어도 빨라지지 않는다");
            StringAssert.Contains($"{Turns("xun_yu") - Turns(advice.OfficerIds.ToArray())}턴 빠릅니다", advice.Reason);
            // 금이 한 곳을 더 지을 만큼 남으면 한 명을 남긴다.
            nation.City("xuchang").Gold += 250;
            Assert.IsTrue(nation.AdviseBuild("xuchang", plot, "market").OfficerIds.Count <= 2);
        }

        [Test]
        public void 치안이_낮으면_무력이_높은_장수를_순찰에_남긴다()
        {
            Nation nation = Gathered("luoyang", "dian_wei", "cheng_yu");
            NationCity city = nation.City("luoyang");
            city.Order = 50;
            Advice build = nation.AdviseBuild("luoyang", Field(nation, "luoyang"), "market");
            Assert.AreEqual("cheng_yu", Who(build));
            StringAssert.Contains("전위는 순찰에 남겨 둡니다", build.Reason);
            Assert.AreEqual("dian_wei", Who(nation.AdviseJob("luoyang", "patrol")));
            // 군마는 통솔이 비슷해도 순찰할 장수는 부르지 않는다.
            Assert.AreEqual("cheng_yu", Who(nation.AdviseJob("luoyang", "horses")));
            // 이미 순찰하고 있으면 더 남기지 않는다.
            Assert.IsNull(nation.Begin("luoyang", null, "patrol", "dian_wei"));
            Assert.IsFalse(nation.AdviseBuild("luoyang", Field(nation, "luoyang"), "market").Reason.Contains("남겨 둡니다"));
        }

        [Test]
        public void 쉬는_장수가_없으면_여유_있는_도시에서만_부른다()
        {
            Nation nation = New();
            Assert.IsNull(nation.Begin("luoyang", null, "patrol", "dian_wei"));
            int plot = Field(nation, "luoyang");
            // 순욱은 떠나면 허창의 수입이 줄어 부르지 않는다.
            Assert.AreEqual("xun_you", Who(nation.AdviseBuild("luoyang", plot, "market")));
            Assert.IsNull(nation.Begin("chenliu", null, "patrol", "cheng_yu"));
            Assert.IsNull(nation.Begin("xuchang", null, "patrol", "cao_hong"));
            Advice none = nation.AdviseBuild("luoyang", plot, "market");
            Assert.AreEqual("", Who(none));
            StringAssert.Contains("직접 고르세요", none.Reason);
        }

        [Test]
        public void 자동으로_고르는_것은_나라를_바꾸지_않고_고른_대로_맡길_수_있다()
        {
            Nation nation = New();
            foreach (NationCity city in nation.Cities)
            {
                int gold = city.Gold;
                foreach (Site site in city.Sites.Where(s => s.Facility == null))
                    foreach (Facility facility in nation.Choices(site))
                    {
                        Advice advice = nation.AdviseBuild(city.Id, site.Plot.Index, facility.Id);
                        Assert.IsTrue(advice.OfficerIds.Count >= 1 && advice.OfficerIds.Count <= nation.Rules.MostHands);
                        Assert.AreEqual(Who(advice), Who(nation.AdviseBuild(city.Id, site.Plot.Index, facility.Id)));
                        Assert.IsNull(nation.PlanBuild(city.Id, site.Plot.Index, facility.Id, advice.OfficerIds).Error);
                    }
                Assert.AreEqual(gold, city.Gold);
            }
            Assert.AreEqual(0, nation.Tasks.Count);
        }

        [Test]
        public void 진행한_뒤에_허물거나_그만두면_땅이_비고_금은_돌아오지_않는다()
        {
            Nation nation = New();
            NationCity city = nation.City("xuchang");
            Site empty = city.Sites.First(s => s.Facility == null && s.Plot.Land == LandKind.Field);
            Assert.IsNull(nation.Build("xuchang", empty.Plot.Index, "farm", new[] { "cao_hong" }));
            nation.Pass();
            int gold = city.Gold;
            nation.Stop(nation.TaskAt("xuchang", empty.Plot.Index));
            Assert.IsNull(empty.Facility);
            Assert.IsNull(nation.Stewards.First(s => s.Officer.Id == "cao_hong").Task);
            Site market = city.Sites.First(s => s.Facility?.Id == "market");
            nation.Demolish("xuchang", market.Plot.Index);
            Assert.IsNull(market.Facility);
            Assert.AreEqual(gold, city.Gold);
        }

        [Test]
        public void 이번_턴에_맡긴_일을_취소하면_금을_돌려받고_없던_일이_된다()
        {
            Nation nation = New();
            NationCity city = nation.City("xuchang");
            int gold = city.Gold, plot = Field(nation, "xuchang"), barracks = city.Sites.First(s => s.Facility?.Id == "barracks").Plot.Index;
            Assert.IsNull(nation.Build("xuchang", plot, "market", new[] { "cao_hong" }));
            Assert.IsTrue(nation.TaskAt("xuchang", plot).Fresh);
            nation.Stop(nation.TaskAt("xuchang", plot));
            Assert.IsNull(city.Sites[plot].Facility);
            Assert.AreEqual(gold, city.Gold);
            Assert.IsNull(nation.Begin("xuchang", null, "patrol", "cao_hong"));
            Assert.IsNull(nation.Begin("xuchang", barracks, "recruit", "xun_yu"));
            Assert.IsTrue(city.Gold < gold);
            nation.Stop(nation.TaskAt("xuchang", null));
            nation.Stop(nation.TaskAt("xuchang", barracks));
            Assert.AreEqual(gold, city.Gold);
            Assert.AreEqual(0, nation.Tasks.Count);
            Assert.AreEqual("barracks", city.Sites[barracks].Facility.Id);
        }

        [Test]
        public void 장수만_빼면_한_만큼_남고_금_없이_이어서_짓는다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("xuchang");
            int income = nation.LedgerOf(city).MonthlyGold, order = city.Order;
            Assert.IsNull(nation.Build("xuchang", 0, "market", new[] { "cao_hong" }));
            nation.Pass();
            nation.Pass();
            int gold = city.Gold;
            nation.Withdraw(nation.TaskAt("xuchang", 0));
            Assert.IsNull(nation.Stewards.First(s => s.Officer.Id == "cao_hong").Task);
            Site site = city.Sites[0];
            Assert.AreEqual("market", site.Halt.Into.Id);
            Assert.IsFalse(site.Built);
            city.Order = order;
            Assert.AreEqual(income, nation.LedgerOf(city).MonthlyGold, "멈춘 공사는 수입이 없다");
            Assert.IsNotNull(nation.PlanBuild("xuchang", 0, "farm", new[] { "xun_yu" }).Error, "멈춘 공사가 있는 땅");

            // 처음부터 지으면 세 턴이지만 두 턴 치를 해 두었다.
            CivicPlan plan = nation.PlanResume("xuchang", 0, new[] { "xun_yu" });
            Assert.AreEqual(0, plan.Gold);
            Assert.AreEqual(2, plan.Turns);
            Assert.IsTrue(plan.MonthlyGold > 0);
            Assert.AreEqual(1, nation.AdviseResume("xuchang", 0).OfficerIds.Count);
            // 잇기로 한 턴에 취소하면 멈춘 공사로 돌아간다.
            Assert.IsNull(nation.Resume("xuchang", 0, new[] { "xun_yu" }));
            Assert.IsNull(site.Halt);
            nation.Stop(nation.TaskAt("xuchang", 0));
            Assert.AreEqual(2, nation.PlanResume("xuchang", 0, new[] { "xun_yu" }).Turns);
            Assert.AreEqual(gold, city.Gold);
            Assert.IsNull(nation.Resume("xuchang", 0, new[] { "xun_yu" }));
            nation.Pass();
            Assert.IsTrue(nation.Pass().Any(e => e.Kind == CivicEventKind.Built));
            Assert.IsTrue(site.Built);
            Assert.IsNull(site.Halt);
        }

        // ── 키우기 ─────────────────────────────

        /// <summary>이웃한 두 들판에 시설을 하나씩 지은 허창</summary>
        private static (Nation Nation, NationCity City, int Plot, int Beside) Pair(string facility, string partner)
        {
            Nation nation = Empty();
            NationCity city = nation.City("xuchang");
            city.Gold = 100000;
            Site site = city.Sites.First(s => s.Plot.Land == LandKind.Field && s.Plot.Neighbors.Any(n => city.Sites[n].Plot.Land == LandKind.Field));
            int beside = site.Plot.Neighbors.First(n => city.Sites[n].Plot.Land == LandKind.Field);
            Put(nation, "xuchang", site.Plot.Index, facility);
            if (partner != null) Put(nation, "xuchang", beside, partner);
            city.Order = 90;
            return (nation, city, site.Plot.Index, beside);
        }

        [Test]
        public void 시장과_농장만_짝과_이웃하고_치안이_높을_때_키운다()
        {
            (Nation nation, NationCity city, int plot, int beside) = Pair("market", null);
            string[] hand = { "xun_yu" };
            StringAssert.Contains("나루나 역참이 있어야", nation.PlanGrow("xuchang", plot, hand).Error);
            Put(nation, "xuchang", beside, "station");
            city.Order = nation.Rules.GrowOrder - 1;
            StringAssert.Contains("치안", nation.PlanGrow("xuchang", plot, hand).Error);
            city.Order = nation.Rules.GrowOrder;
            Assert.IsNull(nation.PlanGrow("xuchang", plot, hand).Error);
            Assert.IsNotNull(nation.PlanGrow("xuchang", plot, Nobody).Error, "장수가 없다");
            Assert.IsNotNull(nation.PlanGrow("xuchang", beside, hand).Error, "역참은 키우지 않는다");
            Assert.IsNotNull(nation.Grow("xuchang", beside, hand));
            // 키운 시설은 빈 땅에 바로 지을 수 없다.
            Assert.IsFalse(city.Sites.SelectMany(nation.Choices).Any(f => f.Base != null));
            (nation, _, plot, _) = Pair("farm", "barracks");
            Assert.IsNull(nation.PlanGrow("xuchang", plot, hand).Error, "병영도 농장의 짝이다");
        }

        [Test]
        public void 키우는_동안에도_일하고_다_키우면_두_배를_거둔다()
        {
            foreach ((string facility, string partner, string grown) in new[] { ("market", "station", "great_market"), ("farm", "granary", "great_farm") })
            {
                (Nation nation, NationCity city, int plot, _) = Pair(facility, partner);
                (int gold, int harvest) = nation.Worth("xuchang", plot);
                Ledger before = nation.LedgerOf(city);
                CivicPlan plan = nation.PlanGrow("xuchang", plot, new[] { "xun_yu" });
                Assert.IsNull(nation.Grow("xuchang", plot, new[] { "xun_yu" }));
                Assert.IsNotNull(nation.PlanGrow("xuchang", plot, new[] { "cao_hong" }).Error, "이미 키우는 중");
                nation.Pass();
                city.Order = 90;
                Assert.AreEqual(before.MonthlyGold, nation.LedgerOf(city).MonthlyGold);
                Assert.AreEqual(before.Harvest, nation.LedgerOf(city).Harvest);
                for (int i = 2; i < plan.Turns; i++) Assert.IsFalse(nation.Pass().Any(e => e.Kind == CivicEventKind.Grown));
                Assert.AreEqual(plot, nation.Pass().Single(e => e.Kind == CivicEventKind.Grown).Plot.Value);
                city.Order = 90;
                Site site = city.Sites[plot];
                Assert.AreEqual(grown, site.Facility.Id);
                Assert.AreEqual(1, nation.LinksAt(city, site).Count, "키워도 이어진다");
                Assert.AreEqual(before.MonthlyGold + plan.MonthlyGold, nation.LedgerOf(city).MonthlyGold);
                Assert.AreEqual(before.Harvest + plan.Harvest, nation.LedgerOf(city).Harvest);
                (int more, int reaped) = nation.Worth("xuchang", plot);
                Assert.IsTrue(Math.Abs(more - gold * 2) <= 1 && Math.Abs(reaped - harvest * 2) <= 1, $"{gold}→{more}, {harvest}→{reaped}");
                Assert.IsNotNull(nation.PlanGrow("xuchang", plot, new[] { "xun_yu" }).Error, "한 번만 키운다");
            }
        }

        [Test]
        public void 키우기를_그만두거나_장수를_빼도_시설은_그대로다()
        {
            (Nation nation, NationCity city, int plot, _) = Pair("market", "station");
            int gold = city.Gold;
            Assert.IsNull(nation.Grow("xuchang", plot, new[] { "xun_yu" }));
            nation.Stop(nation.TaskAt("xuchang", plot));
            Assert.AreEqual(gold, city.Gold);
            Assert.IsNull(nation.Grow("xuchang", plot, new[] { "xun_yu" }));
            nation.Pass();
            nation.Withdraw(nation.TaskAt("xuchang", plot));
            Site site = city.Sites[plot];
            Assert.IsTrue(site.Built && site.Facility.Id == "market" && site.Halt.Into.Id == "great_market");
            Assert.IsNotNull(nation.PlanGrow("xuchang", plot, new[] { "xun_yu" }).Error, "멈춘 공사를 이어야 한다");
            // 조건은 시작할 때만 본다.
            city.Order = 30;
            Assert.IsNull(nation.Resume("xuchang", plot, new[] { "xun_yu" }));
            nation.Pass();
            nation.Stop(nation.TaskAt("xuchang", plot));
            Assert.IsTrue(site.Built && site.Facility.Id == "market" && site.Halt == null);
        }

        [Test]
        public void 역참이_있으면_다른_도시의_장수가_바로_일한다()
        {
            (Nation nation, NationCity city, _, int beside) = Pair("market", "station");
            int plot = Field(nation, "xuchang");
            CivicPlan plan = nation.PlanBuild("xuchang", plot, "granary", new[] { "xun_you" });
            Assert.IsFalse(plan.Travels);
            Assert.AreEqual(2, plan.Turns);
            Assert.IsNull(nation.Build("xuchang", plot, "granary", new[] { "xun_you" }));
            Steward steward = nation.Stewards.First(s => s.Officer.Id == "xun_you");
            Assert.AreEqual("chenliu", steward.CityId, "이번 턴에는 아직 취소할 수 있다");
            nation.Pass();
            Assert.AreEqual("xuchang", steward.CityId);
            nation.Pass();
            Assert.IsTrue(city.Sites[plot].Built);
            nation.Demolish("xuchang", beside);
            Assert.IsTrue(nation.PlanBuild("xuchang", beside, "farm", new[] { "dian_wei" }).Travels);
        }

        // ── 일 ─────────────────────────────

        [Test]
        public void 병영에서_미리_본_만큼_병사를_모으고_치안이_내려간다()
        {
            Nation nation = New();
            NationCity city = nation.City("xuchang");
            int barracks = city.Sites.First(s => s.Facility?.Id == "barracks").Plot.Index;
            CivicPlan good = nation.PlanJob("xuchang", barracks, "recruit", "xun_yu"), poor = nation.PlanJob("xuchang", barracks, "recruit", "cao_hong");
            Assert.IsTrue(good.Amount > poor.Amount, "매력이 높은 장수가 더 모은다");
            int troops = city.Troops, order = city.Order;
            Assert.IsNull(nation.Begin("xuchang", barracks, "recruit", "xun_yu"));
            Assert.IsNotNull(nation.PlanJob("xuchang", barracks, "recruit", "cao_hong").Error, "한 번에 하나");
            CivicEvent done = nation.Pass().Single(e => e.Kind == CivicEventKind.Done);
            Assert.AreEqual(good.Amount, done.Amount);
            Assert.AreEqual(troops + good.Amount, city.Troops);
            Assert.AreEqual(order - good.OrderLoss, city.Order);
        }

        [Test]
        public void 시설이_있어야_그_일을_맡긴다()
        {
            Nation nation = New();
            Site market = nation.City("xuchang").Sites.First(s => s.Facility?.Id == "market");
            Assert.IsNotNull(nation.PlanJob("xuchang", market.Plot.Index, "recruit", "xun_yu").Error);
            Assert.IsNotNull(nation.PlanJob("xuchang", null, "recruit", "xun_yu").Error);
            Assert.IsNull(nation.PlanJob("xuchang", null, "patrol", "cao_hong").Error);
        }

        [Test]
        public void 광산과_이웃한_대장간은_무기를_더_만든다()
        {
            Nation nation = Empty();
            NationCity city = nation.City("luoyang");
            city.Gold = 100000;
            Site hill = city.Sites.First(s => s.Plot.Land == LandKind.Foothill && s.Plot.Neighbors.Any(n => city.Sites[n].Plot.Land == LandKind.Foothill));
            int smithy = hill.Plot.Neighbors.First(n => city.Sites[n].Plot.Land == LandKind.Foothill);
            Put(nation, "luoyang", smithy, "smithy", "dian_wei");
            int before = nation.PlanJob("luoyang", smithy, "spear", "dian_wei").Amount;
            Put(nation, "luoyang", hill.Plot.Index, "mine", "dian_wei");
            CivicPlan plan = nation.PlanJob("luoyang", smithy, "spear", "dian_wei");
            Assert.IsTrue(Math.Abs(plan.Amount - before * 1.5) <= 10, $"{before} → {plan.Amount}");
            int spears = city.Weapons[Branch.Spear];
            Assert.IsNull(nation.Begin("luoyang", smithy, "spear", "dian_wei"));
            Finish(nation);
            Assert.AreEqual(spears + plan.Amount, city.Weapons[Branch.Spear]);
        }

        [Test]
        public void 순찰은_치안을_올리고_무력이_높을수록_낫다()
        {
            Nation nation = New();
            NationCity city = nation.City("luoyang");
            CivicPlan strong = nation.PlanJob("luoyang", null, "patrol", "dian_wei"), weak = nation.PlanJob("luoyang", null, "patrol", "xun_yu");
            Assert.IsTrue(strong.Amount > weak.Amount);
            int order = city.Order;
            Assert.IsNull(nation.Begin("luoyang", null, "patrol", "dian_wei"));
            nation.Pass();
            Assert.AreEqual(order + strong.Amount, city.Order);
        }

        // ── 달력 ─────────────────────────────

        [Test]
        public void 금은_달마다_병량은_석_달마다_미리_본_만큼_들어온다()
        {
            Nation nation = New();
            var pays = new List<string>();
            var harvests = new List<string>();
            for (int i = 0; i < 36; i++)
            {
                NationCity city = nation.City("xuchang");
                Ledger ledger = nation.LedgerOf(city);
                int gold = city.Gold, food = city.Food;
                IReadOnlyList<CivicEvent> events = nation.Pass();
                CivicEvent pay = events.SingleOrDefault(e => e.Kind == CivicEventKind.Pay && e.CityId == "xuchang");
                Assert.AreEqual(ledger.TurnsToPay == 1, pay != null, nation.Date.ToString());
                if (pay != null)
                {
                    pays.Add(nation.Date.ToString());
                    Assert.AreEqual(ledger.MonthlyGold, pay.Amount);
                    if (events.All(e => e.Kind != CivicEventKind.Bandits || e.CityId != "xuchang")) Assert.AreEqual(gold + ledger.MonthlyGold, city.Gold);
                }
                CivicEvent harvest = events.SingleOrDefault(e => e.Kind == CivicEventKind.Harvest && e.CityId == "xuchang");
                Assert.AreEqual(ledger.TurnsToHarvest == 1, harvest != null, nation.Date.ToString());
                if (harvest == null) continue;
                harvests.Add(nation.Date.ToString());
                Assert.AreEqual(ledger.Harvest, harvest.Amount);
                Assert.AreEqual(food - ledger.Eaten + ledger.Harvest, city.Food);
            }
            Assert.AreEqual(12, pays.Count);
            Assert.AreEqual(new[] { "196-7-1", "196-10-1", "197-1-1", "197-4-1" }, harvests);
        }

        [Test]
        public void 치안이_낮으면_수입이_줄고_도적이_든다()
        {
            Nation nation = New();
            NationCity city = nation.City("luoyang");
            city.Order = 100;
            int calm = nation.LedgerOf(city).MonthlyGold;
            city.Order = 20;
            Assert.IsTrue(nation.LedgerOf(city).MonthlyGold < calm);
            int raids = 0, safe = 0;
            for (int i = 0; i < 360; i++)
            {
                city.Order = 20;
                city.Food = 100000;
                IReadOnlyList<CivicEvent> events = nation.Pass();
                raids += events.Count(e => e.Kind == CivicEventKind.Bandits && e.CityId == "luoyang");
                safe += events.Count(e => e.Kind == CivicEventKind.Bandits && e.CityId == "xuchang" && nation.City("xuchang").Order >= nation.Rules.BanditsBelow);
            }
            Assert.IsTrue(raids > 40 && raids < 100, $"120달에 {raids}번");
            Assert.AreEqual(0, safe);
        }

        [Test]
        public void 병량이_떨어지면_병사가_달아난다()
        {
            Nation nation = New();
            NationCity city = nation.City("luoyang");
            city.Food = 10;
            Assert.IsFalse(nation.LedgerOf(city).Lasts);
            int troops = city.Troops;
            CivicEvent hunger = nation.Pass().Single(e => e.Kind == CivicEventKind.Hunger);
            Assert.AreEqual(troops - hunger.Amount, city.Troops);
            Assert.AreEqual(0, city.Food);
        }

        [Test]
        public void 같은_씨앗과_명령은_같은_결과를_낸다()
        {
            string Run()
            {
                Nation nation = New(99);
                nation.Build("luoyang", nation.City("luoyang").Sites.First(s => s.Facility == null && s.Plot.Land == LandKind.Field).Plot.Index, "market", new[] { "dian_wei" });
                var log = new List<string>();
                for (int i = 0; i < 72; i++) log.AddRange(nation.Pass().Select(e => e.Text));
                return string.Join("\n", log) + string.Join(",", nation.Cities.Select(c => $"{c.Gold} {c.Food} {c.Troops} {c.Order}"));
            }
            Assert.AreEqual(Run(), Run());
        }

        /// <summary>처음 1년을 알맞게 다스리면 나라가 눈에 띄게 불어나야 한다. 아무것도 하지 않으면 그렇지 않다.</summary>
        [Test]
        public void 시설을_지은_나라가_한_해_뒤_더_부유하다()
        {
            int Income(bool build)
            {
                Nation nation = New();
                for (int turn = 0; turn < 36; turn++)
                {
                    if (build)
                        foreach (Steward steward in nation.Stewards.Where(s => s.Task == null).ToList())
                        {
                            NationCity city = nation.City(steward.CityId);
                            var best = (from site in city.Sites where site.Facility == null from f in nation.Choices(site)
                                let plan = nation.PlanBuild(city.Id, site.Plot.Index, f.Id, new[] { steward.Officer.Id }) where plan.Error == null
                                orderby (plan.MonthlyGold + plan.Harvest / 15.0) / plan.Gold descending select (site, f)).FirstOrDefault();
                            if (best.site != null) Assert.IsNull(nation.Build(city.Id, best.site.Plot.Index, best.f.Id, new[] { steward.Officer.Id }));
                        }
                    nation.Pass();
                }
                return nation.Cities.Sum(c => nation.LedgerOf(c).MonthlyGold + nation.LedgerOf(c).Harvest / 15);
            }
            int idle = Income(false), busy = Income(true);
            Assert.IsTrue(busy > idle * 1.5 && busy < idle * 4, $"{idle} → {busy}");
        }

        [Test]
        public void 숫자_뒤의_조사도_읽는_소리를_따른다()
        {
            Assert.AreEqual("520이", Korean.Subject("520"));
            Assert.AreEqual("1,204를", Korean.Object("1,204"));
            Assert.AreEqual("7로", Korean.Toward("7"));
        }
    }
}
