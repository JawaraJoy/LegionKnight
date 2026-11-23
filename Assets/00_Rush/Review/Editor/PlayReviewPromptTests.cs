#if UNITY_EDITOR
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using LegionKnight;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Rush.Tests
{
    public sealed class PlayReviewPromptTests
    {
        private const string c_PrefabPath = "Assets/00_Rush/UI/CanvasManager (singleton).prefab";
        private const string c_ReminderKey = "Rush.PlayReviewPrompt.NextReminderUtc";
        private const string c_AcceptedKey = "Rush.PlayReviewPrompt.Accepted";
        private const BindingFlags c_PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_Root;
        private PlayReviewPrompt m_Prompt;
        private bool m_HadReminder;
        private bool m_HadAccepted;
        private string m_PreviousReminder;
        private int m_PreviousAccepted;

        [SetUp]
        public void Before()
        {
            m_HadReminder = PlayerPrefs.HasKey(c_ReminderKey);
            m_PreviousReminder = PlayerPrefs.GetString(c_ReminderKey, string.Empty);
            m_HadAccepted = PlayerPrefs.HasKey(c_AcceptedKey);
            m_PreviousAccepted = PlayerPrefs.GetInt(c_AcceptedKey, 0);
            // Load the asset only: no instances, Awake, gameplay callbacks or store launch.
            m_Root = AssetDatabase.LoadAssetAtPath<GameObject>(c_PrefabPath);
            Assert.That(m_Root, Is.Not.Null, "The released Canvas prefab must exist.");
            var prompts = m_Root.GetComponentsInChildren<PlayReviewPrompt>(true);
            Assert.That(prompts.Length, Is.EqualTo(1));
            m_Prompt = prompts[0];
        }

        [TearDown]
        public void After()
        {
            if (m_HadReminder) PlayerPrefs.SetString(c_ReminderKey, m_PreviousReminder);
            else PlayerPrefs.DeleteKey(c_ReminderKey);
            if (m_HadAccepted) PlayerPrefs.SetInt(c_AcceptedKey, m_PreviousAccepted);
            else PlayerPrefs.DeleteKey(c_AcceptedKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void ReleasedPrefabHasAllReviewReferencesAndThreeDistinctButtons()
        {
            using var serialized = new SerializedObject(m_Prompt);
            Assert.That(serialized.FindProperty("m_LevelUpPanel").objectReferenceValue, Is.TypeOf<LevelUpPanel>());
            var field = serialized.FindProperty("m_Prompt");
            Assert.That(field.FindPropertyRelative("m_Content").objectReferenceValue, Is.TypeOf<GameObject>());
            var buttons = new[] { "m_Yes", "m_Later", "m_Close" }
                .Select(name => field.FindPropertyRelative(name).objectReferenceValue as Button).ToArray();
            Assert.That(buttons.All(button => button != null && button.interactable), Is.True);
            Assert.That(buttons.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void ReviewPanelStartsHiddenInTheReleasedPrefab()
        {
            using var serialized = new SerializedObject(m_Prompt);
            var content = serialized.FindProperty("m_Prompt").FindPropertyRelative("m_Content").objectReferenceValue as GameObject;
            Assert.That(content, Is.Not.Null);
            Assert.That(content.activeSelf, Is.False);
        }

        [Test]
        public void ExactlyOneContinueButtonCallsTheReviewCoordinator()
        {
            var buttons = m_Root.GetComponentsInChildren<Button>(true)
                .Where(button => PersistentCount(button.onClick, m_Prompt, "ContinueAfterLevelUp") > 0).ToArray();
            Assert.That(buttons.Length, Is.EqualTo(1));
            Assert.That(PersistentCount(buttons[0].onClick, m_Prompt, "ContinueAfterLevelUp"), Is.EqualTo(1));
            Assert.That(buttons[0].interactable, Is.True);
        }

        [TestCase("OnShow", "OnLevelUpShown")]
        [TestCase("OnHide", "OnLevelUpDismissed")]
        public void LevelUpLifecycleEventsNotifyTheReviewCoordinator(string eventName, string methodName)
        {
            using var serialized = new SerializedObject(m_Prompt);
            var panel = serialized.FindProperty("m_LevelUpPanel").objectReferenceValue as LevelUpPanel;
            Assert.That(panel, Is.Not.Null);
            var eventProperty = typeof(LevelUpPanel).GetProperty(eventName, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(eventProperty, Is.Not.Null);
            var panelEvent = eventProperty.GetValue(panel) as UnityEventBase;
            Assert.That(panelEvent, Is.Not.Null);
            Assert.That(PersistentCount(panelEvent, m_Prompt, methodName), Is.EqualTo(1));
        }

        [Test]
        public void AnAbsentReminderAllowsAnInvitation()
        {
            PlayerPrefs.DeleteKey(c_ReminderKey);
            Assert.That(ReadBoolInternal("IsReminderDue"), Is.True);
        }

        [Test]
        public void AStoredMalformedReminderDoesNotSuppressInvitationsForever()
        {
            PlayerPrefs.SetString(c_ReminderKey, "not-a-timestamp");
            Assert.That(ReadBoolInternal("IsReminderDue"), Is.True);
        }

        [Test]
        public void ASevenDayPostponementDoesNotAllowAnEarlyReminder()
        {
            SetReminderInternal(DateTimeOffset.UtcNow.AddDays(7));
            Assert.That(ReadBoolInternal("IsReminderDue"), Is.False);
        }

        [Test]
        public void AnExpiredPostponementAllowsTheNextEligibleInvitation()
        {
            SetReminderInternal(DateTimeOffset.UtcNow.AddDays(-1));
            Assert.That(ReadBoolInternal("IsReminderDue"), Is.True);
        }

        [Test]
        public void AnAbsentInvitationChoiceDoesNotMarkItAccepted()
        {
            PlayerPrefs.DeleteKey(c_AcceptedKey);
            Assert.That(ReadBoolInternal("HasAcceptedReview"), Is.False);
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        public void AcceptanceReadsTheInvitationChoiceWithoutLaunchingTheStore(int choice, bool expected)
        {
            PlayerPrefs.SetInt(c_AcceptedKey, choice);
            Assert.That(ReadBoolInternal("HasAcceptedReview"), Is.EqualTo(expected));
        }

        private bool ReadBoolInternal(string propertyName)
        {
            var property = typeof(PlayReviewPrompt).GetProperty(propertyName, c_PrivateInstance);
            Assert.That(property, Is.Not.Null);
            return (bool)property.GetValue(m_Prompt);
        }

        private void SetReminderInternal(DateTimeOffset instant)
        {
            PlayerPrefs.SetString(c_ReminderKey, instant.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        }

        private static int PersistentCount(UnityEventBase signal, UnityEngine.Object target, string methodName)
        {
            return Enumerable.Range(0, signal.GetPersistentEventCount()).Count(index =>
                signal.GetPersistentTarget(index) == target && signal.GetPersistentMethodName(index) == methodName &&
                signal.GetPersistentListenerState(index) != UnityEventCallState.Off);
        }
    }
}
#endif

