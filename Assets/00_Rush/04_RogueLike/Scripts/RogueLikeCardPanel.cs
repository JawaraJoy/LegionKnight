using LegionKnight;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Rush
{
    public class RogueLikeCardPanel : PanelView
    {
        [SerializeField] private RLCardView[] m_CardViews;
        [SerializeField] private RectTransform m_Sheet;
        [SerializeField] private ScrollRect m_CardScroll;
        [SerializeField] private Button m_RerollButton;
        [SerializeField] private TMP_Text m_RerollLabel;
        [SerializeField] private Button m_DiamondRerollButton;
        [SerializeField] private TMP_Text m_DiamondRerollLabel;
        internal const int FourthSlotPrice = 100;
        private const int c_RerollPrice = 50;
        private enum Purchase { None, UnlockSlot, Reroll }
        private const int c_FourthSlotIndex = 3;
        [SerializeField] private RLCardLockAds m_FourthSlot;
        private CardConfig m_HiddenCard;
        private bool m_FourthSlotUnlocked;
        private Purchase m_Purchase;
        private bool PaymentPending => m_Purchase != Purchase.None;
        private CurrenciesControl m_Wallet;
        private bool m_RerollPaymentFailed;
        private int m_BattleVersion;
        private bool m_RerollUsed;
        private RogueLikeManager m_Handler;
        private bool m_IsSelecting;
        private int m_SelectionVersion;
        private StageManager m_StageManager;
        private RogueLikeManager Handler
        {
            get
            {
                if (m_Handler == null) m_Handler = RushGameManager.Instance.RogueLikeManager;
                return m_Handler;
            }
        }

        private void Start()
        {
            foreach (RLCardView view in m_CardViews)
                if (view != null) view.BindSelectionPanel(this);
            Handler.OnPlayerLevelChanged.AddListener(OnPlayerLevelChanged);
            m_StageManager = RushGameManager.Instance.StageManager;
            if (m_StageManager != null) m_StageManager.OnStageStart.AddListener(OnStageStartedInternal);
        }
        private void OnEnable()
        {
            if (Content != null && IsShown) BindWalletInternal();
        }
        private void OnDisable()
        {
            UnbindWalletInternal();
            InvalidateRewardRequestInternal();
        }
        private void OnDestroy()
        {
            InvalidateRewardRequestInternal();
            if (m_Handler != null) m_Handler.OnPlayerLevelChanged.RemoveListener(OnPlayerLevelChanged);
            if (m_StageManager != null) m_StageManager.OnStageStart.RemoveListener(OnStageStartedInternal);
        }
        private void OnStageStartedInternal(StageConfig stage)
        {
            m_BattleVersion++;
            m_FourthSlotUnlocked = false;
            SetRerollUsedInternal(false);
            if (IsShown) HideInternal();
            else InvalidateRewardRequestInternal();
        }
        private void InvalidateRewardRequestInternal() => m_SelectionVersion++;
        private void OnPlayerLevelChanged(int level)
        {
            if (level == 1) HideInternal();
        }
        private void ShowCards(CardConfig[] configs)
        {
            for (int i = 0; i < m_CardViews.Length; i++)
            {
                RLCardView view = m_CardViews[i];
                if (view == null) continue;
                view.BindSelectionPanel(this);
                CardConfig card = i < configs.Length ? configs[i] : null;
                if (i == c_FourthSlotIndex)
                {
                    m_HiddenCard = m_FourthSlotUnlocked ? null : card;
                    bool locked = m_HiddenCard != null;
                    m_FourthSlot?.Present(locked, m_Purchase == Purchase.UnlockSlot, busy: PaymentPending);
                    if (locked)
                    {
                        view.ShowClosedSlot(m_FourthSlot != null);
                        continue;
                    }
                }
                if (card != null)
                    view.ShowCard(card);
                else
                    view.ClearCard();
            }
        }
        private void OnRectTransformDimensionsChange() => FitSheetInternal();

        private void FitSheetInternal()
        {
            if (m_Sheet == null) return;
            Rect space = ((RectTransform)m_Sheet.parent).rect;
            if (space.width <= 0 || space.height <= 0) return;
            float scale = Mathf.Min(space.width / 480f, space.height / 580f);
            m_Sheet.localScale = Vector3.one * scale;
            m_Sheet.sizeDelta = new Vector2(454f, Mathf.Min(851f, space.height / scale - 28f));
        }

        private void SetRerollUsedInternal(bool used)
        {
            m_RerollUsed = used;
            m_RerollPaymentFailed = false;
            RefreshRerollButtonsInternal();
        }

        private void BindWalletInternal()
        {
            UnbindWalletInternal();
            m_Wallet = Player.Instance?.CurrencyControl;
            if (m_Wallet != null) m_Wallet.OnCurrencyChanged.AddListener(OnCurrencyChangedInternal);
            RefreshRerollButtonsInternal();
        }

        private void UnbindWalletInternal()
        {
            if (m_Wallet != null) m_Wallet.OnCurrencyChanged.RemoveListener(OnCurrencyChangedInternal);
            m_Wallet = null;
        }

        private void OnCurrencyChangedInternal(Currency currency)
        {
            if (currency.ItemConfig == m_FourthSlot?.Diamond) RefreshRerollButtonsInternal();
        }

        private void RefreshRerollButtonsInternal()
        {
            bool available = !m_RerollUsed && !PaymentPending;
            if (m_RerollButton != null) m_RerollButton.interactable = available;
            if (m_RerollLabel != null) m_RerollLabel.text = m_RerollUsed ? "Reroll used" : "Watch Ad to Reroll";
            if (m_DiamondRerollButton == null) return;
            var diamond = m_FourthSlot?.Diamond;
            m_DiamondRerollButton.interactable = available && m_Wallet != null && diamond != null &&
                m_Wallet.GetCurrencyAmount(diamond) >= c_RerollPrice;
            m_DiamondRerollLabel.text = m_Purchase == Purchase.Reroll ? "Rerolling…" :
                m_RerollPaymentFailed ? $"Try Again · {c_RerollPrice}" : $"Reroll · {c_RerollPrice}";
        }

        protected override void ShowInternal()
        {
            if (IsShown || Handler.PendingCardChoices <= 0) return;
            if (!RushPlayer.Instance.Unit.HasBind(out Damageable damageable) || !damageable.IsAlive) return;
            base.ShowInternal();
            if (IsShown)
            {
                FitSheetInternal();
                BindWalletInternal();
                RefreshCardsInternal();
            }
        }
        protected override void HideInternal()
        {
            InvalidateRewardRequestInternal();
            m_HiddenCard = null;
            UnbindWalletInternal();
            m_FourthSlot?.Present(false, false);
            foreach (RLCardView view in m_CardViews)
                if (view != null) view.ClearCard();
            base.HideInternal();
        }

        public void SelectCard(RLCardView view) => SelectCardInternal(view);
        private void SelectCardInternal(RLCardView view)
        {
            if (m_IsSelecting || PaymentPending || !IsShown || view == null || !view.IsShown ||
                !view.SelectButton.interactable || view.CardConfig == null ||
                System.Array.IndexOf(m_CardViews, view) < 0 || Handler.PendingCardChoices <= 0)
                return;
            m_IsSelecting = true;
            try
            {
                view.CardConfig.Collect();
                Handler.CompleteCardChoice();
                SetRerollUsedInternal(false);
                if (Handler.PendingCardChoices > 0)
                    RefreshCardsInternal();
                else
                    HideInternal();
            }
            finally
            {
                m_IsSelecting = false;
            }
        }
        private bool CanUnlockFourthSlot => isActiveAndEnabled && IsShown && m_FourthSlot != null &&
            m_HiddenCard != null && !m_FourthSlotUnlocked && !m_IsSelecting && Handler.PendingCardChoices > 0;

        public void WatchAdForFourthSlot()
        {
            if (!CanUnlockFourthSlot || PaymentPending) return;
            var ads = UnityService.Instance?.UnityAdsManager;
            if (ads == null || ads.LevelPlayService != null && ads.LevelPlayService.HasActiveRequest) return;
            int version = ++m_SelectionVersion;
            ads.ShowRewardedAd(() => ApplyFourthSlotRewardInternal(version));
        }

        private void ApplyFourthSlotRewardInternal(int version)
        {
            if (!this || version != m_SelectionVersion || PaymentPending || !CanUnlockFourthSlot) return;
            UnlockFourthSlotInternal();
        }

        public void PayForFourthSlot() => PayForOfferInternal(Purchase.UnlockSlot);
        public void PayForReroll() => PayForOfferInternal(Purchase.Reroll);

        private bool CanReroll => isActiveAndEnabled && IsShown && !m_IsSelecting &&
            !m_RerollUsed && Handler.PendingCardChoices > 0;

        private async void PayForOfferInternal(Purchase purchase)
        {
            bool reroll = purchase == Purchase.Reroll;
            bool OfferOpen() => reroll ? CanReroll : CanUnlockFourthSlot;
            if (PaymentPending || !OfferOpen()) return;
            var ads = UnityService.Instance?.UnityAdsManager?.LevelPlayService;
            if (ads != null && ads.HasActiveRequest) return;
            var wallet = Player.Instance?.CurrencyControl;
            var diamond = m_FourthSlot?.Diamond;
            int cost = reroll ? c_RerollPrice : FourthSlotPrice;
            if (wallet == null || !PaidDiamondWallet.IsDiamond(diamond) || wallet.GetCurrencyAmount(diamond) < cost) return;

            int version = ++m_SelectionVersion;
            int battle = m_BattleVersion;
            m_Purchase = purchase;
            m_RerollPaymentFailed = false;
            RefreshRerollButtonsInternal();
            if (CanUnlockFourthSlot) m_FourthSlot.Present(true, !reroll, busy: true);
            bool committed = false;
            try
            {
                bool OfferValid() => this && version == m_SelectionVersion && OfferOpen() &&
                    wallet.GetCurrencyAmount(diamond) >= cost;
                bool useLocalBalance = wallet.LocalDiamonds >= cost;
                await wallet.CommitWithDiamondsAsync(cost, OfferValid, () =>
                {
                    if (useLocalBalance)
                        wallet.StageLocalDiamondBalance(wallet.LocalDiamonds - cost);
                    else
                        wallet.RemoveCurrencyAmount(diamond, cost);
                });
                committed = true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[Roguelike] {purchase} failed: {exception.Message}");
            }
            finally
            {
                if (this) m_Purchase = Purchase.None;
            }

            if (!this) return;
            if (committed && battle == m_BattleVersion)
            {
                if (reroll) ApplyRerollInternal();
                else UnlockFourthSlotInternal();
            }
            bool failedHere = !committed && version == m_SelectionVersion;
            m_RerollPaymentFailed = reroll && failedHere;
            if (CanUnlockFourthSlot)
                m_FourthSlot.Present(true, false, !reroll && failedHere ? "Could not unlock. Try again." : null);
            RefreshRerollButtonsInternal();
        }

        private void UnlockFourthSlotInternal()
        {
            InvalidateRewardRequestInternal();
            m_FourthSlotUnlocked = true;
            m_FourthSlot.Present(false, false);
            var card = m_HiddenCard;
            m_HiddenCard = null;
            if (card != null && IsShown)
                m_CardViews[c_FourthSlotIndex].ShowCard(card);
        }

        public void WatchAds()
        {
            if (PaymentPending || !CanReroll) return;
            var ads = UnityService.Instance?.UnityAdsManager;
            if (ads == null || ads.LevelPlayService != null && ads.LevelPlayService.HasActiveRequest) return;
            int selectionVersion = ++m_SelectionVersion;
            ads.ShowRewardedAd(() => ApplyRewardedRerollInternal(selectionVersion));
        }
        private void ApplyRewardedRerollInternal(int selectionVersion)
        {
            if (this == null || selectionVersion != m_SelectionVersion || PaymentPending || !CanReroll) return;
            ApplyRerollInternal();
        }
        private void ApplyRerollInternal()
        {
            SetRerollUsedInternal(true);
            RefreshCardsInternal();
        }
        public void RefreshCards() => RefreshCardsInternal();
        private void RefreshCardsInternal()
        {
            if (PaymentPending || !IsShown || Handler.PendingCardChoices <= 0) return;
            InvalidateRewardRequestInternal();
            CardConfig[] configs = Handler.GetRandomAvailableCards(m_CardViews.Length).ToArray();
            ShowCards(configs);
            if (m_CardScroll != null)
            {
                m_CardScroll.StopMovement();
                m_CardScroll.content.anchoredPosition = Vector2.zero;
            }
            if (configs.Length == 0)
            {
                Debug.LogWarning("Roguelike has no cards available; skipping pending choices.");
                while (Handler.PendingCardChoices > 0) Handler.CompleteCardChoice();
                HideInternal();
            }
        }
    }
}
