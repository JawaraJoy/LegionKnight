using MoreMountains.Tools;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Rush;

namespace LegionKnight.Prototype
{
    internal enum RedeemCodeStatus { Redeemed, AlreadyUsed, Invalid, Expired }

    public partial class MailBoxProt : MonoBehaviour
    {
        [SerializeField, MMReadOnly]
        private MailDefinition m_SelectedMail;
        [SerializeField, MMReadOnly]
        private string m_RedeemCodeInput;
        [SerializeField]
        private MailField[] m_Mails;
        public MailField[] Mails => m_Mails;
        public MailDefinition SelectedMail => m_SelectedMail;

        [SerializeField]
        private UnityEvent<MailField> m_OnRedeemCodeSucced = new();
        [SerializeField]
        private UnityEvent<MailField> m_OnReeemCodeFailed = new();
        [SerializeField]
        private UnityEvent<MailField> m_OnHasNewMail = new();

        private readonly HashSet<string> m_AnnouncedLetters = new();
        private MailField m_RedeemingLetter;

        private HomePanel m_HomePanel;
        private CommonUIView m_NotifView;

        private HomePanel GetHomePanel()
        {
            if (m_HomePanel == null)
            {
                m_HomePanel = CanvasManager.Instance.GetPanel<HomePanel>();
            }
            return m_HomePanel;
        }
        private CommonUIView GetNotifView()
        {
            if (m_NotifView == null)
            {
                m_NotifView = GetHomePanel().GetBinding<CommonUIView>();
            }
            return m_NotifView;
        }
        private MailBoxProtPanel Inbox => CanvasManager.Instance.GetPanel<MailBoxProtPanel>();

        public void SetRedeemCodeInput(string set)
        {
            m_RedeemCodeInput = set;
        }
        private void OnRedeemCodeSuccedInvoke(MailField mail) => m_OnRedeemCodeSucced?.Invoke(mail);
        private void OnRedeemCodeFailedInvoke(MailField mail) => m_OnReeemCodeFailed?.Invoke(mail);

        public MailField GetSelectedMail()
        {
            if (HasMailInternal(m_SelectedMail.Id, out MailField mail))
            {
                return mail;
            }
            return null;
        }
        public void Init()
        {
            int newLetters = 0;
            foreach (var mail in m_Mails)
            {
                mail.Init();
                if (mail.State != MailState.New)
                {
                    m_AnnouncedLetters.Remove(mail.Definition.Id);
                    continue;
                }

                if (m_AnnouncedLetters.Add(mail.Definition.Id) && mail != m_RedeemingLetter)
                    newLetters++;
                OnHasNewEmail(mail);
            }

            if (newLetters > 0) Inbox.ShowNewMailNotice(newLetters);
        }

        private void OnHasNewEmail(MailField mail)
        {
            m_OnHasNewMail?.Invoke(mail);
            GetNotifView().Show();
        }
        private MailField GetMail(string id)
        {
            foreach (MailField m in m_Mails)
            {
                if (m.Definition.Id == id)
                {
                    return m;
                }
            }
            return null;
        }
        private bool HasMailInternal(string id, out MailField mail)
        {
            mail = GetMail(id);
            return mail != null;
        }
        public bool HasMail(string id, out MailField mail)
        {
            return HasMailInternal(id, out mail);
        }

        public void SetSelectedMail(MailDefinition defi)
        {
            if (HasMailInternal(defi.Id, out MailField mail))
            {
                m_SelectedMail = mail.Definition;
            }
        }
        public void TryToRedeem()
        {
            string code = m_RedeemCodeInput?.Trim();
            if (string.IsNullOrEmpty(code) || !HasMailInternal(code, out var mail))
            {
                Inbox.ShowRedeemNotice(RedeemCodeStatus.Invalid);
                return;
            }

            m_RedeemingLetter = mail;
            try
            {
                var status = mail.Redeem(code);
                if (status == RedeemCodeStatus.Redeemed) OnRedeemCodeSuccedInvoke(mail);
                else OnRedeemCodeFailedInvoke(mail);
                Inbox.ShowRedeemNotice(status);
            }
            finally
            {
                m_RedeemingLetter = null;
            }
        }
    }

