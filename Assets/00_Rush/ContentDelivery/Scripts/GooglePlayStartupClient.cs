#if UNITY_ANDROID
using System;
using Google.Play.AppUpdate;
using Google.Play.Common;
using UnityEngine;

namespace Rush.ContentDelivery
{
    public sealed class GooglePlayStartupClient : IPlayStoreStartupClient
    {
        private enum Operation { None, Check, Update, Monitor, Install }
        private const double c_MonitorInterval = 1d;
        private Operation m_Operation;
        private AppUpdateManager m_Manager;
        private AppUpdateInfo m_Info;
        private PlayAsyncOperation<AppUpdateInfo, AppUpdateErrorCode> m_Check;
        private AppUpdateRequest m_Request;
        private PlayAsyncOperation<VoidResult, AppUpdateErrorCode> m_Install;
        private bool m_CheckDone, m_CheckSucceeded, m_FlowDone, m_InstallDone, m_InstallSucceeded;
        private bool m_ImmediateAllowed, m_FlexibleAllowed;
        private UpdateAvailability m_Availability;
        private AppUpdateStatus m_Status;
        private long m_DownloadedBytes, m_TotalBytes;
        private double m_NextQuery;
        public bool CheckDone => m_CheckDone;
        public bool CheckSucceeded => m_CheckSucceeded;
        public UpdateAvailability Availability => m_Availability;
        public AppUpdateStatus Status => m_Status;
        public bool ImmediateAllowed => m_ImmediateAllowed;
        public bool FlexibleAllowed => m_FlexibleAllowed;
        public bool FlowDone => m_FlowDone;
        public bool InstallDone => m_InstallDone;
        public bool InstallSucceeded => m_InstallSucceeded;
        public long DownloadedBytes => m_DownloadedBytes;
        public long TotalBytes => m_TotalBytes;

        public void Check()
        {
            m_Operation = Operation.Check;
            try { m_Manager = new AppUpdateManager(); m_Check = m_Manager.GetAppUpdateInfo(); }
            catch (Exception error) { FailInternal(error.GetType().Name); }
        }

        public void StartUpdate(bool immediate)
        {
            try
            {
                if (!immediate && (m_Status == AppUpdateStatus.Pending || m_Status == AppUpdateStatus.Downloading))
                {
                    // A flexible download can outlive the process. Observe it instead
                    // of requesting a second update flow (ErrorUpdateInProgress).
                    m_Operation = Operation.Monitor;
                    m_Check = null;
                    m_NextQuery = 0;
                    return;
                }
                m_Operation = Operation.Update;
                var options = immediate ? AppUpdateOptions.ImmediateAppUpdateOptions() : AppUpdateOptions.FlexibleAppUpdateOptions();
                m_Request = m_Manager.StartUpdate(m_Info, options);
            }
            catch (Exception error) { FailInternal(error.GetType().Name); }
        }

        public void Install()
        {
            m_Operation = Operation.Install;
            try { m_Install = m_Manager.CompleteUpdate(); }
            catch (Exception error) { FailInternal(error.GetType().Name); }
        }

        public void Poll()
        {
            try
            {
                switch (m_Operation)
                {
                    case Operation.Check:
                        if (!m_Check.IsDone) return;
                        m_CheckDone = true;
                        m_CheckSucceeded = m_Check.IsSuccessful;
                        if (m_CheckSucceeded) { m_Info = m_Check.GetResult(); RefreshInfoInternal(); }
                        else Debug.LogWarning("Google Play update check failed (" + m_Check.Error + ").");
                        m_Operation = Operation.None;
                        break;
                    case Operation.Update:
                        m_Status = m_Request.Status;
                        m_DownloadedBytes = (long)Math.Min(m_Request.BytesDownloaded, (ulong)long.MaxValue);
                        m_TotalBytes = (long)Math.Min(m_Request.TotalBytesToDownload, (ulong)long.MaxValue);
                        m_FlowDone = m_Request.IsDone;
                        if (m_FlowDone) m_Operation = Operation.None;
                        break;
                    case Operation.Monitor:
                        if (m_Check == null)
                        {
                            if (Time.realtimeSinceStartupAsDouble < m_NextQuery) return;
                            m_Check = m_Manager.GetAppUpdateInfo();
                            return;
                        }
                        if (!m_Check.IsDone) return;
                        if (!m_Check.IsSuccessful) { FailInternal(m_Check.Error.ToString()); return; }
                        m_Info = m_Check.GetResult();
                        RefreshInfoInternal();
                        m_Check = null;
                        m_NextQuery = Time.realtimeSinceStartupAsDouble + c_MonitorInterval;
                        m_FlowDone = m_Status != AppUpdateStatus.Pending && m_Status != AppUpdateStatus.Downloading;
                        if (m_FlowDone) m_Operation = Operation.None;
                        break;
                    case Operation.Install:
                        if (!m_Install.IsDone) return;
                        m_InstallDone = true;
                        m_InstallSucceeded = m_Install.IsSuccessful;
                        m_Operation = Operation.None;
                        break;
                }
            }
            catch (Exception error) { FailInternal(error.GetType().Name); }
        }

        private void RefreshInfoInternal()
        {
            m_Availability = m_Info.UpdateAvailability;
            m_Status = m_Info.AppUpdateStatus;
            m_ImmediateAllowed = m_Info.IsUpdateTypeAllowed(AppUpdateOptions.ImmediateAppUpdateOptions());
            m_FlexibleAllowed = m_Info.IsUpdateTypeAllowed(AppUpdateOptions.FlexibleAppUpdateOptions());
            m_DownloadedBytes = (long)Math.Min(m_Info.BytesDownloaded, (ulong)long.MaxValue);
            m_TotalBytes = (long)Math.Min(m_Info.TotalBytesToDownload, (ulong)long.MaxValue);
        }

        private void FailInternal(string reason)
        {
            Debug.LogWarning("Google Play startup update failed (" + reason + ").");
            if (m_Operation == Operation.Check) { m_CheckDone = true; m_CheckSucceeded = false; }
            else if (m_Operation == Operation.Install) { m_InstallDone = true; m_InstallSucceeded = false; }
            else { m_FlowDone = true; m_Status = AppUpdateStatus.Failed; }
            m_Operation = Operation.None;
        }
    }
}
#endif