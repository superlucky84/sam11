using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core.Tests
{
    /// <summary>왼쪽 위에 여포군의 성이 있는 작은 들판. 시험마다 부대를 적어 넣는다.</summary>
    internal static class TestBattle
    {
        private static readonly string[] Rows =
        {
            "................", "................", "..CC............", ".CCC............", "..CC............",
            "................", "................", "................", "................", "................",
        };

        /// <param name="units">"부대 주장 병과 병력 열,행"</param>
        /// <param name="player">공격받으면 대응을 물어볼 세력</param>
        public static Battle Start(uint seed, string[] units, int garrison = 5000, int defense = 2000, int lastTurn = 15,
            string[] rows = null, int food = 5000, string player = null)
        {
            string Quote(string text) => $"\"{text}\"";
            string Coord(int col, int row)
            {
                HexCoord c = Hex.FromOffset(col, row);
                return $"{{\"q\":{c.Q},\"r\":{c.R}}}";
            }

            List<string[]> specs = units.Select(u => u.Split(' ')).ToList();
            string Faction(string[] s) => s[0].Split('-')[0];
            string Leader(string faction) => specs.First(s => Faction(s) == faction)[1];
            string FactionJson(string id, string name) =>
                $"{{\"id\":\"{id}\",\"name\":\"{name}\",\"shortName\":\"{name}\",\"leaderId\":\"{Leader(id)}\",\"color\":\"#000000\",\"accentColor\":\"#000000\"}}";
            string UnitJson(string[] s)
            {
                int[] at = s[4].Split(',').Select(int.Parse).ToArray();
                return $"{{\"id\":\"{s[0]}\",\"factionId\":\"{Faction(s)}\",\"commanderId\":\"{s[1]}\",\"deputyIds\":[],\"branch\":\"{s[2]}\","
                    + $"\"troops\":{s[3]},\"morale\":80,\"food\":{food},\"coord\":{Coord(at[0], at[1])},\"facing\":0}}";
            }

            string scenario = "{\"id\":\"t\",\"name\":\"t\",\"year\":196,\"month\":1,\"decade\":1,\"description\":\"\","
                + $"\"objective\":{{\"attackerId\":\"wei\",\"cityId\":\"castle\",\"lastTurn\":{lastTurn}}},"
                + $"\"mapWidth\":16,\"mapHeight\":10,\"rows\":[{string.Join(",", (rows ?? Rows).Select(Quote))}],\"gates\":[],"
                + $"\"factions\":[{FactionJson("wei", "조조군")},{FactionJson("lu", "여포군")}],"
                + $"\"cities\":[{{\"id\":\"castle\",\"name\":\"복양\",\"hanja\":\"濮陽\",\"coord\":{Coord(2, 3)},\"factionId\":\"lu\",\"gold\":0,\"food\":0,"
                + $"\"troops\":{garrison},\"morale\":80,\"order\":80,\"defense\":{defense},\"maxDefense\":{defense},"
                + "\"weapons\":{\"spear\":0,\"halberd\":0,\"bow\":0,\"cavalry\":0},\"plotCoords\":[]}],"
                + $"\"officerIds\":[{string.Join(",", specs.Select(s => Quote(s[1])))}],\"units\":[{string.Join(",", specs.Select(UnitJson))}]}}";
            return new Battle(GameData.Load(name => name == "test" ? scenario : TestFiles.ReadData(name), "test"), seed, player);
        }

        public static Battle Puyang(uint seed, string player = null) =>
            new Battle(GameData.Load(TestFiles.ReadData, "battle-puyang.json"), seed, player);

        public static HexCoord At(int col, int row) => Hex.FromOffset(col, row);

        public static Outcome Do(this Outcome outcome)
        {
            if (!outcome.Ok) throw new InvalidOperationException(outcome.Error);
            return outcome;
        }

        /// <summary>결과를 견줄 수 있게 사건을 한 줄씩 적는다.</summary>
        public static string Describe(this Outcome outcome) => string.Join("\n", outcome.Events.Select(e =>
            e is UnitMoved m ? $"{m.UnitId} {string.Join(" ", m.Path)}" : $"{e.GetType().Name} {e.Text}"));
    }
}
