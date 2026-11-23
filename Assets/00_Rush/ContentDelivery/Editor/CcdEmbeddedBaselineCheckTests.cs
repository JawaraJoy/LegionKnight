#if UNITY_EDITOR
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Rush.Editor.ContentDelivery;

namespace Rush.Tests
{
    public sealed class CcdEmbeddedBaselineCheckTests
    {
        private const string c_Version = "release-012-v285-test";
        private const string c_RemoteUrl = "https://test.client-api.unity3dusercontent.com/release_by_badge/release-012-v285-test/entry_by_path/content/?path=Android/catalog_release-012-v285-test.hash";
        private const string c_TestRoot = "RushCcdEmbeddedTests";
        private string m_Temporary;
        private string m_Runtime;
        private string m_Android;
        private JObject m_Settings;
        private CcdEmbeddedBaselineCheck m_Check;

        [SetUp]
        public void Before()
        {
            m_Temporary = Path.Combine(Path.GetTempPath(), c_TestRoot, Guid.NewGuid().ToString("N"));
            m_Runtime = Path.Combine(m_Temporary, "runtime");
            m_Android = Path.Combine(m_Temporary, "Android");
            Directory.CreateDirectory(m_Runtime);
            Directory.CreateDirectory(m_Android);
            File.WriteAllBytes(Path.Combine(m_Runtime, "catalog.bin"), new byte[] { 1, 2, 3, 4, 5 });
            File.Copy(Path.Combine(m_Runtime, "catalog.bin"), Path.Combine(m_Android, "catalog_" + c_Version + ".bin"));
            File.WriteAllText(Path.Combine(m_Runtime, "catalog.hash"), new string('a', 32));
            File.Copy(Path.Combine(m_Runtime, "catalog.hash"), Path.Combine(m_Android, "catalog_" + c_Version + ".hash"));
            m_Settings = JObject.Parse("{\"m_buildTarget\":\"Android\",\"m_DisableCatalogUpdateOnStart\":true,\"m_IsLocalCatalogInBundle\":false,\"m_CatalogLocations\":[]}");
            var locations = (JArray)m_Settings["m_CatalogLocations"];
            locations.Add(new JObject
            {
                ["m_Keys"] = new JArray("AddressablesMainContentCatalogRemoteHash"),
                ["m_InternalId"] = c_RemoteUrl,
                ["m_Provider"] = "UnityEngine.ResourceManagement.ResourceProviders.TextDataProvider",
                ["m_Dependencies"] = new JArray()
            });
            locations.Add(new JObject
            {
                ["m_Keys"] = new JArray("AddressablesMainContentCatalogLocalHash"),
                ["m_InternalId"] = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}/catalog.hash",
                ["m_Provider"] = "UnityEngine.ResourceManagement.ResourceProviders.TextDataProvider",
                ["m_Dependencies"] = new JArray()
            });
            locations.Add(new JObject
            {
                ["m_Keys"] = new JArray("AddressablesMainContentCatalog"),
                ["m_InternalId"] = "{UnityEngine.AddressableAssets.Addressables.RuntimePath}/catalog.bin",
                ["m_Provider"] = "UnityEngine.AddressableAssets.ResourceProviders.ContentCatalogProvider",
                ["m_Dependencies"] = new JArray("AddressablesMainContentCatalogRemoteHash", "AddressablesMainContentCatalogLocalHash")
            });
            m_Check = new CcdEmbeddedBaselineCheck();
            WriteSettingsInternal();
        }

        [TearDown]
        public void After()
        {
            if (string.IsNullOrEmpty(m_Temporary)) return;
            string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), c_TestRoot)) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(m_Temporary);
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected test directory.");
            if (!Directory.Exists(target)) return;
            if ((new DirectoryInfo(root).Attributes & FileAttributes.ReparsePoint) != 0 ||
                (new DirectoryInfo(target).Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Unexpected test directory link.");
            foreach (string directory in Directory.GetDirectories(target, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("Unexpected nested directory link.");
            Directory.Delete(target, true);
        }

        [Test] public void CorrectEmbeddedBaselinePasses() => Assert.DoesNotThrow(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));

        [TestCase("runtime/catalog.bin")]
        [TestCase("runtime/catalog.hash")]
        [TestCase("Android/catalog_" + c_Version + ".bin")]
        [TestCase("Android/catalog_" + c_Version + ".hash")]
        public void SameLengthCatalogOrHashChangesAreRejected(string relativePath)
        {
            var path = Path.Combine(m_Temporary, relativePath);
            var bytes = File.ReadAllBytes(path); bytes[0] ^= 1; File.WriteAllBytes(path, bytes);
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [TestCase("runtime/catalog.bin")]
        [TestCase("runtime/catalog.hash")]
        [TestCase("runtime/settings.json")]
        [TestCase("Android/catalog_" + c_Version + ".bin")]
        [TestCase("Android/catalog_" + c_Version + ".hash")]
        public void MissingFilesAreRejected(string relativePath)
        {
            File.Delete(Path.Combine(m_Temporary, relativePath));
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [TestCase("StandaloneWindows64")]
        [TestCase("android")]
        public void WrongBuildTargetIsRejected(string target)
        {
            m_Settings["m_buildTarget"] = target; WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [TestCase("m_DisableCatalogUpdateOnStart", false)]
        [TestCase("m_IsLocalCatalogInBundle", true)]
        public void UnfrozenCatalogSettingsAreRejected(string property, bool value)
        {
            m_Settings[property] = value; WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [TestCase("m_buildTarget")]
        [TestCase("m_DisableCatalogUpdateOnStart")]
        [TestCase("m_IsLocalCatalogInBundle")]
        [TestCase("m_CatalogLocations")]
        public void MissingRequiredSettingsAreRejected(string property)
        {
            m_Settings.Remove(property); WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [Test] public void WrongRemoteHashUrlIsRejected()
        {
            m_Settings["m_CatalogLocations"][0]["m_InternalId"] = c_RemoteUrl + "-wrong"; WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [Test] public void MissingRemoteHashKeyIsRejected()
        {
            ((JArray)m_Settings["m_CatalogLocations"]).RemoveAt(0); WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [Test] public void DuplicateRemoteHashLocationsAreRejected()
        {
            var locations = (JArray)m_Settings["m_CatalogLocations"]; locations.Add(locations[0].DeepClone()); WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [Test] public void DuplicateRemoteKeyWithinOneLocationIsRejected()
        {
            ((JArray)m_Settings["m_CatalogLocations"][0]["m_Keys"]).Add("AddressablesMainContentCatalogRemoteHash"); WriteSettingsInternal();
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        [TestCase("not-json")]
        [TestCase("{}")]
        [TestCase("[]")]
        public void MalformedSettingsAreRejected(string json)
        {
            File.WriteAllText(Path.Combine(m_Runtime, "settings.json"), json);
            Assert.Throws<InvalidOperationException>(() => m_Check.Validate(m_Runtime, m_Android, c_Version, c_RemoteUrl));
        }

        private void WriteSettingsInternal() => File.WriteAllText(Path.Combine(m_Runtime, "settings.json"), m_Settings.ToString(Formatting.None));
    }
}
#endif
