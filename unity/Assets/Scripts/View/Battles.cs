using System.Collections.Generic;
using System.Linq;

namespace Sam11.View
{
    /// <summary>전국 지도에서 고를 수 있는 전장 하나 (규칙서 RL-118)</summary>
    public sealed class BattleSite
    {
        public string File, Name;
        /// <summary>싸우는 도시나 길목</summary>
        public string PlaceId;
        /// <summary>맡을 수 있는 세력과 단추에 적을 말</summary>
        public (string FactionId, string Text)[] Sides;
    }

    /// <summary>지금 있는 전장과, 다음에 열 전장</summary>
    public static class Battles
    {
        public static readonly IReadOnlyList<BattleSite> All = new[]
        {
            new BattleSite { File = "battle-puyang.json", Name = "복양 공방", PlaceId = "puyang", Sides = new[] { ("wei", "조조군으로 치기") } },
            new BattleSite { File = "battle-hulao.json", Name = "호로관 공방", PlaceId = "hulao", Sides = new[] { ("wei", "조조군으로 지키기"), ("lu", "여포군으로 치기") } },
            new BattleSite { File = "battle-yanjin.json", Name = "연진 공방", PlaceId = "yanjin", Sides = new[] { ("wei", "조조군으로 지키기"), ("lu", "여포군으로 건너가 치기") } },
            new BattleSite { File = "battle-luoyang.json", Name = "낙양 공방", PlaceId = "luoyang", Sides = new[] { ("wei", "조조군으로 지키기"), ("yuan", "원술군으로 치기") } },
        };

        public static BattleSite Chosen = All[0];
        public static string Player = "wei";

        public static BattleSite At(string placeId) => All.FirstOrDefault(b => b.PlaceId == placeId);

        public static void Choose(BattleSite site, string factionId)
        {
            Chosen = site;
            Player = factionId;
        }
    }
}
