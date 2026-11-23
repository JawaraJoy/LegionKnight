using System.Collections;
using System.Collections.Generic;
using LegionKnight;
using LegionKnight.Prototype;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

namespace Rush
{
    public abstract class InboxListView : PanelView
    {
        [SerializeField] private AssetReferenceGameObject m_MailSimpleViewAsset;
        [SerializeField] private Transform m_MailViewContainer;
        [SerializeField] private TMP_InputField m_RedeemInput;
        [SerializeField] private Button m_RedeemConfirmButton;
        [SerializeField] private MailSimpleProtView m_RowTemplate;
        [SerializeField] private TMP_Text m_UnreadCount;

        [System.Serializable]
        private sealed class StatusField
        {
            [SerializeField] internal RectTransform surface;
            [SerializeField] internal Image icon;
            [SerializeField] internal Sprite envelope, ticket;
            [SerializeField] internal TMP_Text title, message;
            [SerializeField, Min(1f)] internal float seconds = 4f;
        }

        [SerializeField] private StatusField m_Status = new();
        private Coroutine m_NoticeTimeout;

        private const string c_UnreadFormat = "{0} new";
        private readonly Dictionary<MailDefinition, MailSimpleProtView> m_Rows = new();
        private readonly HashSet<MailDefinition> m_Loading = new();
        private PlayerMailBoxProt m_Mailbox;

        protected void Awake()
        {
            m_Mailbox = Player.Instance.MailBox;
            m_RedeemInput.onEndEdit.AddListener(m_Mailbox.SetRedeemCodeInput);
            m_RedeemConfirmButton.onClick.AddListener(ConfirmCodeInternal);
            RefreshListInternal();
        }

        public override void Show()
        {
            base.Show();
            RefreshListInternal();
        }

        public bool HasMailView(MailDefinition definition, out MailSimpleProtView view)
        {
            return m_Rows.TryGetValue(definition, out view);
        }

        private void RefreshListInternal()
        {
            foreach (MailField mail in m_Mailbox.Mails)
            {
                MailDefinition definition = mail.Definition;
                if (m_Rows.TryGetValue(definition, out MailSimpleProtView row))
                {
                    row.Init(definition);
                }
                else if (m_RowTemplate != null)
                {
                    RegisterRowInternal(definition, Instantiate(m_RowTemplate, m_MailViewContainer, false));
                }
                else if (m_Loading.Add(definition))
                {
                    StartCoroutine(LoadRowInternal(definition));
                }
            }

            RefreshUnreadInternal();
        }

        private void RegisterRowInternal(MailDefinition definition, MailSimpleProtView row)
        {
            m_Rows.Add(definition, row);
            row.StateChanged += RefreshUnreadInternal;
            row.Init(definition);
        }

        private IEnumerator LoadRowInternal(MailDefinition definition)
        {
            var handle = m_MailSimpleViewAsset.InstantiateAsync(m_MailViewContainer);
            yield return handle;
            m_Loading.Remove(definition);
            if (handle.Status == AsyncOperationStatus.Succeeded &&
                handle.Result.TryGetComponent(out MailSimpleProtView row))
            {
                RegisterRowInternal(definition, row);
            }
            else if (handle.Status == AsyncOperationStatus.Succeeded)
            {
                Addressables.ReleaseInstance(handle);
            }
            else
            {
                Addressables.Release(handle);
            }
        }

        internal void ShowNewMailNotice(int count)
        {
            string message = count == 1 ? "A new letter is waiting in your Inbox." :
                $"{count} new letters are waiting in your Inbox.";
            ShowStatusInternal("New mail", message, m_Status.envelope);
        }

        internal void ShowRedeemNotice(RedeemCodeStatus status)
        {
            var (title, message) = status switch
            {
                RedeemCodeStatus.Redeemed => ("Code redeemed", "Your letter is ready in the Inbox."),
                RedeemCodeStatus.AlreadyUsed => ("Already redeemed", "You have already used this code."),
                RedeemCodeStatus.Expired => ("Code expired", "This code is no longer available."),
                _ => ("Invalid code", "Check the code and try again.")
            };
            ShowStatusInternal(title, message, m_Status.ticket);
        }

        private void ShowStatusInternal(string title, string message, Sprite icon)
        {
            if (m_Status.surface == null || !isActiveAndEnabled) return;
            if (m_NoticeTimeout != null) StopCoroutine(m_NoticeTimeout);
            m_Status.title.text = title;
            m_Status.message.text = message;
            m_Status.icon.sprite = icon;
            m_Status.surface.SetAsLastSibling();
            m_Status.surface.gameObject.SetActive(true);
            m_NoticeTimeout = StartCoroutine(HideStatusAfterDelayInternal());
        }

        private IEnumerator HideStatusAfterDelayInternal()
        {
            yield return new WaitForSecondsRealtime(m_Status.seconds);
            m_NoticeTimeout = null;
            m_Status.surface.gameObject.SetActive(false);
        }

        internal void DismissStatus() => DismissStatusInternal();
        private void OnDisable() => DismissStatusInternal();

        private void DismissStatusInternal()
        {
            if (m_NoticeTimeout != null) StopCoroutine(m_NoticeTimeout);
            m_NoticeTimeout = null;
            if (m_Status.surface != null) m_Status.surface.gameObject.SetActive(false);
        }

        internal void RefreshRankUnread() => RefreshUnreadInternal();

        private void RefreshUnreadInternal()
        {
            if (m_UnreadCount == null || m_Mailbox == null) return;

            int unread = 0;
            foreach (MailField mail in m_Mailbox.Mails)
            {
                if (mail.State == MailState.New) unread++;
            }
            if (SeasonalRanks.Current != null)
                foreach (var reward in SeasonalRanks.Current.Mail)
                    if (reward.CanClaim) unread++;
            m_UnreadCount.SetText(c_UnreadFormat, unread);
        }

        private void ConfirmCodeInternal()
        {
            m_Mailbox.SetRedeemCodeInput(m_RedeemInput.text);
            m_Mailbox.TryToRedeem();
        }
    }
}
