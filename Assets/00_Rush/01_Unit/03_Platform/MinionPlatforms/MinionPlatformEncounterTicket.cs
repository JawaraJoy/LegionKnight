using UnityEngine;

namespace Rush
{
    public readonly struct MinionPlatformEncounter
    {
        public EnemyWaveConfig Wave { get; }
        public bool AllowsPlatforms { get; }
        public int RunGeneration { get; }
        public MinionPlatformEncounter(EnemyWaveConfig wave, bool allowsPlatforms, int runGeneration)
        {
            Wave = wave;
            AllowsPlatforms = allowsPlatforms;
            RunGeneration = runGeneration;
        }
    }

    [CreateAssetMenu(menuName = "Rush/Events/Minion Platform Encounter")]
    public sealed class MinionPlatformEncounterTicket : EvenTicketConfig<MinionPlatformEncounter>
    {
        public void RaiseEncounter(EnemyWaveConfig wave, bool allowsPlatforms, int runGeneration) =>
            RaiseInternal(new MinionPlatformEncounter(wave, allowsPlatforms, runGeneration));
    }
}
