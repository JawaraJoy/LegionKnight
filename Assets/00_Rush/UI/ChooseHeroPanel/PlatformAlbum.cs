using System.Collections.Generic;
using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public sealed class PlatformAlbum : MonoBehaviour
    {
        [SerializeField] private GameObject m_Collection, m_HeroDeck, m_Cover, m_Custom;
        [SerializeField] private TextMeshProUGUI m_Title, m_HeroName, m_DeckCount, m_SlotCount, m_Destination;
        [SerializeField] private Image m_Portrait;
        [SerializeField] private CardSelectTabView m_Tab;
        [SerializeField] private AudioSource m_CollectionOpenSound, m_CardDetailSound;
        [SerializeField] private ScrollRect m_CollectionScroll;
        [SerializeField] private RarityConfig[] m_Rarities;
        [SerializeField] private Button[] m_FilterButtons;
        [SerializeField] private PlatformAlbumGrid m_CollectionGrid;
        [SerializeField] private GameObject m_CollectionClose;
        [SerializeField] private CanvasGroup m_CardListInput;
        [SerializeField] private RectTransform m_CompactViewport;
        [SerializeField, Range(0f, 1f)] private float m_ExpandedBottom = .015f;
        [SerializeField] private GameObject m_BrowseButton;
        [SerializeField] private AlbumCardDetails m_Details;
        [SerializeField] private CardUpgradeView m_Upgrade;
        [SerializeField] private GameObject m_SelectionFooter;
        [SerializeField] private TMP_Text m_SelectionName;
        private const int c_BrowseSlot = -2;
        private CardDeck m_Deck;
        private HeroesCollection m_Heroes;
        private CardUnit m_Selected;
        private int m_Filter, m_Slot = -1;
        private bool m_CardsChanged, m_WasEquipped;
        public CardUnit Selected => m_Selected;

        private void OnEnable()
        {
            m_Deck = Player.Instance.PlayerCardDeck;
            m_Heroes = Player.Instance.HeroesCollection;
            m_Heroes.OnCharacterUsed.AddListener(RefreshHeroInternal);
            m_Deck.OnSelectedCard.AddListener(OnCardSelectedInternal);
            m_Deck.OnCardAdded.AddListener(OnStockChangedInternal);
            m_Deck.OnUsedCardsChanged.AddListener(OnSlotsChangedInternal);
            m_CollectionGrid.CardsChanged += OnCardsChangedInternal;
            m_Tab.CardDetailView.OnShow.AddListener(RefreshCollectionLayoutInternal);
            m_Tab.CardDetailView.OnHide.AddListener(RefreshCollectionLayoutInternal);
            RefreshHeroInternal(m_Heroes.UsedHero);
        }

        private void OnDisable()
        {
            m_Tab.CardDetailView.OnShow.RemoveListener(RefreshCollectionLayoutInternal);
            m_Tab.CardDetailView.OnHide.RemoveListener(RefreshCollectionLayoutInternal);
            m_CollectionGrid.CardsChanged -= OnCardsChangedInternal;
            if (m_Deck != null)
            {
                m_Deck.OnSelectedCard.RemoveListener(OnCardSelectedInternal);
                m_Deck.OnUsedCardsChanged.RemoveListener(OnSlotsChangedInternal);
                m_Deck.OnCardAdded.RemoveListener(OnStockChangedInternal);
            }
            if (m_Heroes != null) m_Heroes.OnCharacterUsed.RemoveListener(RefreshHeroInternal);
            if (m_Selected != null && !m_Selected.IsAdded) m_Selected.AssignSlot(-1);
            m_Selected = null;
            m_Slot = -1;
        }

        private void OnCardsChangedInternal() => m_CardsChanged = true;
        private void LateUpdate()
        {
            if (m_Slot == -1 || !m_CardsChanged) return;
            m_CardsChanged = false;
            FilterInternal(m_Filter, false);
        }

        public void SelectForDetails(CardUnit card)
        {
            if (card == null || !card.IsOwned || m_Slot == -1) return;
            SetSelectionInternal(card);
            m_SelectionName.text = card.CardConfig.BaseInfo.Name;
            RefreshCollectionLayoutInternal();
        }

        public void InspectSelection()
        {
            if (m_Selected != null) m_Deck.SelectStandbyCardConfig(m_Selected.CardConfig);
        }

        public void InspectDefaultCard(CardUnit card)
        {
            if (card == null) return;
            m_Selected = card;
            m_Tab.CardDetailView.ShowReadOnly(card);
            RenderDetailsInternal();
        }

        public void CloseDetails()
        {
            if (m_Slot >= 0 && m_Selected?.IsAdded == true) ShowDeckInternal();
            else m_Tab.CardDetailView.Hide();
        }

        public void PreviewUpgrade()
        {
            if (m_Selected?.CanUpgrade == true) m_Upgrade.Display(m_Selected, m_Deck);
        }

        private void RenderDetailsInternal()
        {
            if (m_Selected == null) return;
            string context = m_Slot == -1 ? m_Heroes.UsedHero.BaseInfo.Name + "  /  Hero Default Card" :
                Browsing ? "Card Collection" : $"Custom Slot {m_Slot + 1}";
            m_Details.Display(m_Selected, m_Slot >= 0, context);
        }

        private void ReleaseSelectionInternal()
        {
            if (m_Selected != null && !m_Selected.IsAdded) m_Selected.AssignSlot(-1);
            m_Selected = null;
        }

        public void CloseCollection() => ShowDeckInternal();
        public void SetFilter(int index)
        {
            ReleaseSelectionInternal();
            RefreshSelectionInternal();
            RefreshCollectionLayoutInternal();
            FilterInternal(index, true);
        }

        public void OpenCollection()
        {
            ReleaseSelectionInternal();
            m_Slot = c_BrowseSlot;
            m_Destination.text = "Choose a card to inspect or evolve.";
            m_CardListInput.interactable = m_CardListInput.blocksRaycasts = true;
            SetPageInternal(false);
            m_Tab.CardDetailView.Hide();
            FilterInternal(0, true);
        }
        internal bool Browsing => m_Slot == c_BrowseSlot;
        public void OpenSlot(int index, CardUnit card)
        {
            if (index < 0 || index >= m_Deck.GetMaxUsedCardCount()) return;
            ReleaseSelectionInternal();
            m_Slot = index;
            m_Destination.text = card == null ? "Choose a card for Custom Slot " + (index + 1) : "Manage Custom Slot " + (index + 1);
            m_CardListInput.interactable = m_CardListInput.blocksRaycasts = card == null;
            SetPageInternal(false);
            RefreshSelectionInternal();
            if (card == null) m_Tab.CardDetailView.Hide();
            FilterInternal(0, true);
            if (card != null) SelectSlotCardInternal(card);
        }

        private void SelectSlotCardInternal(CardUnit card)
        {
            // An occupied slot opens the collection and its detail in one gesture.
            bool playOnOpen = m_CardDetailSound != null && m_CardDetailSound.playOnAwake;
            if (playOnOpen) m_CardDetailSound.playOnAwake = false;
            try
            {
                m_Deck.SelectStandbyCardConfig(card.CardConfig);
            }
            finally
            {
                if (playOnOpen) m_CardDetailSound.playOnAwake = true;
            }
        }

        private void ShowDeckInternal()
        {
            if (m_Selected != null && !m_Selected.IsAdded) m_Selected.AssignSlot(-1);
            m_Selected = null;
            m_Slot = -1;
            m_Tab.CardDetailView.Hide();
            SetPageInternal(true);
        }

        private void RefreshCollectionLayoutInternal()
        {
            bool detailShown = m_Tab.CardDetailView.IsShown;
            if (m_BrowseButton != null)
                m_BrowseButton.SetActive(m_Slot == -1 && !detailShown);
            bool footer = m_Selected != null && m_Slot != -1 && !detailShown;
            m_SelectionFooter.SetActive(footer);
            if (m_Slot == -1) return;

            var viewport = m_CollectionScroll.viewport;
            float bottom = footer ? m_CompactViewport.anchorMin.y : m_ExpandedBottom;
            if (Mathf.Approximately(viewport.anchorMin.y, bottom)) return;

            m_CollectionScroll.StopMovement();
            viewport.anchorMin = new Vector2(viewport.anchorMin.x, bottom);
            var content = m_CollectionScroll.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float maxOffset = Mathf.Max(0f, content.rect.height - viewport.rect.height);
            var offset = content.anchoredPosition;
            content.anchoredPosition = new Vector2(offset.x, Mathf.Clamp(offset.y, 0f, maxOffset));
        }

        private void SetPageInternal(bool deck)
        {
            bool opening = !deck && !m_Collection.activeSelf;
            m_Collection.SetActive(!deck);
            if (opening && m_Collection.activeInHierarchy) m_CollectionOpenSound?.Play();
            RefreshCollectionLayoutInternal();
            m_HeroDeck.SetActive(deck);
            m_Cover.SetActive(deck);
            var custom = (RectTransform)m_Custom.transform;
            custom.anchorMin = new Vector2(0f, deck ? .10f : .77f);
            custom.anchorMax = new Vector2(1f, deck ? .50f : .90f);
            m_Custom.SetActive(true);
            m_DeckCount.gameObject.SetActive(deck);
            m_CollectionClose.SetActive(!deck);
            m_Title.text = deck ? "Hero Default Cards" : "Card Collection";
            m_Title.rectTransform.anchorMin = new Vector2(.035f, deck ? .825f : .91f);
            m_Title.rectTransform.anchorMax = new Vector2(.83f, deck ? .90f : .985f);
        }

        private void OnCardSelectedInternal(CardUnit card)
        {
            if (m_Slot == -1 || card == null) return;
            SetSelectionInternal(card);
            RenderDetailsInternal();
        }

        private void SetSelectionInternal(CardUnit card)
        {
            if (m_Selected != null && m_Selected != card && !m_Selected.IsAdded) m_Selected.AssignSlot(-1);
            m_Selected = card;
            m_WasEquipped = card.IsAdded;
            if (!card.IsAdded && m_Slot >= 0) card.AssignSlot(m_Slot);
            RefreshSelectionInternal();
        }

        private void RefreshSelectionInternal()
        {
            foreach (Transform item in m_CollectionGrid.transform)
                if (item.TryGetComponent(out AlbumCardCaption caption)) caption.SetSelected(m_Selected?.CardConfig);
        }

        private void OnStockChangedInternal(CardUnit card)
        {
            m_CardsChanged = true;
            if (m_Selected != card) return;
            if (!card.IsOwned) ShowDeckInternal();
            else if (m_Tab.CardDetailView.IsShown) RenderDetailsInternal();
        }

        private void OnSlotsChangedInternal(List<CardUnit> cards)
        {
            m_SlotCount.text = cards.Count + " / " + m_Deck.GetMaxUsedCardCount();
            if (m_Selected != null && m_Selected.IsAdded != m_WasEquipped) ShowDeckInternal();
        }

        private void FilterInternal(int index, bool top)
        {
            if (index < 0 || index > m_Rarities.Length) return;
            m_Filter = index;
            var hero = m_Heroes.UsedHero;
            foreach (Transform child in m_CollectionGrid.transform)
            {
                if (!child.TryGetComponent(out CardSelectView view) || view.CardConfig == null) continue;
                var c = view.CardConfig;
                var unit = m_Deck.GetCardOwned(c);
                bool visible = unit?.IsOwned == true && !c.IsBattlePoolOnly &&
                    (Browsing || (c.IsAvailableForHero(hero) && !RushGameManager.Instance.RogueLikeManager.IsAutomaticCard(c, hero))) &&
                    (index == 0 || c.CollectibleField.RarityConfig == m_Rarities[index - 1]);
                if (visible)
                {
                    view.Init(unit);
                    if (view.TryGetComponent(out AlbumCardCaption caption))
                    {
                        caption.Display(unit, this);
                        caption.SetSelected(m_Selected?.CardConfig);
                    }
                    view.Show();
                }
                child.gameObject.SetActive(visible);
            }
            for (int i = 0; i < m_FilterButtons.Length; i++)
                m_FilterButtons[i].interactable = i != index;
            if (top) m_CollectionScroll.verticalNormalizedPosition = 1f;
        }

        private void RefreshHeroInternal(HeroUnitConfig hero)
        {
            if (hero != null)
            {
                m_HeroName.text = hero.BaseInfo.Name;
                m_Portrait.sprite = hero.CollectibleField.Icon;
                int count = hero.HeroDeckConfig != null ? hero.HeroDeckConfig.CardConfigs.Length : 0;
                m_DeckCount.text = count + " / 4";
                foreach (var card in m_Deck.GetUsedCards().ToArray())
                    if (card != null && RushGameManager.Instance.RogueLikeManager.IsAutomaticCard(card.CardConfig, hero))
                        m_Deck.RemoveUsedCardConfig(card.CardConfig);
            }
            OnSlotsChangedInternal(m_Deck.GetUsedCards());
            ShowDeckInternal();
        }
    }
}

