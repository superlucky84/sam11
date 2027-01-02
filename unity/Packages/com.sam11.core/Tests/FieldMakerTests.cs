using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>전국 지도에서 떼어 만든 전장 (규칙서 RL-448)</summary>
    public class FieldMakerTests
    {
        private static readonly WorldMap Map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
        private static readonly Passage Ways = new Passage(Map);
        private static readonly GameData Data = GameData.Load(TestFiles.ReadData, "battle-puyang.json");
        private static readonly (double East, double South)[] Sides = { (0, -1), (1, -.3), (.6, .8), (-1, .4) };

        private static IEnumerable<WorldPlace> Places => Map.Cities.Concat<WorldPlace>(Map.Posts);

        private static Scenario Make(WorldPlace goal, (double, double) toward)
        {
            Scenario made = FieldMaker.Make(Map, Ways, goal, toward, Data.Scenario.Factions, new GameDate(196, 4, 2));
            made.Objective = new Objective { AttackerId = "wei", CastleId = goal.Id };
            foreach (Stronghold place in made.Cities.Concat<Stronghold>(made.Gates)) (place.FactionId, place.Troops, place.Defense, place.MaxDefense) = ("lu", 5000, 5000, 5000);
            return made;
        }

        private static BattleState State(Scenario made) => new Battle(Data.With(made), 1, "wei").State;

        [Test]
        public void 어느_거점을_어느_쪽에서_쳐도_병과마다_가장자리에서_성까지_길이_있다()
        {
            foreach (WorldPlace goal in Places)
                foreach ((double, double) toward in Sides)
                {
                    Scenario made = Make(goal, toward);
                    BattleState field = State(made);
                    CastleState castle = field.Castle(goal.Id);
                    Assert.AreEqual(goal is WorldCity ? 7 : ((WorldPost)goal).Kind == PostKind.Port ? 5 : 3, castle.Cells.Count(), goal.Name);
                    foreach (Branch branch in new[] { Branch.Spear, Branch.Cavalry, Branch.Ram })
                    {
                        HexCoord entry = Muster.Entry(field, castle.Coord, new MoveProfile(branch), toward);
                        Assert.IsTrue(made.Map.Contains(entry) && Hex.Distance(entry, castle.Coord) >= 5, $"{goal.Name} {toward} {branch}: {entry}");
                    }
                }
        }

        [Test]
        public void 같은_곳에_같은_쪽으로_쳐들어오면_늘_같은_전장이다()
        {
            string Draw(Scenario s) => string.Concat(s.Map.Coords.Select(c => (int)s.Map[c] % 10));
            foreach (WorldPlace goal in Places) Assert.AreEqual(Draw(Make(goal, (1, 0))), Draw(Make(goal, (1, 0))), goal.Name);
        }

        [Test]
        public void 배로_온_부대는_물_위에서_시작해_성벽에_닿는다()
        {
            foreach (WorldPlace goal in Places.Where(p => p is WorldPost post ? post.Kind == PostKind.Port : Passage.IsHarbor(Map, (WorldCity)p)))
                foreach ((double, double) toward in Sides)
                {
                    BattleState field = State(Make(goal, toward));
                    CastleState castle = field.Castle(goal.Id);
                    Assert.IsTrue(field.Afloat(Muster.Entry(field, castle.Coord, new MoveProfile(Branch.Spear), toward, true)), $"{goal.Name} {toward}");
                    Assert.IsTrue(castle.Cells.SelectMany(c => Hex.Directions.Select(d => c + d)).Any(c => field.Map.TryGet(c, out Terrain t) && t == Terrain.River), $"{goal.Name}: 물이 닿지 않는다");
                    Assert.IsTrue(field.Map.Coords.Any(c => field.Map[c] == Terrain.Shore), $"{goal.Name} {toward}: 모래톱이 없다");
                }
        }

        [Test]
        public void 관문은_양옆이_산으로_막혀_앞뒤로만_지나간다()
        {
            foreach (WorldPost post in Map.Posts.Where(p => p.Kind == PostKind.Pass))
            {
                BattleState field = State(Make(post, (0, 1)));
                CastleState gate = field.Castle(post.Id);
                Assert.IsTrue(gate.Facing.HasValue, post.Name);
                // 성벽에 닿은 칸은 앞과 뒤 둘로 갈리고, 뒤쪽은 지키는 쪽의 것이다.
                List<HexCoord> beside = gate.Cells.SelectMany(c => Hex.Directions.Select(d => c + d)).Where(c => field.Map.TryGet(c, out Terrain t) && t != Terrain.Mountain && field.CastleAt(c) == null).Distinct().ToList();
                Assert.IsTrue(beside.Any(c => Battlefields.Behind(gate, c)) && beside.Any(c => !Battlefields.Behind(gate, c)), post.Name);
                foreach (HexCoord c in beside.Where(c => Battlefields.Behind(gate, c)))
                    Assert.IsTrue(Hex.Directions.Select(d => c + d).All(n => !beside.Contains(n) || Battlefields.Behind(gate, n)), $"{post.Name}: 성벽 옆으로 샌다 {c}");
            }
        }
    }
}
