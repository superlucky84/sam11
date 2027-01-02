using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>모든 나라를 AI에게 맡기고 천하를 여러 해 돌린다: core-tests/run.sh world [판수] [턴] [흐름을 볼 시드] [idle]. idle이면 내 나라는 아무것도 하지 않는다. 걸린 시간은 한 판만 돌릴 때 맞다.</summary>
internal static class World
{
    /// <summary>한 판에서 일어난 일</summary>
    private sealed class Tale
    {
        public readonly Dictionary<string, int> Fallen = new Dictionary<string, int>();
        public readonly List<double> Took = new List<double>();
        /// <summary>싸움마다 이긴 쪽이 치는 쪽인지, 도시인지</summary>
        public readonly List<(int Turn, bool City, bool Taken)> Fights = new List<(int, bool, bool)>();
        public Dictionary<string, int> Cities;
        /// <summary>내 땅에 온 싸움과, 그 가운데 오는 것을 미리 본 것</summary>
        public int Invaded, Warned;
        /// <summary>내 땅으로 오는 부대가 처음 보였을 때 남은 턴</summary>
        public readonly List<int> Notice = new List<int>();
        /// <summary>내 땅에 온 싸움에 처음 닿은 부대의 병사와, 그때 그곳의 병사</summary>
        public readonly List<(int Turn, string Place, int Foe, int Own)> Blows = new List<(int, string, int, int)>();
    }

    public static void Report(int games, int turns, uint watch, bool idle)
    {
        var tales = new Tale[games];
        Parallel.For(0, games, i => tales[i] = Play((uint)i + 1, turns, (uint)i + 1 == watch, idle));
        List<double> took = tales.SelectMany(t => t.Took).OrderBy(t => t).ToList();
        Console.WriteLine($"{games}판 {turns}턴. 한 턴 {took.Average():0}ms, 느린 1% {took[(int)(took.Count * .99)]:0}ms, 가장 느린 턴 {took.Last():0}ms. 내 땅에 온 싸움 {tales.Sum(t => t.Invaded)}, 미리 본 것 {tales.Sum(t => t.Warned)}");
        Console.WriteLine("내 땅으로 오는 부대가 처음 보일 때 남은 턴: " + string.Join(", ", tales.SelectMany(t => t.Notice).GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key}턴 {g.Count()}번")));
        Console.WriteLine("첫해에 내 땅에 온 싸움 (턴 곳 적/우리): " + string.Join(", ", tales.SelectMany((t, i) => t.Blows.Where(b => b.Turn <= 36).Select(b => $"{i + 1}판 {b.Turn} {b.Place} {b.Foe:N0}/{b.Own:N0}"))));
        for (int year = 0; year * 36 < turns; year++)
        {
            List<(int Turn, bool City, bool Taken)> fights = tales.SelectMany(t => t.Fights).Where(f => (f.Turn - 1) / 36 == year).ToList(), cities = fights.Where(f => f.City).ToList();
            Console.WriteLine($"{year + 1}년째: 끝난 싸움 {fights.Count / (double)games:0.0}, 도시 싸움 {cities.Count / (double)games:0.0}, 그 가운데 빼앗음 {cities.Count(f => f.Taken) * 100 / Math.Max(1, cities.Count)}%, 사라진 나라 {tales.Sum(t => t.Fallen.Values.Count(f => (f - 1) / 36 == year)) / (double)games:0.0}");
        }
        WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
        foreach (WorldFaction faction in map.Factions.OrderByDescending(f => tales.Average(t => t.Cities[f.Id])))
        {
            List<int> fell = tales.Where(t => t.Fallen.ContainsKey(faction.Id)).Select(t => t.Fallen[faction.Id]).OrderBy(t => t).ToList();
            Console.WriteLine($"{faction.Name}: 처음 {map.Cities.Count(c => c.FactionId == faction.Id)}곳, 끝 평균 {tales.Average(t => t.Cities[faction.Id]):0.0}곳 ({tales.Min(t => t.Cities[faction.Id])}~{tales.Max(t => t.Cities[faction.Id])})"
                + (fell.Count > 0 ? $", 멸망 {fell.Count * 100 / games}% (가운데 {fell[fell.Count / 2]}턴, 첫해 {fell.Count(t => t <= 36) * 100 / games}%)" : ""));
        }
    }

    private static Tale Play(uint seed, int turns, bool watch, bool idle)
    {
        var tale = new Tale();
        WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
        var ways = new Passage(map);
        var war = new Campaign(TestFiles.ReadData, map, () => ways, seed) { Delegated = !idle };
        string Name(string id) => map.Factions.First(f => f.Id == id).Name;
        var fights = new HashSet<string>();
        var clock = new Stopwatch();
        for (int turn = 1; turn <= turns && war.Ending != Ending.Unified; turn++)
        {
            var seen = new HashSet<string>(war.Sightings.Where(s => s.Goal != null).Select(s => s.Goal.Id));
            clock.Restart();
            Tidings news = war.Pass();
            tale.Took.Add(clock.Elapsed.TotalMilliseconds);
            List<Front> invaded = news.Opened.Where(f => f.AttackerId != war.PlayerId).ToList();
            tale.Invaded += invaded.Count;
            tale.Notice.AddRange(news.Sighted.Where(s => s.Goal != null).Select(s => s.Turns));
            foreach (Front f in invaded) tale.Blows.Add((turn, f.Place.Name, f.Battle.State.Units.Where(u => u.FactionId == f.AttackerId).Sum(u => u.Troops), f.Battle.State.Units.Where(u => u.FactionId != f.AttackerId).Sum(u => u.Troops) + war.HoldAt(f.PlaceId).Troops));
            tale.Warned += invaded.Count(f => seen.Contains(f.PlaceId));
            foreach (Aftermath end in news.Rumors.Concat(news.Ended))
            {
                tale.Fights.Add((turn, end.Place is WorldCity, end.Taken));
                if (end.FallenId != null) tale.Fallen[end.FallenId] = turn;
                if (watch) Console.WriteLine($"{turn,4}   {end.Place.Name}: {Name(end.WinnerId)} 승{(end.Taken ? " (빼앗음)" : "")}{(end.FallenId != null ? $" ── {Name(end.FallenId)} 멸망" : "")}");
            }
            List<(WorldPlace Place, string AttackerId)> now = war.Wars.Concat(war.Fronts.Select(f => (f.Place, f.AttackerId))).ToList();
            if (watch)
                foreach ((WorldPlace place, string attacker) in now.Where(w => !fights.Contains(w.Place.Id)))
                    Console.WriteLine($"{turn,4} {Name(attacker)} → {place.Name}({Name(place.FactionId)}) 수비 {war.HoldAt(place.Id).Troops:N0} 성벽 {war.HoldAt(place.Id).Defense:N0}");
            fights = new HashSet<string>(now.Select(w => w.Place.Id));
        }
        tale.Cities = map.Factions.ToDictionary(f => f.Id, f => map.Cities.Count(c => c.FactionId == f.Id));
        return tale;
    }
}
