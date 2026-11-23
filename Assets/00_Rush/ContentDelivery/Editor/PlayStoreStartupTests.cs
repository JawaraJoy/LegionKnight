#if UNITY_EDITOR
using System;
using Google.Play.AppUpdate;
using NUnit.Framework;
using Rush.ContentDelivery;

namespace Rush.Tests
{
    public sealed class PlayStoreStartupTests
    {
        private sealed class Client : IPlayStoreStartupClient
        {
            public bool CheckDone { get; set; } = true;
            public bool CheckSucceeded { get; set; } = true;
            public UpdateAvailability Availability { get; set; } = UpdateAvailability.UpdateNotAvailable;
            public AppUpdateStatus Status { get; set; }
            public bool ImmediateAllowed { get; set; } = true;
            public bool FlexibleAllowed { get; set; } = true;
            public bool FlowDone { get; set; }
            public bool InstallDone { get; set; }
            public bool InstallSucceeded { get; set; }
            public long DownloadedBytes { get; set; }
            public long TotalBytes { get; set; }
            public int Checks { get; private set; }
            public int Starts { get; private set; }
            public int Installs { get; private set; }
            public bool ImmediateRequested { get; private set; }
            public void Check() => Checks++;
            public void Poll() { }
            public void StartUpdate(bool immediate) { Starts++; ImmediateRequested = immediate; }
            public void Install() => Installs++;
        }
        private Client m_Client;
        private PlayStoreStartupCheckpoint m_Checkpoint;
        private double m_Now;
        private PlayStoreStartupGate Gate => new(m_Client, m_Checkpoint, true, 30, () => m_Now);

        [SetUp] public void Before()
        {
            m_Client = new Client();
            m_Checkpoint = new PlayStoreStartupCheckpoint();
            m_Now = 0;
        }

