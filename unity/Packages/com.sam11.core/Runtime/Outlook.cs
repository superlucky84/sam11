using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>누구나 볼 수 있는 거점의 모습</summary>
    internal readonly struct Bastion
    {
        public readonly WorldPlace Place;
        public readonly int Troops, Defense, MaxDefense;
        public readonly bool Thick;
        /// <summary>이곳을 치고 있는 나라. 싸움이 없으면 null</summary>
        public readonly string AttackerId;

        public Bastion(WorldPlace place, Hold hold, string attackerId)
        {
            (Place, Troops, Defense, MaxDefense, Thick, AttackerId) = (place, hold.Troops, hold.Defense, hold.MaxDefense, hold.Thick, attackerId);
        }
    }

    /// <summary>
    /// 한 나라가 아는 천하와 그 나라가 내릴 수 있는 명령 (DC-56). 나라를 움직이는 AI는 이것만 받는다.
    /// 제 나라 밖에서는 거점의 수비병과 성벽, 싸움이 벌어진 곳, 가까이 온 부대만 보인다 (규칙서 RL-458).
    /// </summary>
    internal sealed class Outlook
    {
        private readonly Campaign _war;
        private List<Bastion> _places;

        public Outlook(Campaign war, Nation mine)
        {
            _war = war;
            Mine = mine;
            Lord = war.LordOf(mine.FactionId);
            Armies = war.ArmiesOf(mine.FactionId);
            Enemies = war.See(mine);
            Battles = war.ViewsOf(mine.FactionId);
        }

        public Nation Mine { get; }
        /// <summary>군주. 장수 자료에 없으면 null</summary>
        public Officer Lord { get; }
        /// <summary>시작하고 지나간 턴</summary>
        public int Turn => _war.Turn;
        /// <summary>길 위의 내 부대와 길목에 머무는 내 부대</summary>
        public IReadOnlyList<Army> Armies { get; }
        /// <summary>눈에 보이는 남의 부대</summary>
        public IReadOnlyList<Sighting> Enemies { get; }
        /// <summary>내가 치거나 지키는 싸움터와, 거기서 내가 보는 것</summary>
        public IReadOnlyList<(WorldPlace Place, FactionView View)> Battles { get; }
        /// <summary>모든 도시와 길목</summary>
        public IReadOnlyList<Bastion> Places => _places ??= _war.Bastions().ToList();

        public Bastion At(string placeId) => Places.First(p => p.Place.Id == placeId);

        public bool IsMine(WorldPlace place) => place.FactionId == Mine.FactionId;

        /// <summary>한 번에 군사를 낼 만한 거리 (길의 힘). 더 먼 곳은 갈 수 없는 것으로 친다.</summary>
        public const double Reach = 2400;

        public IReadOnlyList<MusterGoal> Goals(string cityId) => _war.Goals(Mine, cityId, Reach);

        /// <summary>그곳으로 가는 길을 막고 선 남의 길목. 없으면 null</summary>
        public WorldPlace Barrier(string cityId, string goalId) => _war.Barrier(Mine, cityId, goalId);

        /// <param name="share">도시의 병사 가운데 부대 하나가 데려갈 몫</param>
        /// <returns>꾸릴 수 없으면 null</returns>
        public MusterOrder Advise(string cityId, string goalId, double share) => _war.Advise(Mine, cityId, goalId, share);

        /// <returns>보냈으면 참</returns>
        public bool Send(MusterOrder order) => _war.Send(Mine, order) == null;

        public Diversion PlanDivert(Army army, string goalId) => _war.PlanDivert(army, goalId);

        public void Divert(Army army, string goalId) => _war.Divert(army, goalId);

        public void Recall(Army army) => _war.Recall(army);
    }
}
