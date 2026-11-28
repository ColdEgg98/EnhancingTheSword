using System;

namespace Traits
{
    [Serializable]
    public sealed class TraitRuntimeState
    {
        public long warmUntil, warmReadyAt;
        public string targetId;
        public int flow, maintains, echoes;
        public bool awakened;

        public TraitRuntimeState Copy() => (TraitRuntimeState)MemberwiseClone();

        public void SelectTarget(string id)
        {
            if (targetId == id) return;
            targetId = id;
            flow = maintains = 0;
            awakened = false;
        }

        public double Bonus(long now, int warmRank) =>
            (now < warmUntil ? 3.3 * warmRank : 0) + flow * 3;

        public void Reset()
        {
            warmUntil = 0;
            echoes = 0;
            targetId = null;
            flow = maintains = 0;
            awakened = false;
        }

        public void Resolve(long now, int warmRank, int flowRank, int awakenRank,
            bool success, bool maintain, bool earnEchoOnDestruction, bool cancelled,
            bool hadEcho, bool preserveEcho, Func<double> roll)
        {
            if (hadEcho && !preserveEcho) echoes--;
            if (!hadEcho && earnEchoOnDestruction) echoes = 3;
            if (cancelled) return;

            awakened = false;
            maintains = maintain && awakenRank > 0 ? Math.Min(5, maintains + 1) : 0;
            if (awakenRank > 0 && maintains >= 6 - awakenRank) awakened = true;
            if (warmRank > 0 && maintain && now >= warmReadyAt)
            {
                warmUntil = checked(now + 8_000L * warmRank);
                warmReadyAt = checked(warmUntil + 30_000L);
            }
            if (flowRank == 0 || !success || flow >= flowRank) flow = 0;
            else if (flow > 0) flow++;
            else if (roll() < 0.1 * flowRank) flow = 1;
        }
    }
}
