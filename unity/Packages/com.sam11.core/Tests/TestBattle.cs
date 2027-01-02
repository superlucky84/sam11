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

        /// <param name="units">"부대 주장 병과 병력 열,행". 부장은 주장 뒤에 +로 잇는다.</param>
        /// <param name="player">공격받으면 대응을 물어볼 세력</param>
        /// <param name="narrow">쇠사슬을 칠 수 있는 물목의 칸들</param>
        /// <param name="facing">관문이 보는 방향</param>
        /// <param name="trail">산길의 칸들과 처음부터 아는 세력</param>
        /// <param name="gate">적으면 성 대신 그 칸의 관문이나 항구를 여포군이 지킨다.</param>
        public static Battle Start(uint seed, string[] units, int garrison = 5000, int defense = 2000, int lastTurn = 15,
            string[] rows = null, int food = 5000, string player = null, (int Col, int Row)? gate = null, bool thick = false,
            int towers = 0, int chains = 0, (int Col, int Row)[] narrow = null, int facing = 0, (int Col, int Row)[] trail = null, string knows = "lu")
        {
            string Quote(string text) => $"\"{text}\"";
            string Coord(int col, int row)
            {
                HexCoord c = Hex.FromOffset(col, row);
                return $"{{\"q\":{c.Q},\"r\":{c.R}}}";
            }

            List<string[]> specs = units.Select(u => u.Split(' ')).ToList();
            string Faction(string[] s) => s[0].Split('-')[0];
            string Leader(string faction) => specs.First(s => Faction(s) == faction)[1].Split('+')[0];
            string FactionJson(string id, string name) =>
                $"{{\"id\":\"{id}\",\"name\":\"{name}\",\"shortName\":\"{name}\",\"leaderId\":\"{Leader(id)}\",\"color\":\"#000000\",\"accentColor\":\"#000000\"}}";
            string UnitJson(string[] s)
            {
                int[] at = s[4].Split(',').Select(int.Parse).ToArray();
                string[] officers = s[1].Split('+');
                return $"{{\"id\":\"{s[0]}\",\"factionId\":\"{Faction(s)}\",\"commanderId\":\"{officers[0]}\",\"deputyIds\":[{string.Join(",", officers.Skip(1).Select(Quote))}],\"branch\":\"{s[2]}\","
                    + $"\"troops\":{s[3]},\"morale\":80,\"food\":{food},\"coord\":{Coord(at[0], at[1])},\"facing\":0}}";
            }

            string strong = $"\"factionId\":\"lu\",\"troops\":{garrison},\"defense\":{defense},\"maxDefense\":{defense},\"thick\":{(thick ? "true" : "false")},\"towers\":{towers},\"chains\":{chains}";
            string narrows = narrow == null ? "" : $"{{\"name\":\"물목\",\"cells\":[{string.Join(",", narrow.Select(c => Coord(c.Col, c.Row)))}]}}";
            string gates = gate == null ? "" : $"{{\"id\":\"castle\",\"name\":\"호로관\",\"hanja\":\"虎牢關\",\"coord\":{Coord(gate.Value.Col, gate.Value.Row)},\"facing\":{facing},{strong}}}";
            string trails = trail == null ? "" : $"{{\"id\":\"trail\",\"name\":\"북쪽 산길\",\"knownBy\":[{(knows == "" ? "" : Quote(knows))}],\"cells\":[{string.Join(",", trail.Select(c => Coord(c.Col, c.Row)))}]}}";
            string cities = gate != null ? "" : $"{{\"id\":\"castle\",\"name\":\"복양\",\"hanja\":\"濮陽\",\"coord\":{Coord(2, 3)},\"gold\":0,\"food\":0,"
                + $"\"morale\":80,\"order\":80,{strong},\"weapons\":{{\"spear\":0,\"halberd\":0,\"bow\":0,\"cavalry\":0}},\"plotCoords\":[]}}";
            string scenario = "{\"id\":\"t\",\"name\":\"t\",\"year\":196,\"month\":1,\"decade\":1,\"description\":\"\","
                + $"\"objective\":{{\"attackerId\":\"wei\",\"castleId\":\"castle\",\"lastTurn\":{lastTurn}}},"
                + $"\"mapWidth\":16,\"mapHeight\":10,\"rows\":[{string.Join(",", (rows ?? Rows).Select(Quote))}],\"gates\":[{gates}],\"narrows\":[{narrows}],\"trails\":[{trails}],"
                + $"\"factions\":[{FactionJson("wei", "조조군")},{FactionJson("lu", "여포군")}],"
                + $"\"cities\":[{cities}],"
                + $"\"officerIds\":[{string.Join(",", specs.SelectMany(s => s[1].Split('+')).Select(Quote))}],\"units\":[{string.Join(",", specs.Select(UnitJson))}]}}";
            return new Battle(GameData.Load(name => name == "test" ? scenario : TestFiles.ReadData(name), "test"), seed, player);
        }

        public static Battle Puyang(uint seed, string player = null) =>
            new Battle(GameData.Load(TestFiles.ReadData, "battle-puyang.json"), seed, player);

        public static Battle Hulao(uint seed, string player = null) =>
            new Battle(GameData.Load(TestFiles.ReadData, "battle-hulao.json"), seed, player);

        public static Battle Yanjin(uint seed, string player = null) =>
            new Battle(GameData.Load(TestFiles.ReadData, "battle-yanjin.json"), seed, player);

        public static Battle Luoyang(uint seed, string player = null) =>
            new Battle(GameData.Load(TestFiles.ReadData, "battle-luoyang.json"), seed, player);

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
