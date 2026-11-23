using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegionKnight
{
    public class FailTab : UIView
    {
        [SerializeField]
        private Button m_QuitButton;

        [SerializeField] private Button m_RetryButton;
        [SerializeField] private TextMeshProUGUI m_ReasonText;

        private void Awake()
        {
            m_QuitButton.onClick.AddListener(Quit);
            if (m_RetryButton != null) m_RetryButton.onClick.AddListener(Retry);
        }

        public void ShowFailure(string reason)
        {
            if (m_ReasonText != null) m_ReasonText.text = reason;
            ShowInternal();
        }

        private void Retry() => UnityService.Instance.GetDownloadContent().Retry();

        private void Quit()
        {
            Application.Quit();
            HideInternal();
        }
    }
}
