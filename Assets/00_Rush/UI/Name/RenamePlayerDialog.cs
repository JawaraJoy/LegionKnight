using LegionKnight;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Rush
{
    public class RenamePlayerDialog : PanelView
    {
        [SerializeField] private TMP_InputField m_InputName;
        [SerializeField] private Button m_ConfirmButton;
        [SerializeField] private Button m_CancelButton;
        [SerializeField] private TMP_Text m_Status;
        [SerializeField] private TMP_Text m_Price;
        [SerializeField] private FeedbackField m_Feedback;

        [System.Serializable]
        private sealed class FeedbackField
        {
            public TMP_Text action;
            public TMP_Text count;
            public Image outline;
            public Image icon;
            public Sprite warning;
            public Sprite connection;
            public Color normal;
            public Color error;
            public Color amber;
        }

        private enum Status { Ready, Saving, Taken, Retry, Invalid, PriceChanged, Funds }
        private PlayerNameRegistry.Offer m_Offer;
        private bool m_LoadingPrice;
        private Status m_State;
        private string m_Rejected;
        private int m_Opening;
        private bool m_InFlight;

        protected virtual void Awake()
        {
            m_InputName.characterLimit = Player.MaxPlayerNameLength;
            m_InputName.onValueChanged.AddListener(OnEditInternal);
            m_ConfirmButton.onClick.AddListener(ConfirmNameInternal);
            m_CancelButton.onClick.AddListener(HideInternal);
        }

        protected override void ShowInternal()
        {
            base.ShowInternal();
            int opening = ++m_Opening;
            m_Offer = null;
            m_Rejected = null;
            m_State = Status.Ready;
            m_InputName.SetTextWithoutNotify(Player.Instance.PlayerName ?? "");
            LoadPriceInternal(opening);
        }

        private async void LoadPriceInternal(int opening)
        {
            m_LoadingPrice = true;
            RenderInternal();
            try
            {
                var offer = await PlayerNameRegistry.QuoteAsync();
                if (!this || opening != m_Opening) return;
                m_Offer = offer;
            }
            catch (System.Exception)
            {
                if (!this || opening != m_Opening) return;
                m_Offer = null;
            }
            if (!this || opening != m_Opening) return;
            m_LoadingPrice = false;
            RenderInternal();
        }

        protected override void HideInternal()
        {
            ++m_Opening;
            base.HideInternal();
        }

        private void OnEditInternal(string text)
        {
            if (m_InFlight) return;
            if (string.Equals(text.Trim(), m_Rejected, System.StringComparison.OrdinalIgnoreCase))
            {
                RenderInternal();
                return;
            }
            m_Rejected = null;
            m_State = Status.Ready;
            RenderInternal();
        }

        private void RenderInternal()
        {
            string text = m_InputName.text;
            bool valid = Player.IsValidPlayerName(text.Trim());
            bool priced = m_Offer != null && m_Offer.Current;
            bool retry = m_State == Status.Retry || (!priced && !m_LoadingPrice);
            bool affordable = priced && m_Offer.Affordable;
            bool same = string.Equals(text.Trim(), Player.Instance.PlayerName, System.StringComparison.Ordinal);
            bool taken = m_State == Status.Taken;
            bool invalid = m_State == Status.Invalid;
            m_InputName.interactable = m_CancelButton.interactable = !m_InFlight;
            m_ConfirmButton.interactable = !m_LoadingPrice && !m_InFlight &&
                (!priced || (valid && !taken && !invalid && !same && (affordable || m_State == Status.Retry)));
            if (m_Price != null) m_Price.text = !priced ? (m_LoadingPrice ? "Checking rename cost…" : "Rename cost unavailable")
                : m_Offer.cost == 0 ? "First rename is free" : $"Rename cost: {m_Offer.cost} Diamonds";
            if (m_Feedback?.count != null) m_Feedback.count.text = $"{text.Length}/{Player.MaxPlayerNameLength}";
            if (m_Feedback?.action != null) m_Feedback.action.text = retry ? "Try Again" : "Confirm";
            if (m_Feedback?.outline != null) m_Feedback.outline.color = taken || invalid ? m_Feedback.error : m_Feedback.normal;
            if (m_Feedback?.icon != null)
            {
                m_Feedback.icon.enabled = taken || retry || invalid;
                m_Feedback.icon.sprite = retry ? m_Feedback.connection : m_Feedback.warning;
                m_Feedback.icon.color = retry ? m_Feedback.amber : m_Feedback.error;
            }
            if (m_Status == null) return;
            m_Status.text = m_State switch
            {
                Status.Saving => "Saving name…",
                Status.PriceChanged => "Rename terms updated. Check the cost and confirm again.",
                Status.Funds => "You need 800 Diamonds to rename.",
                Status.Taken => "This name is already taken. Try another name.",
                Status.Retry => "Couldn’t check this name. Please try again.",
                Status.Invalid => "Please choose another name.",
                _ => !priced && !m_LoadingPrice ? "Couldn’t load the price. Please try again."
                    : priced && !affordable ? "You need 800 Diamonds to rename."
                    : valid ? "" : "Enter 1–20 characters without spaces."
            };
        }

        private async void ConfirmNameInternal()
        {
            if (m_InFlight || !m_ConfirmButton.interactable) return;
            int opening = m_Opening;
            if (m_Offer == null || !m_Offer.Current) { LoadPriceInternal(opening); return; }
            var accepted = m_Offer;
            string candidate = m_InputName.text.Trim();
            m_InFlight = true;
            m_State = Status.Saving;
            RenderInternal();
            Status result = Status.Ready;
            try { await Player.Instance.RenamePlayerAsync(candidate, name => PlayerNameRegistry.ConfirmAsync(name, accepted)); }
            catch (RenamePriceChangedException) { result = Status.PriceChanged; }
            catch (RenameBalanceException) { result = Status.Funds; }
            catch (PlayerNameTakenException) { result = Status.Taken; }
            catch (System.ArgumentException) { result = Status.Invalid; }
            catch (System.Exception) { result = Status.Retry; }
            if (!this) return;
            m_InFlight = false;
            if (opening != m_Opening)
            {
                if (IsShown) RenderInternal();
                return;
            }
            if (result == Status.Ready) { HideInternal(); return; }
            m_State = result;
            if (result == Status.Taken || result == Status.Invalid) m_Rejected = candidate;
            if (result != Status.Retry) { m_Offer = null; LoadPriceInternal(opening); }
            else RenderInternal();
        }
    }
}