    [System.Serializable]
    public class MailField
    {
        [SerializeField]
        private MailDefinition m_Definition;
        [SerializeField, MMReadOnly]
        private bool m_HasClaim = false;
        [SerializeField, MMReadOnly]
        private MailState m_State;
        public MailDefinition Definition => m_Definition;
        public bool HasClaim => m_HasClaim;
        public MailState State => m_State;
        private string STATEKEY => $"state{m_Definition.Id}";
        private string CLAIMKEY => $"claim{m_Definition.Id}";
        public void Init()
        {
            m_State = m_Definition.StartingState;
            bool hasStateData = UnityService.Instance.HasData(STATEKEY);
            bool hasClaimData = UnityService.Instance.HasData(CLAIMKEY);
            if (hasStateData) 
            {
                m_State = (MailState)UnityService.Instance.GetData<int>(STATEKEY);
            }
            if (hasClaimData)
            {
                m_HasClaim = UnityService.Instance.GetData<bool>(CLAIMKEY);
            }
        }
        public void TryToRedeem(string code, UnityAction<MailField> onSuccess, UnityAction<MailField> onFail)
        {
            var status = Redeem(code);
            if (status == RedeemCodeStatus.Redeemed) onSuccess?.Invoke(this);
            else onFail?.Invoke(this);
        }

        internal RedeemCodeStatus Redeem(string code)
        {
            if (code != m_Definition.Id ||
                (m_Definition.ForSpecificPlayer && !m_Definition.IsForPlayer(UnityService.Instance.PlayerId)))
                return RedeemCodeStatus.Invalid;
            if (m_State != MailState.Hide || m_HasClaim) return RedeemCodeStatus.AlreadyUsed;
            if (m_Definition.HasExpiredDate && DateTime.Now >= m_Definition.ExpiredDate)
                return RedeemCodeStatus.Expired;

            // Deliver a letter. Its attachment is granted by ClaimReward after the player opens it.
            m_Definition.NewMail();
            return RedeemCodeStatus.Redeemed;
        }

        public void NewMail()
        {
            m_State = MailState.New;
            UpdateState();
            m_Definition.Init();
        }
        public void HideMail()
        {
            m_State = MailState.Hide;
            UpdateState();
        }
        public void ReadMail()
        {
            m_State = MailState.Read;
            UpdateState();
        }

        private LootedPanel m_LootPanel;
        private LootedPanel GetLootedPanel()
        {
            if (m_LootPanel == null)
            {
                m_LootPanel = CanvasManager.Instance?.GetPanel<LootedPanel>();
            }
            return m_LootPanel;
        }
        public void ClaimReward()
        {
            var rewards = m_Definition.Rewards;
            if (m_HasClaim || rewards == null || rewards.Length == 0) return;
            var save = UnityService.Instance.LocalSave;
            save.ExecuteTransaction(() =>
            {
                // A second view, a double tap, or a retry can hold an older copy of this mail.
                if (save.GetDataValue<bool>(CLAIMKEY)) return;
                save.SaveData(CLAIMKEY, true, callback: () =>
                {
                    m_HasClaim = true;
                    GetLootedPanel()?.ShowLoot(rewards);
                });
                foreach (var loot in rewards)
                {
                    if (PaidDiamondWallet.IsDiamond(loot.ItemLoot as ItemConfig))
                    {
                        var wallet = Player.Instance.CurrencyControl;
                        wallet.StageLocalDiamondBalance(checked(wallet.LocalDiamonds + loot.Amount));
                    }
                    else loot.DirectTakeLoot();
                }
            });
        }

        public void DeleteMail()
        {
            m_State = MailState.Delete;
            UpdateState();
        }

        private void UpdateState()
        {
            UnityService.Instance.SaveData(STATEKEY, (int)m_State);
        }
    }
}
