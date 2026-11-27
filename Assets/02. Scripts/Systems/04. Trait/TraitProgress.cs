using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Traits
{
    public sealed class TraitProgress
    {
        private readonly HashSet<string> paidIds;
        public int Earned { get; }
        public IReadOnlyDictionary<string, int> Ranks { get; }
        public IEnumerable<string> PaidIds => paidIds.OrderBy(id => id, StringComparer.Ordinal);
        public int Spent { get; }
        public int Available => Earned - Spent;

        public TraitProgress(int earned, IDictionary<string, int> ranks, IEnumerable<string> paid)
        {
            if (earned < 0 || ranks.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value <= 0))
                throw new ArgumentException("저장된 특성 포인트 또는 투자 단계가 유효하지 않습니다.");
            long spent = ranks.Values.Sum(rank => (long)rank);
            if (spent > earned)
                throw new ArgumentException("저장된 투자가 획득한 특성 포인트를 초과합니다.");

            Earned = earned;
            Spent = (int)spent;
            Ranks = new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(ranks, StringComparer.Ordinal));
            paidIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in paid)
            {
                if (string.IsNullOrWhiteSpace(id) || !paidIds.Add(id))
                    throw new ArgumentException($"유효하지 않거나 중복된 특성 지급 기록: {id}");
            }
        }

        public bool WasPaid(string id) => paidIds.Contains(id);

        public TraitProgress WithAchievement(string id, int amount)
        {
            if (amount <= 0 || WasPaid(id))
                return this;
            return new TraitProgress(checked(Earned + amount), new Dictionary<string, int>(Ranks), paidIds.Append(id));
        }

        public TraitProgress WithRanks(IDictionary<string, int> ranks) => new(Earned, ranks, paidIds);
    }
}
