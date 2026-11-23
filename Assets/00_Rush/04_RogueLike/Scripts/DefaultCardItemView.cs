using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public class DefaultCardItemView : UIView
    {
        [SerializeField] private Image m_CardIcon, m_RarityColor;
        [SerializeField] private Button m_SelectButton;
        [SerializeField] private TextMeshProUGUI m_Caption;
        [SerializeField] private TMP_Text m_Copies;
        [UnityEngine.Serialization.FormerlySerializedAs("m_Role")]
        [SerializeField] private TMP_Text m_Rank;
        private CardUnit m_Card;
        private PlatformAlbum m_Album;

        public void Setup(CardUnit card, PlatformAlbum album)
        {
            m_Album = album;
            DisplayInternal(card);
            m_SelectButton.onClick.RemoveListener(InspectInternal);
            m_SelectButton.onClick.AddListener(InspectInternal);
        }

        public void Display(CardUnit card) => DisplayInternal(card);

        private void DisplayInternal(CardUnit card)
        {
            m_Card = card;
            var config = card.CardConfig;
            m_Copies.text = $"Copies: {card.Amount:N0}";
            m_Rank.text = $"+{card.Upgrade}";
            m_Caption.text = config.BaseInfo.Name;
            m_CardIcon.sprite = config.CollectibleField.Icon;
            m_RarityColor.color = config.CollectibleField.RarityConfig.Color;
        }

        private void InspectInternal() => m_Album.InspectDefaultCard(m_Card);
    }
}

