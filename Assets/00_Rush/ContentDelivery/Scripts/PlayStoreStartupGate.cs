using System;
using System.Collections;
using Google.Play.AppUpdate;

namespace Rush.ContentDelivery
{
    public enum PlayStoreStartupPhase { Idle, Checking, Updating, Installing, RestartRequired, Ready, Failed }

    public interface IPlayStoreStartupClient
    {
        bool CheckDone { get; }
        bool CheckSucceeded { get; }
        UpdateAvailability Availability { get; }
        AppUpdateStatus Status { get; }
        bool ImmediateAllowed { get; }
        bool FlexibleAllowed { get; }
        bool FlowDone { get; }
        bool InstallDone { get; }
        bool InstallSucceeded { get; }
        long DownloadedBytes { get; }
        long TotalBytes { get; }
        void Check();
        void Poll();
        void StartUpdate(bool immediate);
        void Install();
    }

    public sealed class PlayStoreStartupCheckpoint
    {
        private static readonly PlayStoreStartupCheckpoint s_Shared = new();
        private bool m_Ready, m_LegacyCheckConsumed;
        public static PlayStoreStartupCheckpoint Shared => s_Shared;
        public bool IsReady => m_Ready;
        public bool CanSkipLegacyCheck => m_Ready && !m_LegacyCheckConsumed;
        public void Reset() { m_Ready = false; m_LegacyCheckConsumed = false; }
        public void ConsumeLegacyCheck() => m_LegacyCheckConsumed = true;
        public void Complete() => m_Ready = true;
    }

    public sealed class PlayStoreStartupGate
    {
        private const string c_CheckFailure = "Could not check for app updates.\nCheck your connection and tap Retry.";
        private const string c_Canceled = "The app update was canceled.\nUpdate AetherJump to continue.";
        private const string c_UpdateFailure = "Could not finish the app update.\nTap Retry to check Google Play again.";
        private const string c_InstallFailure = "Could not install the app update.\nTap Retry to finish updating AetherJump.";
        private const string c_Unavailable = "The app update is not available right now.\nTry again shortly.";
        private readonly IPlayStoreStartupClient m_Client;
        private readonly PlayStoreStartupCheckpoint m_Checkpoint;
        private readonly bool m_Immediate;
        private readonly double m_CheckTimeout;
        private readonly Func<double> m_Clock;
        private PlayStoreStartupPhase m_Phase;
        private string m_Error;
        public PlayStoreStartupPhase Phase => m_Phase;
        public string Error => m_Error;
        public bool IsReady => m_Phase == PlayStoreStartupPhase.Ready;
        public bool NeedsRestart => m_Phase == PlayStoreStartupPhase.RestartRequired;
        public long DownloadedBytes => m_Client.DownloadedBytes;
        public long TotalBytes => m_Client.TotalBytes;

        public PlayStoreStartupGate(IPlayStoreStartupClient client, PlayStoreStartupCheckpoint checkpoint,
            bool immediate, double checkTimeout, Func<double> clock)
        {
            m_Client = client ?? throw new ArgumentNullException(nameof(client));
            m_Checkpoint = checkpoint ?? throw new ArgumentNullException(nameof(checkpoint));
            m_Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (checkTimeout <= 0) throw new ArgumentOutOfRangeException(nameof(checkTimeout));
            m_Immediate = immediate;
            m_CheckTimeout = checkTimeout;
        }

        public IEnumerator Run(Action<PlayStoreStartupGate> changed)
        {
            if (m_Checkpoint.IsReady) { SetPhaseInternal(PlayStoreStartupPhase.Ready, changed); yield break; }
            SetPhaseInternal(PlayStoreStartupPhase.Checking, changed);
            m_Client.Check();
            double deadline = m_Clock() + m_CheckTimeout;
            while (!m_Client.CheckDone)
            {
                m_Client.Poll();
                if (m_Client.CheckDone) break;
                if (m_Clock() >= deadline) { FailInternal(c_CheckFailure, changed); yield break; }
                yield return null;
            }
            if (!m_Client.CheckSucceeded) { FailInternal(c_CheckFailure, changed); yield break; }

            bool resumeDownload = m_Client.Status == AppUpdateStatus.Pending || m_Client.Status == AppUpdateStatus.Downloading;
            bool resumeImmediate = m_Client.Availability == UpdateAvailability.DeveloperTriggeredUpdateInProgress;
            if (m_Client.Status == AppUpdateStatus.Installing)
            { SetPhaseInternal(PlayStoreStartupPhase.RestartRequired, changed); yield break; }
            if (m_Client.Status != AppUpdateStatus.Downloaded)
            {
                if (!resumeDownload && !resumeImmediate && m_Client.Availability == UpdateAvailability.UpdateNotAvailable)
                {
                    m_Checkpoint.Complete();
                    SetPhaseInternal(PlayStoreStartupPhase.Ready, changed);
                    yield break;
                }
                if (!resumeDownload && !resumeImmediate && m_Client.Availability != UpdateAvailability.UpdateAvailable)
                { FailInternal(c_CheckFailure, changed); yield break; }
                bool immediate = resumeImmediate || (!resumeDownload && m_Immediate);
                if (!resumeImmediate && !resumeDownload)
                {
                    if (immediate && !m_Client.ImmediateAllowed && m_Client.FlexibleAllowed) immediate = false;
                    else if (!immediate && !m_Client.FlexibleAllowed && m_Client.ImmediateAllowed) immediate = true;
                    if (immediate ? !m_Client.ImmediateAllowed : !m_Client.FlexibleAllowed)
                    { FailInternal(c_Unavailable, changed); yield break; }
                }
                m_Client.StartUpdate(immediate);
                SetPhaseInternal(PlayStoreStartupPhase.Updating, changed);
                while (!m_Client.FlowDone)
                {
                    m_Client.Poll();
                    changed?.Invoke(this);
                    if (!m_Client.FlowDone) yield return null;
                }
                if (m_Client.Status == AppUpdateStatus.Canceled) { FailInternal(c_Canceled, changed); yield break; }
                if (m_Client.Status == AppUpdateStatus.Installing || m_Client.Status == AppUpdateStatus.Installed)
                { SetPhaseInternal(PlayStoreStartupPhase.RestartRequired, changed); yield break; }
                if (m_Client.Status != AppUpdateStatus.Downloaded) { FailInternal(c_UpdateFailure, changed); yield break; }
            }
            // A completed download is not permission to load old CCD content.
            // Successful installation restarts the app; only its next check can release CCD.
            m_Client.Install();
            SetPhaseInternal(PlayStoreStartupPhase.Installing, changed);
            while (!m_Client.InstallDone)
            {
                m_Client.Poll();
                if (!m_Client.InstallDone) yield return null;
            }
            if (!m_Client.InstallSucceeded) { FailInternal(c_InstallFailure, changed); yield break; }
            SetPhaseInternal(PlayStoreStartupPhase.RestartRequired, changed);
        }

        private void FailInternal(string error, Action<PlayStoreStartupGate> changed)
        {
            m_Error = error;
            SetPhaseInternal(PlayStoreStartupPhase.Failed, changed);
        }
        private void SetPhaseInternal(PlayStoreStartupPhase phase, Action<PlayStoreStartupGate> changed)
        {
            m_Phase = phase;
            changed?.Invoke(this);
        }
    }
}