#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Rush.ContentDelivery;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rush.Editor.ContentDelivery
{
    /// <summary>Publishes and verifies CCD before arming the user's manual player build.</summary>
    public sealed class CcdManualDelivery
    {
        [Serializable] private sealed class PlanField
        {
            [SerializeField] internal string m_ContentVersion;
            [SerializeField] internal string m_Compatibility;
            [SerializeField] internal int m_VersionCode;
            [SerializeField] internal string m_VerifiedContent;
            [SerializeField] internal string m_BuildInputsSha256;
            [SerializeField] internal string m_Publication;
            [SerializeField] internal string m_VerifiedUtc;
        }
        private const string c_PlanPath = "Library/AetherJumpManualDelivery/plan.json";
        private const string c_StatusPath = "Logs/CCD/manual-delivery-status.txt";
        private const string c_ReceiptName = "manual-delivery.json";
        private const string c_PublicationName = "publication-checkpoint.json";
        private static readonly CcdManualDelivery s_Shared = new();
        private Dictionary<string, byte[]> m_Fonts;
        private BuildReport m_Report;
        private PlanField m_Plan;
        private bool m_Recorded;
        private bool m_Publishing;
        public static CcdManualDelivery Shared => s_Shared;
        public bool IsBusy => m_Report != null || m_Publishing;

        public Task Prepare(string version, int versionCode) => PrepareInternal(version, versionCode);
        public void Begin(BuildReport report) => BeginInternal(report);
        public void Finish(BuildReport report) => FinishInternal(report);

        private async Task PrepareInternal(string version, int versionCode)
        {
            if (IsBusy || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Wait for the Editor and manual delivery to finish.");
            m_Publishing = true;
            EditorApplication.update += PumpInternal;
            try
            {
                // Old plans, including plans from before the public-verification guard, cannot arm a build.
                if (File.Exists(c_PlanPath)) File.Delete(c_PlanPath);
                SetStatusInternal("Not ready for Build: publishing and verifying the frozen CCD baseline first. Keep Unity open.");
                var workflow = new CcdUpdateWorkflow();
                ValidateBaselineInternal(workflow, version, versionCode);
                var folder = "ServerData/CCD/" + version;
                var android = Path.Combine(folder, "Android");
                var frozen = new CcdPreparedBaselineReceipt(version, workflow.Policy.CompatibilityId, versionCode);
                string content = frozen.Capture(android);
                string buildInputs = BuildInputsDigestInternal();
                var manifest = File.ReadAllBytes(Path.Combine(android, "content.json"));
                var checkpoint = new CcdPublicationCheckpoint(version, workflow.Policy.CompatibilityId, ContentReleaseManifest.Digest(manifest));
                var markerPath = Path.Combine(folder, c_PublicationName);
                string marker = File.Exists(markerPath) ? File.ReadAllText(markerPath) : null;
                var verifier = new CcdPublicVerifier();
                string catalogUrl = workflow.Policy.CatalogUrl(version);
                string baseUrl = catalogUrl.Substring(0, catalogUrl.LastIndexOf('/') + 1);
                string publication = await checkpoint.Complete(marker,
                    () => workflow.PublishPreparedPlayerBaseline(version, versionCode),
                    json => StoreJsonInternal(markerPath, json), async () =>
                    {
                        foreach (var file in PayloadFilesInternal(android))
                        {
                            SetStatusInternal("Not ready for Build: verifying public CCD " + file.Name);
                            await verifier.Verify(baseUrl + Uri.EscapeDataString(file.Name), File.ReadAllBytes(file.FullName));
                        }
                        SetStatusInternal("Not ready for Build: verifying the public CCD compatibility channel.");
                        await verifier.Verify(workflow.Policy.ManifestUrl, manifest);
                    });
                // Reject edits or rebuilt catalogs made while the asynchronous upload was running.
                ValidateBaselineInternal(workflow, version, versionCode);
                frozen.Validate(content, android);
                if (buildInputs != BuildInputsDigestInternal())
                    throw new InvalidOperationException("Addressables build inputs changed during CCD preparation. Prepare again.");
                var plan = new PlanField
                {
                    m_ContentVersion = version, m_Compatibility = workflow.Policy.CompatibilityId, m_VersionCode = versionCode,
                    m_VerifiedContent = content, m_BuildInputsSha256 = buildInputs, m_Publication = publication,
                    m_VerifiedUtc = DateTime.UtcNow.ToString("o")
                };
                string json = JsonUtility.ToJson(plan, true);
                StoreJsonInternal(Path.Combine(folder, "prebuild-readiness.json"), json);
                StoreJsonInternal(c_PlanPath, json);
                SetStatusInternal("Ready for user Build: all public CCD files and the compatibility channel verified. Enter keystore passwords and press Build. AAB size will be checked after the actual build.");
            }
            catch (Exception error) { FailInternal(error); throw; }
            finally { EditorApplication.update -= PumpInternal; m_Publishing = false; }
        }

        private void ValidateBaselineInternal(CcdUpdateWorkflow workflow, string version, int versionCode)
        {
            workflow.ValidatePlayerBuild();
            workflow.ValidatePreparedContent(version);
            if (workflow.Policy.BaselineVersion != version || PlayerSettings.Android.bundleVersionCode != versionCode)
                throw new InvalidOperationException("Manual delivery must use the prepared player baseline and version code.");
            string catalogUrl = workflow.Policy.CatalogUrl(version);
            new CcdEmbeddedBaselineCheck().Validate("Library/com.unity.addressables/aa/Android",
                "ServerData/CCD/" + version + "/Android", version,
                catalogUrl.Substring(0, catalogUrl.Length - ".bin".Length) + ".hash");
        }

        private void ValidatePlanInternal(PlanField plan, CcdUpdateWorkflow workflow)
        {
            if (plan == null || string.IsNullOrEmpty(plan.m_VerifiedUtc) || string.IsNullOrEmpty(plan.m_Publication) ||
                string.IsNullOrEmpty(plan.m_VerifiedContent) || string.IsNullOrEmpty(plan.m_BuildInputsSha256))
                throw new BuildFailedException("CCD has not been published and publicly verified. Run and await CcdManualDelivery.Shared.Prepare before Build.");
            ValidateBaselineInternal(workflow, plan.m_ContentVersion, plan.m_VersionCode);
            if (plan.m_Compatibility != workflow.Policy.CompatibilityId)
                throw new BuildFailedException("Prepare manual CCD delivery for this compatibility line first.");
            new CcdPreparedBaselineReceipt(plan.m_ContentVersion, plan.m_Compatibility, plan.m_VersionCode)
                .Validate(plan.m_VerifiedContent, "ServerData/CCD/" + plan.m_ContentVersion + "/Android");
            if (plan.m_BuildInputsSha256 != BuildInputsDigestInternal())
                throw new BuildFailedException("The embedded Addressables catalog or configuration changed after public verification. Prepare again before Build.");
        }

        private void BeginInternal(BuildReport report)
        {
            if (IsBusy) throw new BuildFailedException("Wait for CCD preparation to finish before starting a build.");
            if (!File.Exists(c_PlanPath))
                throw new BuildFailedException("Publish and publicly verify the prepared CCD baseline before Build.");
            var plan = JsonUtility.FromJson<PlanField>(File.ReadAllText(c_PlanPath));
            var workflow = new CcdUpdateWorkflow();
            ValidatePlanInternal(plan, workflow);
            m_Plan = plan;
            m_Fonts = workflow.SourceFonts;
            m_Report = report;
            m_Recorded = false;
            EditorApplication.update += ObserveBuildInternal;
            SetStatusInternal("Building AAB requested by the user. CCD was already published and verified; actual AAB size is checked after Build.");
        }

        private void FinishInternal(BuildReport report)
        {
            if (m_Report != null && m_Report.summary.outputPath == report.summary.outputPath) m_Recorded = true;
        }

        private void ObserveBuildInternal()
        {
            if (BuildPipeline.isBuildingPlayer) return;
            EditorApplication.update -= ObserveBuildInternal;
            var report = m_Report;
            m_Report = null;
            try
            {
                new CcdUpdateWorkflow().RestoreSourceFonts(m_Fonts);
                m_Fonts = null;
                if (!m_Recorded || report == null || report.summary.result != BuildResult.Succeeded)
                {
                    SetStatusInternal("Build did not succeed. Published CCD, previous AAB and baselines were retained; the new AAB is not ready for distribution.");
                    return;
                }
                CompleteDeliveryInternal(report.summary.outputPath);
            }
            catch (Exception error) { FailInternal(error); }
        }

        private void CompleteDeliveryInternal(string outputPath)
        {
            var workflow = new CcdUpdateWorkflow();
            ValidatePlanInternal(m_Plan, workflow);
            workflow.RecordPlayerBuild(outputPath);
            workflow.ValidateCandidate(m_Plan.m_ContentVersion, workflow.Policy.Channel);
            var folder = "ServerData/CCD/" + m_Plan.m_ContentVersion;
            var files = PayloadFilesInternal(Path.Combine(folder, "Android"));
            var aab = new FileInfo(outputPath);
            var data = new
            {
                status = "Ready", versionCode = m_Plan.m_VersionCode, contentVersion = m_Plan.m_ContentVersion,
                compatibility = m_Plan.m_Compatibility, aab = aab.FullName, bytes = aab.Length,
                sha256 = ContentReleaseManifest.Digest(File.ReadAllBytes(aab.FullName)),
                contentStateSHA256 = ContentReleaseManifest.Digest(File.ReadAllBytes(Path.Combine(folder, "addressables_content_state.bin"))),
                manifestSha256 = ContentReleaseManifest.Digest(File.ReadAllBytes(Path.Combine(folder, "Android/content.json"))),
                ccdFiles = files.Length, ccdBytes = files.Sum(f => f.Length), publication = m_Plan.m_Publication,
                publicVerifiedUtc = m_Plan.m_VerifiedUtc, completedUtc = DateTime.UtcNow.ToString("o"),
                cleanup = "Temporary in-memory font copies released. Existing binaries, symbols and CCD baselines retained until their continued use can be checked."
            };
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented);
            StoreJsonInternal(Path.Combine(folder, c_ReceiptName), json);
            StoreJsonInternal(Path.Combine(folder, "frozen-baseline.json"), json);
            SetStatusInternal("Ready: AAB " + aab.Length + " bytes; all " + files.Length + " CCD files and the channel were verified before Build. " + aab.FullName);
            Debug.Log("AetherJump manual build is ready. See " + c_StatusPath);
        }

        private FileInfo[] PayloadFilesInternal(string folder) => new DirectoryInfo(folder).GetFiles()
            .Where(f => f.Extension == ".bundle" || f.Extension == ".bin" || f.Extension == ".hash" || f.Extension == ".json")
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        private string BuildInputsDigestInternal()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings.BuildAddressablesWithPlayerBuild != AddressableAssetSettings.PlayerBuildOption.DoNotBuildWithPlayer)
                throw new BuildFailedException("Use the frozen Addressables build; rebuilding content with the player would invalidate public CCD verification.");
            const string runtime = "Library/com.unity.addressables/aa/Android";
            if (!File.Exists(runtime + "/settings.json") || !File.Exists(runtime + "/catalog.bin"))
                throw new BuildFailedException("The frozen embedded Addressables settings/catalog are missing.");
            var files = Directory.GetFiles(runtime, "*", SearchOption.AllDirectories).ToList();
            files.AddRange(Directory.GetFiles(Path.GetDirectoryName(AssetDatabase.GetAssetPath(settings)), "*", SearchOption.AllDirectories));
            files.Add(CcdUpdateWorkflow.PolicyPath);
            files.Add("ProjectSettings/EditorBuildSettings.asset");
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null) files.Add(AssetDatabase.GetAssetPath(profile));
            var scenes = profile != null && profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes;
            foreach (var scene in scenes.Where(scene => scene.enabled))
                files.AddRange(AssetDatabase.GetDependencies(scene.path, true).Where(File.Exists));
            var lines = files.Distinct().OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => f.Replace('\\', '/') + ":" + ContentReleaseManifest.Digest(File.ReadAllBytes(f)));
            return ContentReleaseManifest.Digest(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
        }

        private void StoreJsonInternal(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var pending = path + ".tmp";
            File.WriteAllText(pending, json);
            if (File.Exists(path)) File.Replace(pending, path, null);
            else File.Move(pending, path);
        }
        private void PumpInternal() => EditorApplication.QueuePlayerLoopUpdate();
        private void SetStatusInternal(string message)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(c_StatusPath));
            File.WriteAllText(c_StatusPath, message);
        }
        private void FailInternal(Exception error)
        {
            string detail = error is CcdVerificationException ? error.Message : error.GetType().Name;
            SetStatusInternal("Not ready: delivery stopped (" + detail + "). Retained the AAB and CCD baselines. Complete CCD preparation before distributing.");
            Debug.LogError("AetherJump manual delivery stopped: " + error.Message);
            m_Fonts = null;
        }
    }
}
#endif
