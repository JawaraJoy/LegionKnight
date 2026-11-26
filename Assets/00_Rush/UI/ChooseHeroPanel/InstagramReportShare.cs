using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine.Scripting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    // Keep the legacy type and serialized fields so existing report prefabs retain their references.
    public abstract class InstagramReportShare : MonoBehaviour
    {
        [SerializeField] private GameObject m_Dialog;
        [SerializeField] private Button m_Open, m_Story, m_Post, m_Close;
        [SerializeField] private RawImage m_Preview;
        [SerializeField] private TMP_Text m_Status;
        private Texture2D m_Image;
        private string m_File;

        private bool m_Sending;
        private int m_Visit;
        protected virtual string RewardAccount => null;
        protected virtual void HandleLaunch(string account) { }
        protected virtual void HandleFailure(string outcome) { }

        public Button OpenButton => m_Open;
        public void Share() => ShareInternal();

        protected virtual void Awake()
        {
            m_Story.onClick.AddListener(ShareInternal);
            m_Post.gameObject.SetActive(false);
            m_Close.onClick.AddListener(CloseInternal);
            RefreshShareButtonInternal();
        }

        protected void ShowInternal(Func<Texture2D> capture)
        {
            if (m_Dialog.activeSelf) return;
            m_Dialog.SetActive(true);
            try
            {
                m_Image = capture();
                if (m_Image == null) throw new InvalidOperationException("Flexing Card capture returned no image.");
                m_Preview.texture = m_Image;
                m_Status.text = m_Sending ? "Finish or cancel the current share to continue."
                    : "Share your Flexing Card with any compatible app.";
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                m_Status.text = "Could not create your Flexing Card. Close and try again.";
            }
            RefreshShareButtonInternal();
        }

        protected virtual void OnDisable() => CloseInternal();

        protected virtual void OnDestroy()
        {
            m_Story.onClick.RemoveListener(ShareInternal);
            m_Close.onClick.RemoveListener(CloseInternal);
        }

        protected void CloseInternal()
        {
            m_Visit++;
            m_Dialog.SetActive(false);
            m_Preview.texture = null;
            if (m_Image != null)
            {
                if (Application.isPlaying) Destroy(m_Image);
                else DestroyImmediate(m_Image);
            }
            m_Image = null;
            m_File = null;
            RefreshShareButtonInternal();
        }

        private void RefreshShareButtonInternal()
        {
            m_Story.interactable = m_Image != null && !m_Sending && m_Dialog.activeSelf;
            m_Post.interactable = false;
        }

        private async void ShareInternal()
        {
            if (m_Image == null || m_Sending || !m_Dialog.activeInHierarchy) return;
            m_Sending = true;
            RefreshShareButtonInternal();
            m_Status.text = "Choose an app to share your Flexing Card.";
            int visit = m_Visit;
            string account = RewardAccount;
            string outcome;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.aetherjump.share.BattleReportInstagram");
                if (m_File == null || !File.Exists(m_File))
                {
                    string path = bridge.CallStatic<string>("newReportPath", activity);
                    byte[] image = m_Image.EncodeToPNG();
                    if (image == null || image.Length == 0)
                        throw new InvalidOperationException("Flexing Card PNG is empty.");
                    File.WriteAllBytes(path, image);
                    m_File = path;
                }
                var callback = new LaunchCallback();
                bridge.CallStatic("share", activity, m_File, account ?? string.Empty, callback);
                outcome = await callback.Completion.Task;
#else
                await Task.CompletedTask;
                outcome = "editor";
#endif
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Flexing Card] " + error.Message);
                outcome = "failed";
            }
            finally { m_Sending = false; }
            if (this == null) return;
            RefreshShareButtonInternal();
            // A successful handoff still counts if the preview closed while the Sharesheet was open.
            if (outcome == "opened") HandleLaunch(account);
            if (visit != m_Visit)
            {
                if (m_Dialog.activeSelf && m_Image != null)
                    m_Status.text = "Share your Flexing Card with any compatible app.";
                return;
            }
            switch (outcome)
            {
                case "opened":
                    m_Status.text = "Finish sharing your Flexing Card in the selected app.";
                    break;
                case "cancelled": m_Status.text = "Sharing cancelled."; HandleFailure(outcome); break;
                case "editor": m_Status.text = "Open the Android game to share your Flexing Card."; HandleFailure(outcome); break;
                case "missing": m_Status.text = "No compatible app is available to share this image."; HandleFailure(outcome); break;
                default: m_Status.text = "Could not share your Flexing Card. Please try again."; HandleFailure(outcome); break;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        [Preserve]
        private sealed class LaunchCallback : AndroidJavaProxy
        {
            internal readonly TaskCompletionSource<string> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            internal LaunchCallback() : base("com.aetherjump.share.BattleReportInstagram$Callback") { }
            [Preserve] public void complete(string outcome) => Completion.TrySetResult(outcome);
        }
#endif
    }
}
