using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class AlbumCardDetails : MonoBehaviour
    {
        [SerializeField] private DefaultCardItemView m_Face;
        [SerializeField] private TMP_Text m_Context, m_CardTitle, m_Rarity, m_Rank, m_Effects;
        [SerializeField] private TMP_Text m_Copies, m_Cost, m_UpgradeLabel, m_DeckLabel;
        [SerializeField] private Slider m_Progress;
        [SerializeField] private ScrollRect m_Scroll;
        [SerializeField] private Button m_Upgrade, m_DeckAction;
        private CardUnit m_Shown;

        internal void Display(CardUnit card, bool canManageSlot, string context)
        {
            bool changed = m_Shown != card;
            m_Shown = card;
            var config = card.CardConfig;
            var rarity = config.CollectibleField.RarityConfig;
            m_Face.Display(card);
            m_Context.text = context;
            m_CardTitle.text = config.BaseInfo.Name;
            m_Rarity.text = rarity.BaseInfo.Name;
            m_Rarity.color = rarity.Color;
            m_Rank.text = $"Permanent card  +{card.Upgrade}";
            m_Effects.text = $"<b>Learn</b>\n{config.SimpleDescription}\n\n<b>Battle Upgrade</b>\n{config.UpgradeDescription}";
            if (changed) m_Scroll.verticalNormalizedPosition = 1f;
            m_Copies.text = $"Copies owned    {card.Amount:N0}";
            m_Cost.text = card.IsMax ? "Maximum evolution reached" : $"Required for +{card.Upgrade + 1}    {card.UpgradeCost:N0}";
            m_Progress.maxValue = card.IsMax ? 1 : card.UpgradeCost;
            m_Progress.SetValueWithoutNotify(card.IsMax ? 1 : card.Amount);
            m_UpgradeLabel.text = card.IsMax ? "MAX +12" : $"Evolve to +{card.Upgrade + 1}";
            m_Upgrade.interactable = card.CanUpgrade;
            m_DeckLabel.text = card.IsAdded ? "Remove from Deck" : "Add to Deck";
            m_DeckAction.gameObject.SetActive(canManageSlot);
        }
    }
}
