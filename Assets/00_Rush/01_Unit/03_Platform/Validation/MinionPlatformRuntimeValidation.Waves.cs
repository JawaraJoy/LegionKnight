#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Rush.Tests
{
    public partial class MinionPlatformRuntimeValidation
    {
        private void ScheduleChecksInternal()
        {
            var pacing = m_Schedule.Pacing; float chance = pacing.Chance; Set(pacing, "m_Chance", 1f);
            MinionUnitConfig minion = ActiveVariants.First(); StartEncounterInternal(minion);
            Set(m_Platform, "m_CurrentStackedPlatformsCount", 0);
            Set(m_Platform, "m_OrdinaryPlatformsSinceMinion", 0);
            for (int i = 0; i < 3; i++)
            {
                object[] args = { null, null }; Call(m_Platform, "SelectNextPlatformInternal", args);
                Check(args[1] == null, "Opening platform " + (i + 1) + " remains ordinary");
                Call(m_Platform, "RecordPlatformAppearanceInternal", new object[] { null });
                Set(m_Platform, "m_CurrentStackedPlatformsCount", i + 1);
            }
            object[] chosen = { null, null }; Call(m_Platform, "SelectNextPlatformInternal", chosen);
            Check(chosen[1] is MinionUnitConfig, "A minion platform becomes eligible after opening warmup");
            Call(m_Platform, "RecordPlatformAppearanceInternal", chosen[1]);
            for (int i = 0; i < 3; i++)
            {
                object[] args = { null, null }; Call(m_Platform, "SelectNextPlatformInternal", args);
                Check(args[1] == null, "Three ordinary platforms separate minion platforms");
                Call(m_Platform, "RecordPlatformAppearanceInternal", new object[] { null });
            }
            foreach (StageConfig stage in new[] { StageAsset("Stage_Classic"), StageAsset("Stage_Colossal") })
                foreach (EnemyWaveConfig wave in stage.EnemyWaveConfigs)
                {
                    m_Enemy.SetNewWave(wave, stage.StageMode != StageMode.Classic);
                    Check(!m_Platform.AllowsMinionPlatforms, "Rest phase excludes minion platforms: " + wave.name);
                    Call(m_Enemy, "SetWaveStateInternal", WaveState.Minion);
                    Set(m_Platform, "m_CurrentStackedPlatformsCount", 20); Set(m_Platform, "m_OrdinaryPlatformsSinceMinion", 3);
                    for (int i = 0; i < 12; i++)
                    {
                        object[] args = { null, null }; Call(m_Platform, "SelectNextPlatformInternal", args);
                        var type = args[1] as MinionUnitConfig;
                        Check(type != null && wave.MinionWaveFields.Any(b => b.MinionConfigs.Contains(type)) &&
                            m_Schedule.PlatformFor(type) == args[0], "Selection uses only current-wave minions: " + wave.name);
                    }
                    Call(m_Enemy, "SetWaveStateInternal", WaveState.Boss);
                    Check(!m_Platform.AllowsMinionPlatforms, "Boss phase excludes new minion platforms: " + wave.name);
                }
            Check(m_Platform.PreparedPlatformConfigs.Count == 1 && m_Platform.PreparedPlatformConfigs[0] == m_Basic,
                "Minion pool never enters hero card weights or prepared deck");
            Set(pacing, "m_Chance", chance); m_Enemy.ResetProgression();
        }

        private IEnumerator CapacityChecksInternal()
        {
            EnemyWaveConfig wave = StageAsset("Stage_Colossal").EnemyWaveConfigs[4];
            MinionUnitConfig regular = wave.MinionWaveFields.SelectMany(b => b.MinionConfigs)
                .First(c => !wave.SpawnPolicy.PriorityMinions.Contains(c));
            MinionUnitConfig priority = wave.SpawnPolicy.PriorityMinions.First();
            m_Enemy.SetNewWave(wave, true); Call(m_Enemy, "SetWaveStateInternal", WaveState.Minion);
            int cap = wave.SpawnPolicy.MaxConcurrentMinions;
            for (int i = 0; i < cap + 1; i++) m_Spawn.RaiseMinion(regular, Generation);
            Check(Reserved == cap && m_Enemy.PendingPlatformMinionCount == 1, "Full Colossal cap queues one penalty without dropping it");
            yield return Wait(() => m_Enemy.GetActiveEnemies().Count == cap, "All capped minions become ready");
            Vector3[] positions = m_Enemy.GetActiveEnemies().Select(u => u.transform.position).ToArray();
            Check(positions.Distinct().Count() == positions.Length, "Penalty minions receive separate arena spawn positions");
            m_Enemy.DespawnUnit(m_Enemy.GetActiveEnemies().First());
            Check(Reserved == cap && m_Enemy.PendingPlatformMinionCount == 0, "Freed slot consumes exactly one queued penalty");
            yield return Wait(() => m_Enemy.GetActiveEnemies().Count == cap, "Queued penalty finishes initialization");
            m_Enemy.ResetProgression(); m_Enemy.SetNewWave(wave, true);
            int priorityCap = wave.SpawnPolicy.MaxConcurrentPriorityMinions;
            for (int i = 0; i <= priorityCap; i++) m_Spawn.RaiseMinion(priority, Generation);
            Check(Reserved == priorityCap && m_Enemy.PendingPlatformMinionCount == 1, "Priority cap queues excess Goat/Bell penalty");
            int oldGeneration = Generation; m_Enemy.ResetProgression();
            for (int i = 0; i < 8; i++) yield return null;
            Check(Reserved == 0 && Pending.Count == 0 && m_Enemy.PendingPlatformMinionCount == 0 && m_Enemy.GetActiveEnemies().Count == 0,
                "Reset clears queued, reserved and delayed penalty spawns");
            m_Enemy.SetNewWave(wave, true); m_Spawn.RaiseMinion(regular, oldGeneration);
            Check(Reserved == 0, "Previous-run landing cannot leak a minion into a new run");
            float timeScale = Time.timeScale; Time.timeScale = 0f;
            m_Spawn.RaiseMinion(regular, Generation);
            Check(Reserved == 0 && m_Enemy.PendingPlatformMinionCount == 1, "Paused battle keeps penalty queued");
            Time.timeScale = timeScale;
            yield return Wait(() => m_Enemy.GetActiveEnemies().Count == 1, "Resume processes queued penalty once");
            m_Enemy.ResetProgression();
        }

        private IEnumerator WaveChecksInternal(string stageName, bool bosses, int expectedMinions)
        {
            m_Enemy.ResetProgression(); m_Platform.ResetProgression();
            StageConfig stage = StageAsset(stageName);
            Set(m_Stage, "m_UsedStageConfig", stage); Set(m_Stage, "m_CurrentWaveIndex", 0);
            Set(m_Stage, "<BattleWaveNumber>k__BackingField", 1);
            int clears = 0, minions = 0, bossCount = 0;
            UnityAction<EnemyWaveConfig> advance = wave => { clears++; Call(m_Stage, "HandleWaveSetCleared", wave); };
            m_Enemy.OnWaveSetCleared.AddListener(advance);
            Call(m_Stage, "StartCurrentWaveSet");
            for (int round = 0; round < stage.EnemyWaveConfigs.Length; round++)
            {
                float until = Time.realtimeSinceStartup + c_Timeout;
                while (clears <= round)
                {
                    if (Time.realtimeSinceStartup > until) throw new Exception("Wave timed out: " + stageName + " " + (round + 1));
                    m_Enemy.AddCurrentThreshold(1);
                    if (Pending.Count > 0) yield return Wait(() => Pending.Count == 0, "Wave batch becomes ready: " + stageName + " " + (round + 1));
                    foreach (Unit unit in m_Enemy.GetActiveEnemies().ToArray())
                    {
                        if (unit.Config is MinionUnitConfig) minions++; else bossCount++;
                        m_Enemy.DespawnUnit(unit);
                    }
                    if (!bosses) Check(m_Enemy.BossUnitExisten == null, "Classic remains boss-free");
                    yield return null;
                }
                Check(clears == round + 1, "Wave clears once: " + stageName + " " + (round + 1));
            }
            m_Enemy.OnWaveSetCleared.RemoveListener(advance);
            Check(minions == expectedMinions, stageName + " reduced minion total is " + expectedMinions);
            Check(bossCount == (bosses ? stage.EnemyWaveConfigs.Length : 0), stageName + " retains intended boss count");
            Check(m_Stage.CurrentWaveIndex == 0 && m_Stage.BattleWaveNumber == stage.EnemyWaveConfigs.Length + 1,
                stageName + " loops cleanly to wave one");
            m_Enemy.ResetProgression();
        }
    }
}
#endif
