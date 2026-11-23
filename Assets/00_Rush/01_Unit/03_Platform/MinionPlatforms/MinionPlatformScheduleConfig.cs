using System;
using UnityEngine;

namespace Rush
{
    [Serializable]
    public sealed class MinionPlatformEntryField
    {
        [SerializeField] private PlatformConfig m_Platform;
        [SerializeField] private MinionUnitConfig[] m_MinionVariants = Array.Empty<MinionUnitConfig>();
        public PlatformConfig Platform => m_Platform;
        public bool Matches(MinionUnitConfig minion) =>
            minion != null && Array.IndexOf(m_MinionVariants, minion) >= 0;
    }

    [Serializable]
    public sealed class MinionPlatformPacingField
    {
        [SerializeField, Min(0)] private int m_OpeningOrdinaryPlatforms = 3;
        [SerializeField, Min(1)] private int m_OrdinaryPlatformsBetweenMinions = 3;
        [SerializeField, Range(0f, 1f)] private float m_Chance = 0.25f;
        public int OpeningOrdinaryPlatforms => Mathf.Max(0, m_OpeningOrdinaryPlatforms);
        public int OrdinaryPlatformsBetweenMinions => Mathf.Max(1, m_OrdinaryPlatformsBetweenMinions);
        public float Chance => Mathf.Clamp01(m_Chance);
    }

    [CreateAssetMenu(menuName = "Rush/Level/Minion Platform Schedule")]
    public sealed class MinionPlatformScheduleConfig : ScriptableObject
    {
        [SerializeField] private MinionPlatformSpawnTicket m_SpawnTicket;
        [SerializeField] private MinionPlatformEncounterTicket m_EncounterTicket;
        [SerializeField] private MinionPlatformPacingField m_Pacing = new();
        [SerializeField] private MinionPlatformEntryField[] m_Entries = Array.Empty<MinionPlatformEntryField>();
        public MinionPlatformSpawnTicket SpawnTicket => m_SpawnTicket;
        public MinionPlatformEncounterTicket EncounterTicket => m_EncounterTicket;
        public MinionPlatformPacingField Pacing => m_Pacing;
        public MinionPlatformEntryField[] Entries => m_Entries;
        public PlatformConfig PlatformFor(MinionUnitConfig minion)
        {
            foreach (MinionPlatformEntryField entry in m_Entries)
                if (entry != null && entry.Matches(minion)) return entry.Platform;
            return null;
        }
    }
}
