using System;
using System.Collections;
using Rush.ContentDelivery;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Events;

namespace LegionKnight
{
    // Existing serialized event and label names are retained for the authored download panel.
    public partial class DownloadContent : MonoBehaviour
    {
        [SerializeField] private AssetLabelReference m_Label;
        [SerializeField] private UnityEvent OnInit;
        [SerializeField] private UnityEvent OnShowConfirmation;
        [SerializeField] private UnityEvent OnShowProgress;
        [SerializeField] private UnityEvent OnShowSuccess;
        [SerializeField] private UnityEvent OnContinueAfterSuccess;
        [SerializeField] private UnityEvent OnShowFail;
        [SerializeField] private UnityEvent<long> OnSizeFound;
        [SerializeField] private UnityEvent<float> OnProgress;
        [SerializeField] private UnityEvent<string> OnLog;
        private bool? m_UserDecision;
        private Coroutine m_Routine;
        private bool m_Running;
        private bool m_CanRetry;
        private bool m_CanContinue;
        private long m_ApprovedBytes;
        private ContentDownloadSession m_Session;
        public UnityEvent OnContinueAfterSuccessPublic => OnContinueAfterSuccess;
        private DownloadPanel Panel => CanvasManager.Instance.GetPanel<DownloadPanel>();
        private ConfirmationTab ConfirmTab => Panel.GetBinding<ConfirmationTab>();
        private LoadingProgressTab ProgressTab => Panel.GetBinding<LoadingProgressTab>();
        private CompleteTab CompleteTab => Panel.GetBinding<CompleteTab>();
        private FailTab FailTab => Panel.GetBinding<FailTab>();

        public void Init() => BeginInternal(false);
        public void Retry()
        {
            if (m_CanRetry) BeginInternal(true);
        }
        public void ContinueAfterSuccess()
        {
            if (!m_CanContinue) return;
            m_CanContinue = false;
            OnContinueAfterSuccessInvoke();
            CompleteTab.Hide();
            Panel.Hide();
        }
        public void Confirm() => m_UserDecision = true;
        public void Cancel() => m_UserDecision = false;

        private void BeginInternal(bool retry)
        {
            if (m_Running) return;
            m_Running = true;
            m_CanRetry = false;
            m_CanContinue = false;
            if (!retry) m_ApprovedBytes = 0;
            m_Session = new ContentDownloadSession();
            m_Routine = StartCoroutine(ProcessInternal(retry));
        }

        private IEnumerator ProcessInternal(bool retry)
        {
            try
            {
                HideAllTabsInternal();
                if (retry) ProgressTab.ShowChecking();
                OnInitInvoke();
                yield return m_Session.Initialize();
                if (!m_Session.Succeeded) { ShowFailInternal(m_Session.Error); yield break; }
                // Content catalogs are pinned to each compatible app build. The bootstrap has
                // already prepared this version; do not replace a catalog while its scene is loaded.
                yield return m_Session.Inspect(m_Label);
                if (!m_Session.Succeeded) { ShowFailInternal(m_Session.Error); yield break; }
                if (m_Session.RequiredBytes > 0)
                {
                    long required = m_Session.RequiredBytes;
                    OnSizeFoundInvoke(required);
                    if (required > m_ApprovedBytes)
                    {
                        ProgressTab.Hide();
                        m_UserDecision = null;
                        Panel.Show();
                        ConfirmTab.ConfirDownload(required);
                        OnShowConfirmationInvoke();
                        yield return new WaitUntil(() => m_UserDecision.HasValue);
                        if (m_UserDecision == false) { ShowFailInternal("Download canceled."); yield break; }
                        m_ApprovedBytes = required;
                    }
                    ConfirmTab.Hide();
                    Panel.Show();
                    ProgressTab.SetDownloadProgress(0, required, 0f);
                    ProgressTab.Show();
                    OnShowProgressInvoke();
                    yield return m_Session.Download(m_Label, UpdateProgressInternal);
                    ProgressTab.Hide();
                    if (!m_Session.Succeeded) { ShowFailInternal(m_Session.Error); yield break; }
                }
                // A download is validated by the cache-size check. Do not eagerly load every asset.
                HideAllTabsInternal();
                Panel.Show();
                m_CanContinue = true;
                CompleteTab.ShowComplete(m_Session.DownloadedBytes);
                OnShowSuccessInvoke();
            }
            finally { m_Running = false; m_Routine = null; }
        }

        private void UpdateProgressInternal(float value)
        {
            ProgressTab.SetDownloadProgress(m_Session.DownloadedBytes, m_Session.TotalBytes, value);
            OnProgressInvoke(value);
        }
        private void HideAllTabsInternal()
        {
            ConfirmTab.Hide(); ProgressTab.Hide(); CompleteTab.Hide(); FailTab.Hide();
        }
        private void ShowFailInternal(string message)
        {
            HideAllTabsInternal();
            m_CanRetry = true;
            Panel.Show();
            FailTab.ShowFailure(message);
            OnLogInvoke(message); OnShowFailInvoke();
        }
        private void OnDisable()
        {
            if (m_Routine != null) StopCoroutine(m_Routine);
            m_Routine = null;
            m_Running = false;
            m_CanRetry = false;
            m_CanContinue = false;
        }

        internal static string FormatAmount(long bytes)
        {
            if (bytes >= c_BytesPerMb) return FormattableString.Invariant($"{bytes / c_BytesPerMb:F1} MB");
            if (bytes >= c_BytesPerKb) return FormattableString.Invariant($"{bytes / c_BytesPerKb:F1} KB");
            return FormattableString.Invariant($"{bytes} B");
        }

        internal static string FormatTransfer(long downloaded, long total) => total >= c_BytesPerMb
            ? FormattableString.Invariant($"{downloaded / c_BytesPerMb:F1} / {total / c_BytesPerMb:F1} MB")
            : $"{FormatAmount(downloaded)} / {FormatAmount(total)}";

        private const double c_BytesPerMb = 1000000d;
        private const double c_BytesPerKb = 1000d;
        private void OnContinueAfterSuccessInvoke() => OnContinueAfterSuccess?.Invoke();
        private void OnInitInvoke() => OnInit?.Invoke();
        private void OnShowConfirmationInvoke() => OnShowConfirmation?.Invoke();
        private void OnShowProgressInvoke() => OnShowProgress?.Invoke();
        private void OnShowSuccessInvoke() => OnShowSuccess?.Invoke();
        private void OnShowFailInvoke() => OnShowFail?.Invoke();
        private void OnSizeFoundInvoke(long value) => OnSizeFound?.Invoke(value);
        private void OnProgressInvoke(float value) => OnProgress?.Invoke(value);
        private void OnLogInvoke(string value) => OnLog?.Invoke(value);
    }

    public partial class UnityService
    {
        [SerializeField] private DownloadContent m_DownloadContent;
        public DownloadContent GetDownloadContent() => m_DownloadContent;
    }
}
