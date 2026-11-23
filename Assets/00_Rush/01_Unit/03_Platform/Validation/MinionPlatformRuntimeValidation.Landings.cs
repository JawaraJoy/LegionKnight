#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rush.Tests
{
    public partial class MinionPlatformRuntimeValidation
    {
        private StageConfig StageAsset(string name) => AssetDatabase.LoadAssetAtPath<StageConfig>(
            "Assets/00_Rush/02_Stage/Config/Stage/" + name + ".asset");
        private MinionUnitConfig[] ActiveVariants => new[] { StageAsset("Stage_Classic"), StageAsset("Stage_Colossal") }
            .SelectMany(s => s.EnemyWaveConfigs).SelectMany(w => w.MinionWaveFields).SelectMany(b => b.MinionConfigs).Distinct().ToArray();

        private void StartEncounterInternal(MinionUnitConfig minion)
        {
            m_Enemy.ResetProgression();
            EnemyWaveConfig wave = new[] { StageAsset("Stage_Classic"), StageAsset("Stage_Colossal") }
                .SelectMany(s => s.EnemyWaveConfigs).First(w => w.MinionWaveFields.Any(b => b.MinionConfigs.Contains(minion)));
            m_Enemy.SetNewWave(wave, false);
            Call(m_Enemy, "SetWaveStateInternal", WaveState.Minion);
        }

        private Platform2D BeginPlatformInternal(PlatformConfig config, MinionUnitConfig minion)
        {
            Call(m_Platform, "CancelPendingSpawnInternal");
            m_Platform.Pause();
            var platform = (Platform2D)Call(m_Platform, "GetFromPool", config);
            if (platform == null) throw new Exception("Pool exhausted: " + config.name);
            platform.ConfigureMinionLanding(minion, Generation);
            platform.StartMove(m_Platform.LastContactPoint);
            platform.SetIsPaused(true);
            return platform;
        }

        private IEnumerator LandInternal(Platform2D platform, bool perfect)
        {
            m_Probe.SetActive(false); m_Checker.ResetTouchDown();
            yield return new WaitForFixedUpdate();
            Physics2D.SyncTransforms();
            Collider2D collider = platform.GetComponent<Collider2D>();
            float offset = perfect ? 0f : platform.PlatformConfig.PerfectTouchRange +
                m_Checker.PerfectTouchRange + m_Platform.GlobalPerfectTouchRange + .4f;
            m_Probe.transform.position = new Vector3(platform.TouchDownSpot.position.x + offset, collider.bounds.max.y + .8f, 0f);
            Vector2 startPosition = m_Probe.transform.position;
            m_ProbeBody.position = startPosition;
            m_ProbeBody.linearVelocity = Vector2.down * 3f;
            Camera.main.transform.position = new Vector3(0f, platform.transform.position.y, -10f);
            m_Probe.SetActive(true); m_ProbeBody.position = startPosition; m_ProbeBody.linearVelocity = Vector2.down * 3f; Physics2D.SyncTransforms();
            yield return Wait(() => platform.HasResolvedLanding, "Physics landing: " + platform.PlatformConfig.name + (perfect ? " Perfect" : " non-Perfect"));
            m_Probe.SetActive(false);
            Check(m_Checker.TouchDown.IsStayPerfect == perfect, "Landing classification follows actual Perfect window");
        }

        private IEnumerator LandingChecksInternal()
        {
            foreach (MinionPlatformEntryField entry in m_Schedule.Entries)
            {
                MinionUnitConfig minion = ActiveVariants.First(v => m_Schedule.PlatformFor(v) == entry.Platform);
                StartEncounterInternal(minion);
                Platform2D perfect = BeginPlatformInternal(entry.Platform, minion);
                yield return LandInternal(perfect, true);
                Check(Reserved == 0 && m_Enemy.PendingPlatformMinionCount == 0, "Perfect spawns zero: " + entry.Platform.name);
                Platform2D ordinary = BeginPlatformInternal(entry.Platform, minion);
                yield return LandInternal(ordinary, false);
                Check(Reserved == 1, "Non-Perfect reserves exactly one: " + minion.name);
                ordinary.ResolveLanding(false); ordinary.ResolveLanding(true);
                Check(Reserved == 1, "Duplicate landing cannot spawn twice: " + minion.name);
                yield return Wait(() => m_Enemy.GetActiveEnemies().Count == 1, "Minion completes inactive initialization: " + minion.name);
                Unit unit = m_Enemy.GetActiveEnemies().Single();
                Check(unit.Config == minion && unit.HasBind(out Damageable health) && health.IsAlive && health.Health == health.MaxHealth,
                    "Exact wave variant spawns with initialized full health: " + minion.name);
                Check(ordinary.TryGetComponent(out NormalPlatformThrusterView flight) && !flight.IsThrustActive,
                    "Minion platform thrusters remain off while standing");
                ReturnTestPlatformInternal(ordinary);
                var pools = (Dictionary<string, Queue<Platform2D>>)Read(m_Platform, "m_Pools");
                Queue<Platform2D> pool = pools[entry.Platform.BaseInfo.Id];
                while (pool.Peek() != ordinary) pool.Enqueue(pool.Dequeue());
                int count = Reserved;
                Platform2D reused = BeginPlatformInternal(entry.Platform, minion);
                Check(reused == ordinary && !reused.HasResolvedLanding, "Same pooled platform resets landing latch");
                reused.ResolveLanding(false);
                Check(Reserved == count + 1, "Reused platform can spawn exactly one new minion");
                ReturnTestPlatformInternal(reused);
            }
            m_Enemy.ResetProgression();
            Platform2D normal = BeginPlatformInternal(m_Basic, null);
            yield return LandInternal(normal, false);
            Check(Reserved == 0, "Normal platform non-Perfect never spawns a minion");
            foreach (MinionUnitConfig variant in ActiveVariants)
            {
                StartEncounterInternal(variant);
                PlatformConfig config = m_Schedule.PlatformFor(variant);
                Check(config != null, "Active minion variant has platform mapping: " + variant.name);
                var platform = BeginPlatformInternal(config, variant);
                platform.ResolveLanding(false);
                yield return Wait(() => m_Enemy.GetActiveEnemies().Count == 1, "Active variant initializes: " + variant.name);
                Check(m_Enemy.GetActiveEnemies().Single().Config == variant, "Spawn keeps exact variant stats: " + variant.name);
                ReturnTestPlatformInternal(platform);
            }
            m_Enemy.ResetProgression();
            m_Platform.ResetProgression();
            Set(m_Platform, "m_WaitingListPlatformConfigs", new List<PlatformConfig> { m_Basic });
        }

        private void ReturnTestPlatformInternal(Platform2D platform)
        {
            var stack = (Queue<Platform2D>)Read(m_Platform, "m_StackedPlatforms");
            var keep = stack.Where(p => p != platform).ToArray();
            stack.Clear(); foreach (var item in keep) stack.Enqueue(item);
            m_Platform.ReturnToPool(platform);
            var sprite = platform.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.sprite == platform.PlatformConfig.CollectibleField.SplashImage);
            Check(Vector3.Distance(sprite.transform.lossyScale, platform.transform.lossyScale) < .001f, "Pool return restores squash/stretch scale: " + platform.PlatformConfig.name);
        }

        private void PreparePreviewInternal()
        {
            m_Enemy.ResetProgression(); m_Platform.ResetProgression();
            Set(m_Platform, "m_WaitingListPlatformConfigs", new List<PlatformConfig>());
            m_Platform.SetLastContactPoint(Vector2.zero);
            PlatformConfig[] sequence = { m_Basic, m_Schedule.Entries[6].Platform, m_Schedule.Entries[4].Platform, m_Schedule.Entries[1].Platform, m_Basic };
            foreach (var config in sequence)
            {
                var p = BeginPlatformInternal(config, null); p.OnReachDestinationInvoke();
            }
            Call(m_Platform, "CancelPendingSpawnInternal");
            m_Platform.Pause();
            Camera.main.transform.position = new Vector3(0f, 4.1f, -10f);
            Camera.main.orthographicSize = 6.6f;
        }
    }
}
#endif
