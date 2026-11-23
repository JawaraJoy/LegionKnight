#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace Rush.Tests
{
    public partial class MinionPlatformRuntimeValidation : MonoBehaviour
    {
        private const float c_Timeout = 20f;
        private readonly List<string> m_Checks = new();
        private readonly List<string> m_Errors = new();
        private MinionSpawnRuntimeValidation m_Context;
        private MinionSpawnHandlerProbe m_Enemy;
        private PlatformHandler m_Platform;
        private StageManager m_Stage;
        private MinionPlatformScheduleConfig m_Schedule;
        private MinionPlatformSpawnTicket m_Spawn;
        private MinionPlatformEncounterTicket m_Encounter;
        private PlatformConfig m_Basic;
        private GameObject m_Probe;
        private Rigidbody2D m_ProbeBody;
        private TouchDownCheck m_Checker;
        private readonly List<UnityEngine.Object> m_Owned = new();
        public string Result { get; private set; } = "Not run";
        public string[] PassedChecks => m_Checks.ToArray();
        public string[] Errors => m_Errors.ToArray();
        private int Generation => (int)Read(m_Enemy, "m_SpawnGeneration");
        private int Reserved => ((HashSet<Unit>)Read(m_Enemy, "m_ReservedEnemies")).Count;
        private Dictionary<Unit, Coroutine> Pending => (Dictionary<Unit, Coroutine>)Read(m_Enemy, "m_PendingSpawns");
        private Dictionary<Unit, EnemyUnitConfig> Units => (Dictionary<Unit, EnemyUnitConfig>)Read(m_Enemy, "m_UnitConfigs");

        public void Run() { if (Result != "Running") StartCoroutine(RunInternal()); }
        private IEnumerator RunInternal()
        {
            Result = "Running"; Application.logMessageReceived += HandleLog;
            var stack = new Stack<IEnumerator>(); stack.Push(ChecksInternal());
            while (stack.Count > 0)
            {
                object yielded = null;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    yielded = stack.Peek().Current;
                    if (yielded is IEnumerator nested) { stack.Push(nested); continue; }
                    if (m_Context != null) Call(m_Context, "ConfigureSkillsInternal");
                }
                catch (Exception error) { Result = "FAILED: " + error; break; }
                yield return yielded;
            }
            if (Result == "Running") Result = m_Errors.Count == 0 ? "PASS" : "FAILED: runtime errors";
            Application.logMessageReceived -= HandleLog;
            Debug.Log("Minion platform validation: " + Result + " (" + m_Checks.Count + " checks)");
        }

        private IEnumerator ChecksInternal()
        {
            SetupInternal();
            yield return LandingChecksInternal();
            ScheduleChecksInternal();
            yield return CapacityChecksInternal();
            yield return WaveChecksInternal("Stage_Classic", false, 80);
            yield return WaveChecksInternal("Stage_Colossal", true, 96);
            PreparePreviewInternal();
        }

        private void SetupInternal()
        {
            m_Context = gameObject.AddComponent<MinionSpawnRuntimeValidation>();
            Call(m_Context, "SetupInternal");
            m_Enemy = (MinionSpawnHandlerProbe)Read(m_Context, "m_Handler");
            m_Stage = RushGameManager.Instance.StageManager;
            var playerObject = (GameObject)Call(m_Context, "MakeInternal", "Fixture player", false);
            var player = playerObject.AddComponent<RushPlayer>();
            Call(m_Context, "SetSingletonInternal", typeof(RushPlayer), player);
            m_Spawn = ScriptableObject.CreateInstance<MinionPlatformSpawnTicket>();
            m_Encounter = ScriptableObject.CreateInstance<MinionPlatformEncounterTicket>();
            m_Schedule = Instantiate(AssetDatabase.LoadAssetAtPath<MinionPlatformScheduleConfig>(
                "Assets/00_Rush/01_Unit/03_Platform/MinionPlatforms/Configuration/MinionPlatformSchedule.asset"));
            m_Owned.AddRange(new UnityEngine.Object[] { m_Spawn, m_Encounter, m_Schedule });
            Set(m_Schedule, "m_SpawnTicket", m_Spawn); Set(m_Schedule, "m_EncounterTicket", m_Encounter);
            m_Enemy.enabled = false;
            Set(m_Enemy, "m_MinionPlatformSpawnTicket", m_Spawn);
            Set(m_Enemy, "m_MinionPlatformEncounterTicket", m_Encounter);
            m_Enemy.enabled = true;
            var go = new GameObject("Actual platform pools"); go.SetActive(false);
            m_Platform = go.AddComponent<PlatformHandler>(); Events(m_Platform);
            var touchdown = new TouchDownCheckField(); Events(touchdown);
            Set(m_Platform, "m_TouchDownCheckField", touchdown);
            var config = AssetDatabase.LoadAssetAtPath<PlatformHandlerConfig>("Assets/00_Rush/02_Stage/Config/PlatformHandleConfig/PH_Demo.asset");
            Set(m_Platform, "m_Config", config);
            Set(m_Platform, "m_MinGlobalSpeedRate", config.MinGlobalSpeedRate);
            Set(m_Platform, "m_MaxGlobalSpeedRate", config.MaxGlobalSpeedRate);
            Set(m_Platform, "m_GlobalPerfectTouchRange", config.GlobalPerfectTouchRange);
            Set(m_Stage, "m_PlatformHandler", m_Platform);
            m_Platform.ConfigureMinionPlatforms(m_Schedule); go.SetActive(true);
            Call(m_Platform, "PrewarmMinionPlatformsInternal", new object[] { null });
            m_Basic = AssetDatabase.LoadAssetAtPath<PlatformConfig>("Assets/00_Rush/01_Unit/03_Platform/Configuration/Platform_Basic.asset");
            Call(m_Platform, "PreWarm", m_Basic, null);
            Set(m_Platform, "m_PreparedPlatformConfigs", new List<PlatformConfig> { m_Basic });
            Set(m_Platform, "m_WaitingListPlatformConfigs", new List<PlatformConfig> { m_Basic });
            m_Probe = new GameObject("Physics landing probe"); m_Probe.SetActive(false);
            m_Probe.layer = LayerMask.NameToLayer("PlayerTouchDown");
            m_ProbeBody = m_Probe.AddComponent<Rigidbody2D>(); m_ProbeBody.gravityScale = 0f;
            var collider = m_Probe.AddComponent<BoxCollider2D>(); collider.size = new Vector2(.16f, .16f); collider.isTrigger = true;
            m_Checker = m_Probe.AddComponent<TouchDownCheck>();
            var localTouch = new TouchDownCheckField(); Events(localTouch); Set(m_Checker, "m_TouchDown", localTouch);
            Camera.main.orthographic = true; Camera.main.orthographicSize = 7f; Camera.main.backgroundColor = new Color(.1f, .13f, .18f);
        }

        public void Cleanup()
        {
            StopAllCoroutines();
            if (m_Probe != null) DestroyImmediate(m_Probe);
            if (m_Platform != null) { m_Platform.ResetProgression(); DestroyImmediate(m_Platform.gameObject); }
            if (m_Context != null) { Call(m_Context, "CleanupInternal"); DestroyImmediate(m_Context); }
            foreach (var item in m_Owned) if (item != null) DestroyImmediate(item);
            m_Owned.Clear();
        }

        private IEnumerator Wait(Func<bool> condition, string message)
        {
            float until = Time.realtimeSinceStartup + c_Timeout;
            while (!condition()) { if (Time.realtimeSinceStartup > until) throw new Exception("Timeout: " + message); yield return null; }
            Check(true, message);
        }
        private void Check(bool value, string message) { if (!value) throw new Exception(message); m_Checks.Add(message); }
        private FieldInfo Field(object target, string name)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            { var f = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); if (f != null) return f; }
            throw new MissingFieldException(name);
        }
        private object Read(object target, string name) => Field(target, name).GetValue(target);
        private void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
        private object Call(object target, string name, params object[] args)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            { var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly); if (method != null) return method.Invoke(target, args); }
            throw new MissingMethodException(name);
        }
        private void Events(object target)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (typeof(UnityEventBase).IsAssignableFrom(field.FieldType)) field.SetValue(target, Activator.CreateInstance(field.FieldType));
        }
        private void HandleLog(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) m_Errors.Add(message); }
    }
}
#endif
