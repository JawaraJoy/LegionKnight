using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegionKnight
{
    public class CompleteTab : UIView
    {
        [SerializeField] private Button m_ContinueButton;
        [SerializeField] private TextMeshProUGUI m_MetricLabel;
        [SerializeField] private TextMeshProUGUI m_AmountText;

        private void Awake()
        {
            m_ContinueButton.onClick.AddListener(OnContinueButtonPressed);
        }

        public void ShowComplete(long downloaded)
        {
            if (m_MetricLabel != null) m_MetricLabel.text = downloaded > 0 ? "DOWNLOADED" : "GAME CONTENT";
            if (m_AmountText != null) m_AmountText.text = downloaded > 0 ? DownloadContent.FormatAmount(downloaded) : "Up to date";
            ShowInternal();
        }

        private void OnContinueButtonPressed() => UnityService.Instance.GetDownloadContent().ContinueAfterSuccess();
    }
}
