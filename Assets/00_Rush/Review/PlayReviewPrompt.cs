using System;
using LegionKnight;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class PlayReviewPrompt : MonoBehaviour
    {
        [Serializable]
        private sealed class PromptField
        {
            [SerializeField] private GameObject m_Content;
            [SerializeField] private Button m_Yes;
            [SerializeField] private Button m_Later;
            [SerializeField] private Button m_Close;

            public GameObject Content => m_Content;
            public Button Yes => m_Yes;
            public Button Later => m_Later;
            public Button Close => m_Close;
        }

        private const int c_MinimumLevel = 3;
        private const int c_ReminderDelayDays = 7;
        private const string c_NextReminderKey = "Rush.PlayReviewPrompt.NextReminderUtc";
        private const string c_ReviewAcceptedKey = "Rush.PlayReviewPrompt.Accepted";
        private const string c_PlayStorePackage = "com.android.vending";
        private const string c_MarketUrl = "market://details?id=com.jawarajoy.AetherJump";
        private const string c_WebUrl = "https://play.google.com/store/apps/details?id=com.jawarajoy.AetherJump";
        private const string c_ViewAction = "android.intent.action.VIEW";

        [SerializeField] private LevelUpPanel m_LevelUpPanel;
        [SerializeField] private PromptField m_Prompt = new();
        private bool m_LevelUpShown;

        private bool HasAcceptedReview => PlayerPrefs.GetInt(c_ReviewAcceptedKey, 0) != 0;

        private bool IsReminderDue
        {
            get
            {
                string reminder = PlayerPrefs.GetString(c_NextReminderKey, string.Empty);
                return !long.TryParse(reminder, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out long nextReminder)
                    || DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= nextReminder;
            }
        }

        private void Awake()
        {
            if (m_Prompt.Yes != null) m_Prompt.Yes.onClick.AddListener(OpenStoreInternal);
            if (m_Prompt.Later != null) m_Prompt.Later.onClick.AddListener(PostponeInternal);
            if (m_Prompt.Close != null) m_Prompt.Close.onClick.AddListener(PostponeInternal);
            DismissInternal();
        }

        public void OnLevelUpShown() => m_LevelUpShown = true;
        public void OnLevelUpDismissed() => m_LevelUpShown = false;
        public void ContinueAfterLevelUp() => ContinueAfterLevelUpInternal();
        public void OpenStore() => OpenStoreInternal();
        public void Dismiss() => DismissInternal();

        private void ContinueAfterLevelUpInternal()
        {
            // Only the player's Continue action may open the invitation.
            bool wasShown = m_LevelUpShown && m_LevelUpPanel != null && m_LevelUpPanel.IsShown;
            m_LevelUpShown = false;
            if (!wasShown) return;

            var player = Player.Instance;
            int level = player != null ? player.GetPlayerLevel() : 0;
            m_LevelUpPanel.Hide();
            if (level >= c_MinimumLevel && !HasAcceptedReview && IsReminderDue && m_Prompt.Content != null)
            {
                m_Prompt.Content.transform.SetAsLastSibling();
                m_Prompt.Content.SetActive(true);
            }
        }

        private void PostponeInternal()
        {
            if (m_Prompt.Content == null || !m_Prompt.Content.activeInHierarchy) return;
            DismissInternal();
            long nextReminder = DateTimeOffset.UtcNow.AddDays(c_ReminderDelayDays).ToUnixTimeSeconds();
            PlayerPrefs.SetString(c_NextReminderKey,
                nextReminder.ToString(System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        private void DismissInternal()
        {
            if (m_Prompt.Content != null) m_Prompt.Content.SetActive(false);
        }

        private void OpenStoreInternal()
        {
            if (m_Prompt.Content == null || !m_Prompt.Content.activeInHierarchy) return;
            DismissInternal();
            // Persist the invitation choice before handing control to the store.
            PlayerPrefs.SetInt(c_ReviewAcceptedKey, 1);
            PlayerPrefs.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null)
                {
                    Application.OpenURL(c_WebUrl);
                    return;
                }
                activity.Call("runOnUiThread", new AndroidJavaRunnable(OpenAndroidStoreInternal));
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning("[Ask Review] Opening web listing after Android launch failed: " + exception.Message);
                Application.OpenURL(c_WebUrl);
            }
#else
            Application.OpenURL(c_WebUrl);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void OpenAndroidStoreInternal()
        {
            try
            {
                // Reacquire the Activity on this thread instead of retaining a disposed JNI wrapper.
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity == null) return;
                using var uri = new AndroidJavaClass("android.net.Uri");
                using var marketUri = uri.CallStatic<AndroidJavaObject>("parse", c_MarketUrl);
                using var marketIntent = new AndroidJavaObject("android.content.Intent", c_ViewAction, marketUri);
                using var storeIntent = marketIntent.Call<AndroidJavaObject>("setPackage", c_PlayStorePackage);
                try
                {
                    activity.Call("startActivity", storeIntent);
                }
                catch (AndroidJavaException)
                {
                    using var webUri = uri.CallStatic<AndroidJavaObject>("parse", c_WebUrl);
                    using var webIntent = new AndroidJavaObject("android.content.Intent", c_ViewAction, webUri);
                    activity.Call("startActivity", webIntent);
                }
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning("[Ask Review] Could not open the Play Store listing: " + exception.Message);
            }
        }
#endif

        private void OnDisable()
        {
            m_LevelUpShown = false;
            DismissInternal();
        }

        private void OnDestroy()
        {
            if (m_Prompt.Yes != null) m_Prompt.Yes.onClick.RemoveListener(OpenStoreInternal);
            if (m_Prompt.Later != null) m_Prompt.Later.onClick.RemoveListener(PostponeInternal);
            if (m_Prompt.Close != null) m_Prompt.Close.onClick.RemoveListener(PostponeInternal);
        }
    }
}