        [Test] public void PendingPlayCheckDoesNotReleaseCcd()
        {
            m_Client.CheckDone = false;
            var gate = Gate; var run = gate.Run(null);
            Assert.That(run.MoveNext(), Is.True);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Checking));
            Assert.That(gate.IsReady || m_Checkpoint.IsReady, Is.False);
            m_Client.CheckDone = true;
            Assert.That(run.MoveNext(), Is.False);
            Assert.That(gate.IsReady && m_Checkpoint.IsReady, Is.True);
            Assert.That(m_Client.Checks, Is.EqualTo(1));
        }

        [Test] public void NoUpdateReleasesCcdWithoutAnUpdateRequest()
        {
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.IsReady, Is.True);
            Assert.That(m_Client.Starts + m_Client.Installs, Is.Zero);
        }

        [Test] public void CcdRetryReusesACompletedPlayCheck()
        {
            Assert.That(Gate.Run(null).MoveNext(), Is.False);
            var retry = Gate;
            Assert.That(retry.Run(null).MoveNext(), Is.False);
            Assert.That(retry.IsReady, Is.True);
            Assert.That(m_Client.Checks, Is.EqualTo(1));
            m_Checkpoint.Reset();
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void OnlyTheInitialLegacyCheckIsSkipped()
        {
            Assert.That(Gate.Run(null).MoveNext(), Is.False);
            Assert.That(m_Checkpoint.CanSkipLegacyCheck, Is.True);
            m_Checkpoint.ConsumeLegacyCheck();
            Assert.That(m_Checkpoint.CanSkipLegacyCheck, Is.False);
            Assert.That(m_Checkpoint.IsReady, Is.True);
            m_Checkpoint.Reset();
            Assert.That(m_Checkpoint.IsReady || m_Checkpoint.CanSkipLegacyCheck, Is.False);
        }

        [Test] public void CheckFailureNeverMarksTheApplicationUpToDate()
        {
            m_Client.CheckSucceeded = false;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Failed));
            Assert.That(m_Checkpoint.IsReady, Is.False);
            Assert.That(gate.Error, Is.Not.Empty);
        }

        [Test] public void StalledCheckOffersRetryWithoutStartingCcd()
        {
            m_Client.CheckDone = false;
            var gate = Gate; var run = gate.Run(null);
            Assert.That(run.MoveNext(), Is.True);
            m_Now = 31;
            Assert.That(run.MoveNext(), Is.False);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Failed));
            Assert.That(m_Checkpoint.IsReady, Is.False);
            Assert.That(m_Client.Starts, Is.Zero);
        }

        [Test] public void FullDownloadProgressIsNotInstallationCompletion()
        {
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            m_Client.Status = AppUpdateStatus.Downloading;
            m_Client.DownloadedBytes = m_Client.TotalBytes = 1000;
            var gate = Gate; var run = gate.Run(null);
            Assert.That(run.MoveNext(), Is.True);
            Assert.That(gate.IsReady || m_Checkpoint.IsReady, Is.False);
            Assert.That(m_Client.Installs, Is.Zero);
            m_Client.Status = AppUpdateStatus.Downloaded;
            m_Client.FlowDone = true;
            Assert.That(run.MoveNext(), Is.True);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Installing));
            Assert.That(m_Client.Installs, Is.EqualTo(1));
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void PreviouslyDownloadedUpdateInstallsBeforeCcd()
        {
            m_Client.Status = AppUpdateStatus.Downloaded;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.True);
            Assert.That(m_Client.Installs, Is.EqualTo(1));
            Assert.That(m_Client.Starts, Is.Zero);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void ExistingFlexibleDownloadIsMonitoredWithoutChangingItsMode()
        {
            m_Client.Status = AppUpdateStatus.Downloading;
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.True);
            Assert.That(m_Client.ImmediateRequested, Is.False);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void InterruptedImmediateUpdateResumesBeforeCcd()
        {
            m_Client.Status = AppUpdateStatus.Downloading;
            m_Client.Availability = UpdateAvailability.DeveloperTriggeredUpdateInProgress;
            m_Client.ImmediateAllowed = false;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.True);
            Assert.That(m_Client.ImmediateRequested, Is.True);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [TestCase(AppUpdateStatus.Canceled)]
        [TestCase(AppUpdateStatus.Failed)]
        [TestCase(AppUpdateStatus.Unknown)]
        public void UnfinishedUpdateCannotReleaseCcd(AppUpdateStatus status)
        {
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            m_Client.Status = status;
            m_Client.FlowDone = true;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Failed));
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void InstallFailureOffersRetryAndKeepsCcdBlocked()
        {
            m_Client.Status = AppUpdateStatus.Downloaded;
            m_Client.InstallDone = true;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Failed));
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void InstallAcknowledgementStillRequiresANewApplicationProcess()
        {
            m_Client.Status = AppUpdateStatus.Downloaded;
            m_Client.InstallDone = m_Client.InstallSucceeded = true;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.NeedsRestart, Is.True);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [TestCase(AppUpdateStatus.Installing)]
        [TestCase(AppUpdateStatus.Installed)]
        public void AnUpdateFlowNeverLoadsCcdInTheOldProcessAfterInstall(AppUpdateStatus status)
        {
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            m_Client.Status = status;
            m_Client.FlowDone = true;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.NeedsRestart, Is.True);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void ANewProcessWithAnInstalledCurrentVersionCanContinue()
        {
            m_Client.Status = AppUpdateStatus.Installed;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.IsReady, Is.True);
        }

        [Test] public void AllowedFlexibleFlowCanReplaceAnUnavailableImmediateFlow()
        {
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            m_Client.ImmediateAllowed = false;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.True);
            Assert.That(m_Client.ImmediateRequested, Is.False);
            Assert.That(m_Checkpoint.IsReady, Is.False);
        }

        [Test] public void NoAllowedUpdateTypeDoesNotStartCcd()
        {
            m_Client.Availability = UpdateAvailability.UpdateAvailable;
            m_Client.ImmediateAllowed = m_Client.FlexibleAllowed = false;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.Phase, Is.EqualTo(PlayStoreStartupPhase.Failed));
            Assert.That(m_Client.Starts, Is.Zero);
        }

        [Test] public void UnknownAvailabilityIsNotTreatedAsUpToDate()
        {
            m_Client.Availability = UpdateAvailability.Unknown;
            var gate = Gate;
            Assert.That(gate.Run(null).MoveNext(), Is.False);
            Assert.That(gate.IsReady || m_Checkpoint.IsReady, Is.False);
        }
    }
}
#endif