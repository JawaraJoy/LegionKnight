using System.Collections.Generic;
using UnityEngine;

namespace Rush
{
    public partial class EnemyWaveHandler
    {
        [SerializeField] private MinionPlatformSpawnTicket m_MinionPlatformSpawnTicket;
        [SerializeField] private MinionPlatformEncounterTicket m_MinionPlatformEncounterTicket;
        private readonly Queue<MinionUnitConfig> m_PendingPlatformMinions = new();
        private bool m_PlatformEncounterActive;
        public int PendingPlatformMinionCount => m_PendingPlatformMinions.Count;

        private void OnEnable()
        {
            m_MinionPlatformSpawnTicket?.Register(HandlePlatformMinionRequest);
        }

        private void OnDisable()
        {
            m_MinionPlatformSpawnTicket?.Unregister(HandlePlatformMinionRequest);
            ClearPlatformMinionsInternal();
            PublishMinionPlatformEncounterInternal();
        }

        private void Update()
        {
            if (m_PendingPlatformMinions.Count > 0 && Time.timeScale > 0f)
                DrainPlatformMinionsInternal();
        }

        private void HandlePlatformMinionRequest(MinionPlatformSpawnRequest request)
        {
            if (!m_PlatformEncounterActive || m_IsResetting || request.Minion == null ||
                request.RunGeneration != m_SpawnGeneration) return;
            m_PendingPlatformMinions.Enqueue(request.Minion);
            DrainPlatformMinionsInternal();
        }

        private void DrainPlatformMinionsInternal()
        {
            if (!m_PlatformEncounterActive || m_IsResetting || m_PendingPlatformMinions.Count == 0 ||
                Time.timeScale <= 0f) return;
            Transform origin = m_EnemyWavePost != null ? m_EnemyWavePost.PostToSpawn : null;
            if (origin == null) return;
            MinionUnitConfig minion = m_PendingPlatformMinions.Peek();
            if (!CanSpawnMinionBatchInternal(new EnemyUnitConfig[] { minion })) return;
            var occupied = new List<Vector3>(m_RecentMinionSpawnPositions);
            foreach (Unit unit in m_ReservedEnemies)
                if (unit != null) occupied.Add(unit.transform.position);
            Vector3 position = origin.position;
            Quaternion rotation = origin.rotation;
            MinionWaveField[] batches = m_CurrentEnemyWave?.MinionWaveFields;
            MinionWaveField batch = batches != null && batches.Length > 0
                ? batches[Mathf.Clamp(m_CurrenWaveIndex, 0, batches.Length - 1)] : null;
            if (batch?.SpawnShapeConfig is CircleSpawnShapeConfig circle)
                circle.GetDistributedSpawnTransform(origin, 0, 1, occupied, out position, out rotation);
            else if (batch?.SpawnShapeConfig != null)
                batch.SpawnShapeConfig.GetSpawnTransform(origin, 0, 1, out position, out rotation);
            int previousCount = m_ReservedEnemies.Count;
            SpawnUnitInternal(minion, position, rotation, false);
            if (m_ReservedEnemies.Count == previousCount) return;
            m_PendingPlatformMinions.Dequeue();
            m_RecentMinionSpawnPositions.Add(position);
            while (m_RecentMinionSpawnPositions.Count > Mathf.Max(0, m_RecentSpawnCount))
                m_RecentMinionSpawnPositions.RemoveAt(0);
        }

        private void PublishMinionPlatformEncounterInternal()
        {
            m_MinionPlatformEncounterTicket?.RaiseEncounter(m_CurrentEnemyWave,
                m_PlatformEncounterActive && !m_IsResetting && m_WaveState == WaveState.Minion &&
                m_BossUnitExisten == null, m_SpawnGeneration);
        }

        private void ClearPlatformMinionsInternal()
        {
            m_PlatformEncounterActive = false;
            m_PendingPlatformMinions.Clear();
        }
    }
}
