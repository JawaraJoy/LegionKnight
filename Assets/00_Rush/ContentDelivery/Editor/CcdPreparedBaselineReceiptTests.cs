#if UNITY_EDITOR
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Rush.Editor.ContentDelivery;

namespace Rush.Tests
{
    public sealed class CcdPreparedBaselineReceiptTests
    {
        private const string c_Version = "release-012-v285-test";
        private const string c_Compatibility = "android-receipt-test-285";
        private const int c_VersionCode = 285;
        private const string c_TestRoot = "RushCcdReceiptTests";
        private string m_Temporary;
        private string m_Android;
        private string m_Json;
        private CcdPreparedBaselineReceipt m_Receipt;

        [SetUp]
        public void Before()
        {
            m_Temporary = Path.Combine(Path.GetTempPath(), c_TestRoot, Guid.NewGuid().ToString("N"));
            m_Android = Path.Combine(m_Temporary, "Android");
            Directory.CreateDirectory(m_Android);
            foreach (var path in new[]
            {
                "Android/content.json", "Android/catalog_" + c_Version + ".bin", "Android/catalog_" + c_Version + ".hash",
                "Android/assets.bundle", "Android/scenes.bundle", "Android/shaders.bundle", "Android/scripts.bundle",
                "addressables_content_state.bin", "candidate.json"
            }) File.WriteAllText(Path.Combine(m_Temporary, path), "frozen bytes for " + path);
            m_Receipt = new CcdPreparedBaselineReceipt(c_Version, c_Compatibility, c_VersionCode);
            m_Json = m_Receipt.Capture(m_Android);
        }

