using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class RLCardLockAds : MonoBehaviour
    {
        [SerializeField] private Button m_ButtonAds;
        [SerializeField] private Button m_ButtonDiamonds;
        [SerializeField] private TMP_Text m_Status;
        [SerializeField] private ItemConfig m_Diamond;
        private CurrenciesControl m_Wallet;
        private bool m_Paying;

        internal ItemConfig Diamond => m_Diamond;

        internal void Present(bool visible, bool paying, string message = null, bool busy = false)
        {
            m_Paying = paying || busy;
            gameObject.SetActive(visible);
            if (!visible) return;
            m_Status.text = message ?? (paying ? "Unlocking..." : "Unlock fourth card");
            RefreshButtonsInternal();
        }

        private void OnEnable()
        {
            m_Wallet = Player.Instance?.CurrencyControl;
            if (m_Wallet != null)
                m_Wallet.OnCurrencyChanged.AddListener(OnCurrencyChangedInternal);
            RefreshButtonsInternal();
        }

        private void OnDisable()
        {
            if (m_Wallet != null)
                m_Wallet.OnCurrencyChanged.RemoveListener(OnCurrencyChangedInternal);
            m_Wallet = null;
        }

        private void OnCurrencyChangedInternal(Currency currency)
        {
            if (currency.ItemConfig == m_Diamond) RefreshButtonsInternal();
        }

        private void RefreshButtonsInternal()
        {
            m_ButtonAds.interactable = !m_Paying;
            m_ButtonDiamonds.interactable = !m_Paying && m_Wallet != null && m_Diamond != null &&
                m_Wallet.GetCurrencyAmount(m_Diamond) >= RogueLikeCardPanel.FourthSlotPrice;
        }
    }
}
