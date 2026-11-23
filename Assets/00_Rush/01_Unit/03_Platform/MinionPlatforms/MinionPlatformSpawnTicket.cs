using UnityEngine;

namespace Rush
{
    public readonly struct MinionPlatformSpawnRequest
    {
        public MinionUnitConfig Minion { get; }
        public int RunGeneration { get; }
        public MinionPlatformSpawnRequest(MinionUnitConfig minion, int runGeneration)
        {
            Minion = minion;
            RunGeneration = runGeneration;
        }
    }

    [CreateAssetMenu(menuName = "Rush/Events/Minion Platform Spawn")]
    public sealed class MinionPlatformSpawnTicket : EvenTicketConfig<MinionPlatformSpawnRequest>
    {
        public void RaiseMinion(MinionUnitConfig minion, int runGeneration) =>
            RaiseInternal(new MinionPlatformSpawnRequest(minion, runGeneration));
    }
}
