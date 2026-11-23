using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegionKnight
{
    public class LoadingProgressTab : UIView
    {
        [SerializeField]
        private TextMeshProUGUI m_PercentageText;
        [SerializeField]
        private TextMeshProUGUI m_LogText;
        [SerializeField]
        private Slider m_ProgressBar;
        [SerializeField] private TextMeshProUGUI m_BytesText;
        private int m_LastPercent = -1;
        private long m_LastDownloaded = -1;
        private long m_LastTotal = -1;

        public void ShowChecking()
        {
            m_LastPercent = -1;
            m_LastDownloaded = m_LastTotal = -1;
            m_PercentageText.text = string.Empty;
            m_ProgressBar.SetValueWithoutNotify(0f);
            if (m_BytesText != null) m_BytesText.text = "Checking files…";
            ShowInternal();
        }

        public void SetDownloadProgress(long downloaded, long total, float progress)
        {
            SetProgressInternal(progress);
            if (m_BytesText == null || (m_LastDownloaded == downloaded && m_LastTotal == total)) return;
            m_LastDownloaded = downloaded;
            m_LastTotal = total;
            m_BytesText.text = DownloadContent.FormatTransfer(downloaded, total);
        }

        public void SetProgress(float progress) => SetProgressInternal(progress);

        private void SetProgressInternal(float progress)
        {
            progress = Mathf.Clamp01(progress);
            m_ProgressBar.SetValueWithoutNotify(progress);
            int percent = Mathf.FloorToInt(progress * 100f);
            if (m_LastPercent == percent) return;
            m_LastPercent = percent;
            m_PercentageText.text = $"{percent}%";
        }

        public void LogMessage(string message)
        {
            if (m_LogText != null) m_LogText.text = message;
        }
    }
}
