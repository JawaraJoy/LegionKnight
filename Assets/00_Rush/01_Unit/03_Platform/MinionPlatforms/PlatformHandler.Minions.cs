using System.Collections.Generic;
using UnityEngine;

namespace Rush
{
    public partial class PlatformHandler
    {
        private MinionPlatformScheduleConfig m_MinionPlatforms;
        private MinionPlatformEncounter m_MinionEncounter;
        private int m_OrdinaryPlatformsSinceMinion;
        private readonly Dictionary<PlatformConfig, List<MinionUnitConfig>> m_MinionCandidates = new();
        private readonly List<PlatformConfig> m_AvailableMinionPlatforms = new();

        public MinionPlatformScheduleConfig MinionPlatforms => m_MinionPlatforms;
        public bool AllowsMinionPlatforms => m_MinionEncounter.AllowsPlatforms;
        public int OrdinaryPlatformsSinceMinion => m_OrdinaryPlatformsSinceMinion;

        public void ConfigureMinionPlatforms(MinionPlatformScheduleConfig schedule)
        {
            if (m_MinionPlatforms != null && m_MinionPlatforms.EncounterTicket != null)
                m_MinionPlatforms.EncounterTicket.Unregister(HandleMinionEncounter);
            m_MinionPlatforms = schedule;
            ClearMinionEncounterInternal();
            if (isActiveAndEnabled && schedule != null && schedule.EncounterTicket != null)
                schedule.EncounterTicket.Register(HandleMinionEncounter);
        }

        private void OnEnable()
        {
            if (m_MinionPlatforms != null && m_MinionPlatforms.EncounterTicket != null)
                m_MinionPlatforms.EncounterTicket.Register(HandleMinionEncounter);
        }

        private void OnDisable()
        {
            if (m_MinionPlatforms != null && m_MinionPlatforms.EncounterTicket != null)
                m_MinionPlatforms.EncounterTicket.Unregister(HandleMinionEncounter);
        }

        private void HandleMinionEncounter(MinionPlatformEncounter encounter)
        {
            m_MinionEncounter = encounter;
            m_MinionCandidates.Clear();
            if (!encounter.AllowsPlatforms || encounter.Wave == null || m_MinionPlatforms == null) return;
            foreach (MinionWaveField batch in encounter.Wave.MinionWaveFields)
            {
                if (batch?.MinionConfigs == null) continue;
                foreach (MinionUnitConfig minion in batch.MinionConfigs)
                {
                    PlatformConfig platform = m_MinionPlatforms.PlatformFor(minion);
                    if (platform == null) continue;
                    if (!m_MinionCandidates.TryGetValue(platform, out List<MinionUnitConfig> candidates))
                    {
                        candidates = new List<MinionUnitConfig>();
                        m_MinionCandidates.Add(platform, candidates);
                    }
                    if (!candidates.Contains(minion)) candidates.Add(minion);
                }
            }
        }

        private void ClearMinionEncounterInternal()
        {
            m_MinionEncounter = default;
            m_MinionCandidates.Clear();
            m_OrdinaryPlatformsSinceMinion = 0;
        }

        private void PrewarmMinionPlatformsInternal(PlatformController controller)
        {
            if (m_MinionPlatforms == null) return;
            foreach (MinionPlatformEntryField entry in m_MinionPlatforms.Entries)
                if (entry?.Platform != null && !m_Pools.ContainsKey(entry.Platform.BaseInfo.Id))
                    PreWarm(entry.Platform, controller);
        }

        private void SelectNextPlatformInternal(out PlatformConfig platform, out MinionUnitConfig minion)
        {
            platform = null;
            minion = null;
            if (m_MinionPlatforms != null && m_MinionEncounter.AllowsPlatforms &&
                m_CurrentStackedPlatformsCount >= m_MinionPlatforms.Pacing.OpeningOrdinaryPlatforms &&
                m_OrdinaryPlatformsSinceMinion >= m_MinionPlatforms.Pacing.OrdinaryPlatformsBetweenMinions &&
                Random.value < m_MinionPlatforms.Pacing.Chance)
            {
                m_AvailableMinionPlatforms.Clear();
                foreach (var candidate in m_MinionCandidates)
                    if (HasAvailableInstance(candidate.Key)) m_AvailableMinionPlatforms.Add(candidate.Key);
                if (m_AvailableMinionPlatforms.Count > 0)
                {
                    platform = m_AvailableMinionPlatforms[Random.Range(0, m_AvailableMinionPlatforms.Count)];
                    List<MinionUnitConfig> variants = m_MinionCandidates[platform];
                    minion = variants[Random.Range(0, variants.Count)];
                    return;
                }
            }
            platform = GetWeightedRandomAvailablePlatformConfig(m_WaitingListPlatformConfigs);
        }

        private void RecordPlatformAppearanceInternal(MinionUnitConfig minion)
        {
            m_OrdinaryPlatformsSinceMinion = minion != null ? 0 : m_OrdinaryPlatformsSinceMinion + 1;
        }

        internal void ResolveMinionLanding(Platform2D platform)
        {
            if (m_IsResetting || m_MinionPlatforms == null || platform.LandingMinion == null) return;
            m_MinionPlatforms.SpawnTicket?.RaiseMinion(platform.LandingMinion, platform.MinionRunGeneration);
        }
    }
}
