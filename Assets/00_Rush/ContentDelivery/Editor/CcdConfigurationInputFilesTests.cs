#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Rush.ContentDelivery;
using Rush.Editor.ContentDelivery;

namespace Rush.Tests
{
    public sealed class CcdConfigurationInputFilesTests
    {
        private const string c_TestRoot = "RushCcdConfigurationInputTests";
        private string m_Temporary;
        private string m_Config;
        private string m_Runtime;
        private string m_Source;
        private string m_Generated;
        private CcdConfigurationInputFiles m_Inputs;

        [SetUp]
        public void Before()
        {
            m_Temporary = Path.Combine(Path.GetTempPath(), c_TestRoot, Guid.NewGuid().ToString("N"));
            m_Config = Path.Combine(m_Temporary, "Config");
            m_Runtime = Path.Combine(m_Temporary, "Runtime");
            Directory.CreateDirectory(Path.Combine(m_Config, "Groups"));
            Directory.CreateDirectory(Path.Combine(m_Runtime, "AddressablesLink"));
            File.WriteAllText(Path.Combine(m_Config, "settings.asset"), "Remote.LoadPath: frozen-release");
            File.WriteAllText(Path.Combine(m_Config, "settings.asset.meta"), "guid: frozen-settings-guid");
            File.WriteAllText(Path.Combine(m_Config, "Groups/schema.asset"), "UseRemoteCatalog: true");
            File.WriteAllText(Path.Combine(m_Config, "Groups/link.xml"), "This is not the root generated mirror.");
            File.WriteAllText(Path.Combine(m_Runtime, "settings.json"), "frozen settings");
            File.WriteAllText(Path.Combine(m_Runtime, "catalog.bin"), "frozen catalog");
            m_Source = Path.Combine(m_Runtime, "AddressablesLink/link.xml");
            m_Generated = Path.Combine(m_Config, "link.xml");
            File.WriteAllText(m_Source, "<linker><assembly fullname=\"FrozenPlayer\" /></linker>");
            m_Inputs = new CcdConfigurationInputFiles(m_Config, m_Runtime);
        }

        [TearDown]
        public void After()
        {
            if (string.IsNullOrEmpty(m_Temporary)) return;
            string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), c_TestRoot)) + Path.DirectorySeparatorChar;
            string target = Path.GetFullPath(m_Temporary);
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected configuration-test directory.");
            if (!Directory.Exists(target)) return;
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Unexpected configuration-test directory link.");
            foreach (var directory in Directory.GetDirectories(target, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Unexpected nested test directory link.");
            Directory.Delete(target, true);
        }

        [Test]
        public void RelativeConfigurationPathsKeepTheOriginalPreparedDigestNames()
        {
            string relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), m_Config);
            var expected = Directory.GetFiles(relative, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            var actual = new CcdConfigurationInputFiles(relative, m_Runtime).Files.OrderBy(path => path, StringComparer.Ordinal).ToArray();
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void NativePreparationAddsMatchingLinkerAndMetadataWithoutChangingTheSeal()
        {
            string before = FullDigestInternal();
            var files = m_Inputs.Files;
            File.Copy(m_Source, m_Generated);
            File.WriteAllText(m_Generated + ".meta", "guid: generated-during-native-build");
            Assert.That(m_Inputs.Files, Is.EqualTo(files));
            Assert.That(FullDigestInternal(), Is.EqualTo(before));
        }

        [TestCase("settings.asset")]
        [TestCase("settings.asset.meta")]
        [TestCase("Groups/schema.asset")]
        [TestCase("Groups/link.xml")]
        public void AuthoredConfigurationAndNestedLinkerChangesStillInvalidateTheSeal(string relativePath)
        {
            string before = FullDigestInternal();
            File.AppendAllText(Path.Combine(m_Config, relativePath), " changed");
            Assert.That(FullDigestInternal(), Is.Not.EqualTo(before));
        }

        [Test]
        public void AuthoritativeRuntimeLinkerChangesStillInvalidateTheFullSeal()
        {
            string before = FullDigestInternal();
            File.AppendAllText(m_Source, " changed");
            Assert.That(FullDigestInternal(), Is.Not.EqualTo(before));
        }

        [Test]
        public void AModifiedGeneratedCopyIsRejectedInsteadOfBeingSilentlyIgnored()
        {
            File.Copy(m_Source, m_Generated);
            File.AppendAllText(m_Generated, " changed");
            Assert.Throws<InvalidOperationException>(() => { var files = m_Inputs.Files; });
        }

        [Test]
        public void AGeneratedCopyCannotReplaceAMissingAuthoritativeRuntimeLinker()
        {
            File.Copy(m_Source, m_Generated);
            File.Delete(m_Source);
            Assert.Throws<InvalidOperationException>(() => { var files = m_Inputs.Files; });
        }

        private string FullDigestInternal()
        {
            var files = m_Inputs.Files.Concat(Directory.GetFiles(m_Runtime, "*", SearchOption.AllDirectories));
            var lines = files.OrderBy(file => file, StringComparer.Ordinal)
                .Select(file => file.Replace('\\', '/') + ":" + ContentReleaseManifest.Digest(File.ReadAllBytes(file)));
            return ContentReleaseManifest.Digest(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
        }
    }
}
#endif
