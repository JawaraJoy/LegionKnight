using LegionKnight;
using TMPro;
using UnityEngine;

namespace Rush
{
    public sealed class AlbumCardCaption : MonoBehaviour
    {
        [SerializeField] private CardSelectView m_Card;
        [SerializeField] private TMP_Text m_Copies;
        [SerializeField] private TextMeshProUGUI m_Caption;

        [SerializeField] private GameObject m_SelectedTick;

        [SerializeField] private UnityEngine.UI.Button m_Pick;
        private PlatformAlbum m_Album;
        private CardUnit m_Unit;

        private void Awake() => m_Pick.onClick.AddListener(PickInternal);
        private void PickInternal() => m_Album.SelectForDetails(m_Unit);

        public void SetSelected(CardConfig card)
        {
            if (m_SelectedTick != null) m_SelectedTick.SetActive(card != null && m_Card.CardConfig == card);
        }

        public void Display(CardUnit unit, PlatformAlbum album)
        {
            m_Album = album;
            m_Unit = unit;
            m_Caption.text = unit.CardConfig.BaseInfo.Name;
            m_Copies.text = $"Copies: {unit.Amount:N0}";
        }
    }
}
