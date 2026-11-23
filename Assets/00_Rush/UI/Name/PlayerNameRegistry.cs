using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LegionKnight;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using UnityEngine;
using UnityEngine.Scripting;

namespace Rush
{
    internal sealed class PlayerNameTakenException : Exception { }
    internal sealed class RenamePriceChangedException : Exception { }
    internal sealed class RenameBalanceException : Exception { }

    internal static class PlayerNameRegistry
    {
        internal const int PaidCost = 800;
        private const string c_Endpoint = "RenamePlayer";
        private const string c_PendingKey = "RenameTransactionV2_";
        private static readonly SemaphoreSlim s_Gate = new(1, 1);

        [Preserve]
        internal sealed class Offer
        {
            [Preserve] public string status, name;
            [Preserve] public int protocol, revision, cost, balance, charged;
            internal string Account { get; set; }
            internal bool Current => Account != null && Account == AccountId;
            internal bool Affordable => Current && (cost == 0 ||
                (Player.CurrentWallet != null && (long)balance + Player.CurrentWallet.LocalDiamonds >= cost));
        }

        [Serializable, Preserve]
        private sealed class Request
        {
            public string id, name;
            public int revision, transfer;
        }

        private static string AccountId => AuthenticationService.Instance.IsAuthorized ? AuthenticationService.Instance.PlayerId : null;
        private static string SignedInAccount => AccountId ?? throw new InvalidOperationException("Sign in to rename.");
        private static void CheckAccount(string id)
        {
            if (id != AccountId) throw new InvalidOperationException("The signed-in account changed.");
        }

        private static async Task<Offer> CallAsync(string id, string action, string payload)
        {
            var args = new Dictionary<string, object> { { "action", action }, { "name", payload ?? "" } };
            for (int attempt = 0; ; attempt++)
            {
                CheckAccount(id);
                var response = await CloudCodeService.Instance.CallEndpointAsync<Offer>(c_Endpoint, args);
                CheckAccount(id);
                if (response == null || response.protocol != 2) throw new InvalidOperationException("Rename service unavailable.");
                if (response.status != "retry" || attempt >= 2) { response.Account = id; return response; }
                await Task.Delay(300 * (attempt + 1));
            }
        }

        private static Request ReadPending(LocalSave save, string id)
        {
            string key = c_PendingKey + id;
            if (!save.HasData(key)) return null;
            var request = JsonUtility.FromJson<Request>(save.GetDataValue<string>(key) ?? "");
            if (request == null || !Guid.TryParseExact(request.id, "N", out _) || !Player.IsValidPlayerName(request.name))
                throw new InvalidOperationException("Could not read the pending rename.");
            return request;
        }

        private static async Task<Offer> SettleAsync(string id, LocalSave save, Request request)
        {
            if (request.transfer > 0)
            {
                var history = new IAPAccountHistory(true);
                await history.DepositRenameFundsAsync(id, request.id, request.transfer);
            }
            CheckAccount(id);
            var result = await CallAsync(id, "confirm", JsonUtility.ToJson(request));
            switch (result.status)
            {
                case "ok": case "unchanged": case "changed": case "funds": case "taken": case "invalid": break;
                default: throw new InvalidOperationException("Could not confirm the rename.");
            }
            if (request.revision > 0 && UnityService.Instance.IAPManager != null)
            {
                // Retain the journal if the wallet refresh fails. The server replays the same receipt.
                await UnityService.Instance.IAPManager.RefreshRankWalletAsync();
                CheckAccount(id);
            }
            save.ExecuteTransaction(() => save.DeleteData(c_PendingKey + id));
            return result;
        }

        private static async Task RecoverAsync(string id, LocalSave save)
        {
            var pending = ReadPending(save, id);
            if (pending != null) await SettleAsync(id, save, pending);
        }

        internal static async Task<Offer> QuoteAsync()
        {
            string id = SignedInAccount;
            await s_Gate.WaitAsync();
            try
            {
                CheckAccount(id);
                await RecoverAsync(id, UnityService.Instance.LocalSave);
                var result = await CallAsync(id, "quote", "");
                if (result.status != "ok" || result.revision < 0 || result.balance < 0 ||
                    result.cost != (result.revision == 0 ? 0 : PaidCost)) throw new InvalidOperationException("Price unavailable.");
                return result;
            }
            finally { s_Gate.Release(); }
        }

        internal static async Task<string> SyncAsync(string fallback)
        {
            string id = SignedInAccount;
            await s_Gate.WaitAsync();
            try
            {
                CheckAccount(id);
                await RecoverAsync(id, UnityService.Instance.LocalSave);
                var result = await CallAsync(id, "syncV2", fallback);
                if (result.status != "ok" || string.IsNullOrEmpty(result.name)) throw new InvalidOperationException("Name sync unavailable.");
                return result.name;
            }
            finally { s_Gate.Release(); }
        }

        // Older entry points may still set a first name. Paid edits need a price accepted in the dialog.
        internal static async Task<string> RenameAsync(string name)
        {
            var offer = await QuoteAsync();
            if (offer.cost != 0) throw new RenamePriceChangedException();
            return await ConfirmAsync(name, offer);
        }

        internal static async Task<string> ConfirmAsync(string name, Offer offer)
        {
            string id = SignedInAccount;
            if (offer == null || offer.Account != id) throw new RenamePriceChangedException();
            await s_Gate.WaitAsync();
            try
            {
                CheckAccount(id);
                var save = UnityService.Instance.LocalSave;
                var request = ReadPending(save, id);
                if (request != null && (request.name != name || request.revision != offer.revision))
                {
                    await SettleAsync(id, save, request);
                    throw new RenamePriceChangedException();
                }
                if (request == null)
                {
                    var fresh = await CallAsync(id, "quote", name);
                    if (fresh.status == "unchanged") return fresh.name;
                    if (fresh.status == "taken") throw new PlayerNameTakenException();
                    if (fresh.status == "invalid") throw new ArgumentException("Please choose another name.");
                    if (fresh.status != "ok") throw new InvalidOperationException("Could not verify the name.");
                    if (fresh.revision != offer.revision || fresh.cost != offer.cost) throw new RenamePriceChangedException();
                    int transfer = Math.Max(0, fresh.cost - fresh.balance);
                    var wallet = Player.CurrentWallet;
                    if (transfer > 0 && (wallet == null || wallet.LocalDiamonds < transfer)) throw new RenameBalanceException();
                    request = new Request { id = Guid.NewGuid().ToString("N"), name = name, revision = offer.revision, transfer = transfer };
                    save.ExecuteTransaction(() =>
                    {
                        if (transfer > 0) wallet.StageLocalDiamondBalance(wallet.LocalDiamonds - transfer);
                        save.SaveData(c_PendingKey + id, JsonUtility.ToJson(request));
                        if (!save.HasData(c_PendingKey + id)) throw new InvalidOperationException("Local save unavailable.");
                    });
                }
                var result = await SettleAsync(id, save, request);
                switch (result.status)
                {
                    case "ok": case "unchanged": return result.name;
                    case "taken": throw new PlayerNameTakenException();
                    case "invalid": throw new ArgumentException("Please choose another name.");
                    case "funds": throw new RenameBalanceException();
                    default: throw new RenamePriceChangedException();
                }
            }
            finally { s_Gate.Release(); }
        }
    }
}