        [TearDown]
        public void After()
        {
            if (string.IsNullOrEmpty(m_Temporary)) return;
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), c_TestRoot)) + Path.DirectorySeparatorChar;
            var target = Path.GetFullPath(m_Temporary);
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected test directory.");
            if (!Directory.Exists(target)) return;
            if ((new DirectoryInfo(root).Attributes & FileAttributes.ReparsePoint) != 0 ||
                (new DirectoryInfo(target).Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Unexpected test directory link.");
            foreach (var directory in Directory.GetDirectories(target, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Unexpected nested test directory link.");
            Directory.Delete(target, true);
        }

        [Test]
        public void CapturesEveryPayloadAndBothParentMetadataFiles()
        {
            Assert.DoesNotThrow(() => m_Receipt.Validate(m_Json, m_Android));
            var receipt = JObject.Parse(m_Json);
            Assert.That(((JArray)receipt["m_Files"]).Count, Is.EqualTo(9));
            Assert.That(m_Json, Does.Contain("Android/assets.bundle").And.Contain("addressables_content_state.bin").And.Contain("candidate.json"));
        }

        [TestCase("Android/content.json")]
        [TestCase("Android/catalog_" + c_Version + ".bin")]
        [TestCase("Android/catalog_" + c_Version + ".hash")]
        [TestCase("Android/assets.bundle")]
        [TestCase("Android/scenes.bundle")]
        [TestCase("Android/shaders.bundle")]
        [TestCase("Android/scripts.bundle")]
        [TestCase("addressables_content_state.bin")]
        [TestCase("candidate.json")]
        public void RejectsSameLengthChangesToEveryFrozenFile(string relativePath)
        {
            var path = Path.Combine(m_Temporary, relativePath);
            var bytes = File.ReadAllBytes(path);
            bytes[0] ^= 1;
            File.WriteAllBytes(path, bytes);
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(m_Json, m_Android));
        }

        [TestCase("Android/content.json")]
        [TestCase("Android/catalog_" + c_Version + ".bin")]
        [TestCase("Android/catalog_" + c_Version + ".hash")]
        [TestCase("Android/assets.bundle")]
        [TestCase("addressables_content_state.bin")]
        [TestCase("candidate.json")]
        public void RejectsMissingPayloadOrMetadata(string relativePath)
        {
            File.Delete(Path.Combine(m_Temporary, relativePath));
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(m_Json, m_Android));
        }

        [Test]
        public void RejectsAnExtraPublicBundle()
        {
            File.WriteAllText(Path.Combine(m_Android, "unverified.bundle"), "unverified");
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(m_Json, m_Android));
        }

        [Test]
        public void RejectsUnsupportedFilesAndNestedFolders()
        {
            var unexpected = Path.Combine(m_Android, "unexpected.tmp");
            File.WriteAllText(unexpected, "not part of the published payload");
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(m_Json, m_Android));
            File.Delete(unexpected);
            Directory.CreateDirectory(Path.Combine(m_Android, "nested"));
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(m_Json, m_Android));
        }

        [Test]
        public void RejectsAnotherContentVersion()
        {
            var other = new CcdPreparedBaselineReceipt("another-version", c_Compatibility, c_VersionCode);
            Assert.Throws<InvalidOperationException>(() => other.Validate(m_Json, m_Android));
        }

        [Test]
        public void RejectsAnotherCompatibilityFamily()
        {
            var other = new CcdPreparedBaselineReceipt(c_Version, "android-other", c_VersionCode);
            Assert.Throws<InvalidOperationException>(() => other.Validate(m_Json, m_Android));
        }

        [Test]
        public void RejectsAnotherVersionCode()
        {
            var other = new CcdPreparedBaselineReceipt(c_Version, c_Compatibility, c_VersionCode + 1);
            Assert.Throws<InvalidOperationException>(() => other.Validate(m_Json, m_Android));
        }

        [TestCase("")]
        [TestCase("null")]
        [TestCase("not-json")]
        [TestCase("{}")]
        public void RejectsMalformedReceipts(string json) => Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(json, m_Android));

        [Test]
        public void RejectsTamperedReceiptChecksum()
        {
            var receipt = JObject.Parse(m_Json);
            receipt["m_ReceiptSha256"] = new string('0', 64);
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(receipt.ToString(Formatting.None), m_Android));
        }

        [Test]
        public void RejectsTamperedInventoryEntry()
        {
            var receipt = JObject.Parse(m_Json);
            ((JArray)receipt["m_Files"])[0]["m_Bytes"] = 999;
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(receipt.ToString(Formatting.None), m_Android));
        }

        [Test]
        public void RejectsDuplicateAndUnknownReceiptFields()
        {
            var receipt = JObject.Parse(m_Json);
            receipt["unexpected"] = "not captured";
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(receipt.ToString(Formatting.None), m_Android));
            var duplicate = m_Json.Insert(1, "\"m_Format\":1,");
            Assert.Throws<InvalidOperationException>(() => m_Receipt.Validate(duplicate, m_Android));
        }

        [Test]
        public void CaptureRejectsAnEmptyArtifact()
        {
            File.WriteAllBytes(Path.Combine(m_Temporary, "addressables_content_state.bin"), Array.Empty<byte>());
            Assert.Throws<IOException>(() => m_Receipt.Capture(m_Android));
        }

        [Test]
        public void ReceiptRemainsValidWhenAnIdenticalBaselineIsCopied()
        {
            var copy = Path.Combine(m_Temporary, "copy");
            Directory.CreateDirectory(Path.Combine(copy, "Android"));
            foreach (var file in Directory.GetFiles(m_Android)) File.Copy(file, Path.Combine(copy, "Android", Path.GetFileName(file)));
            File.Copy(Path.Combine(m_Temporary, "addressables_content_state.bin"), Path.Combine(copy, "addressables_content_state.bin"));
            File.Copy(Path.Combine(m_Temporary, "candidate.json"), Path.Combine(copy, "candidate.json"));
            Assert.DoesNotThrow(() => m_Receipt.Validate(m_Json, Path.Combine(copy, "Android")));
        }
    }
}
#endif
