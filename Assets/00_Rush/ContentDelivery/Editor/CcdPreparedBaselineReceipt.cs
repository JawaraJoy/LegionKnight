#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using Rush.ContentDelivery;
using UnityEngine;

namespace Rush.Editor.ContentDelivery
{
    /// <summary>
    /// Binds a locally frozen baseline to the bytes verified by its caller.
    /// This is an integrity receipt, not a signature or proof of remote publication.
    /// </summary>
    internal sealed class CcdPreparedBaselineReceipt
    {
        [Serializable]
        private sealed class FileField
        {
            [SerializeField] internal string m_Path;
            [SerializeField] internal long m_Bytes;
            [SerializeField] internal string m_Sha256;
        }

        [Serializable]
        private sealed class ReceiptField
        {
            [SerializeField] internal int m_Format;
            [SerializeField] internal string m_ContentVersion;
            [SerializeField] internal string m_Compatibility;
            [SerializeField] internal int m_VersionCode;
            [SerializeField] internal FileField[] m_Files;
            [SerializeField] internal string m_ReceiptSha256;
        }

        private const int c_Format = 1;
        private const int c_MaxJsonLength = 262144;
        private const int c_MaxPayloadFiles = 512;
        private const string c_AndroidFolder = "Android";
        private const string c_ContentState = "addressables_content_state.bin";
        private const string c_Candidate = "candidate.json";
        private static readonly string[] s_Extensions = { ".bundle", ".bin", ".hash", ".json" };
        private readonly string m_ContentVersion;
        private readonly string m_Compatibility;
        private readonly int m_VersionCode;

        internal CcdPreparedBaselineReceipt(string version, string compatibility, int versionCode)
        {
            if (!ContentReleaseManifest.IsVersion(version)) throw new ArgumentException("Invalid content version.", nameof(version));
            if (!ContentReleaseManifest.IsVersion(compatibility)) throw new ArgumentException("Invalid compatibility ID.", nameof(compatibility));
            if (versionCode <= 0) throw new ArgumentOutOfRangeException(nameof(versionCode));
            m_ContentVersion = version;
            m_Compatibility = compatibility;
            m_VersionCode = versionCode;
        }

        // androidFolder is the flat Android payload directory. Metadata lives in its parent.
        internal string Capture(string androidFolder) => CaptureInternal(androidFolder);
        internal void Validate(string json, string androidFolder) => ValidateInternal(json, androidFolder);

        private string CaptureInternal(string androidFolder)
        {
            var receipt = new ReceiptField
            {
                m_Format = c_Format,
                m_ContentVersion = m_ContentVersion,
                m_Compatibility = m_Compatibility,
                m_VersionCode = m_VersionCode,
                m_Files = InventoryInternal(androidFolder)
            };
            receipt.m_ReceiptSha256 = Digest(receipt);
            return JsonUtility.ToJson(receipt);
        }

        private void ValidateInternal(string json, string androidFolder)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > c_MaxJsonLength)
                throw new InvalidOperationException("The prepared CCD receipt is missing or malformed.");
            ReceiptField receipt;
            try { receipt = JsonUtility.FromJson<ReceiptField>(json); }
            catch (ArgumentException error) { throw new InvalidOperationException("The prepared CCD receipt is malformed.", error); }
            if (receipt == null || receipt.m_Format != c_Format ||
                receipt.m_ContentVersion != m_ContentVersion || receipt.m_Compatibility != m_Compatibility || receipt.m_VersionCode != m_VersionCode)
                throw new InvalidOperationException("The prepared CCD receipt belongs to a different player or content baseline.");
            if (receipt.m_Files == null || receipt.m_Files.Length == 0 || receipt.m_Files.Length > c_MaxPayloadFiles + 2 ||
                receipt.m_Files.Any(file => file == null || string.IsNullOrEmpty(file.m_Path) || file.m_Bytes <= 0 || !ContentReleaseManifest.IsDigest(file.m_Sha256, 64)) ||
                receipt.m_Files.Select(file => file.m_Path).Distinct(StringComparer.Ordinal).Count() != receipt.m_Files.Length ||
                !ContentReleaseManifest.IsDigest(receipt.m_ReceiptSha256, 64) || receipt.m_ReceiptSha256 != Digest(receipt))
                throw new InvalidOperationException("The prepared CCD receipt failed its integrity check.");
            // Capture produces canonical machine-written JSON. Round-tripping also
            // rejects unknown/duplicate properties that JsonUtility otherwise ignores.
            if (!string.Equals(json, JsonUtility.ToJson(receipt), StringComparison.Ordinal))
                throw new InvalidOperationException("The prepared CCD receipt is not canonical or contains unexpected fields.");

            FileField[] actual;
            try { actual = InventoryInternal(androidFolder); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                throw new InvalidOperationException("The frozen CCD files are missing or cannot be verified.", error);
            }
            if (actual.Length != receipt.m_Files.Length)
                throw new InvalidOperationException("The frozen CCD file inventory changed after verification.");
            for (int i = 0; i < actual.Length; i++)
            {
                var expected = receipt.m_Files[i];
                var file = actual[i];
                if (expected.m_Path != file.m_Path || expected.m_Bytes != file.m_Bytes || expected.m_Sha256 != file.m_Sha256)
                    throw new InvalidOperationException("The frozen CCD file changed after verification: " + file.m_Path);
            }
        }

        private FileField[] InventoryInternal(string androidFolder)
        {
            if (string.IsNullOrWhiteSpace(androidFolder)) throw new ArgumentException("An Android payload directory is required.", nameof(androidFolder));
            var directory = new DirectoryInfo(Path.GetFullPath(androidFolder));
            if (!directory.Exists || directory.Parent == null) throw new DirectoryNotFoundException("The frozen Android payload directory is missing.");
            if (directory.Name != c_AndroidFolder) throw new ArgumentException("Pass the Android payload directory, not its parent.", nameof(androidFolder));
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0 || (directory.Parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("A frozen CCD directory must not be a reparse point.");
            if (directory.GetDirectories().Length != 0) throw new IOException("The frozen Android payload must remain a flat directory.");
            var payload = directory.GetFiles().OrderBy(file => file.Name, StringComparer.Ordinal).ToArray();
            if (payload.Length == 0 || payload.Length > c_MaxPayloadFiles || payload.Any(file => !s_Extensions.Contains(file.Extension)))
                throw new IOException("The frozen Android directory contains missing or unexpected payload files.");
            var required = new[] { "content.json", "catalog_" + m_ContentVersion + ".bin", "catalog_" + m_ContentVersion + ".hash" };
            if (required.Except(payload.Select(file => file.Name), StringComparer.Ordinal).Any() || !payload.Any(file => file.Extension == ".bundle"))
                throw new IOException("The frozen baseline is missing its manifest, catalog, hash or bundles.");
            var files = payload.Select(file => DescribeInternal(file, c_AndroidFolder + "/" + file.Name)).ToList();
            files.Add(DescribeInternal(new FileInfo(Path.Combine(directory.Parent.FullName, c_ContentState)), c_ContentState));
            files.Add(DescribeInternal(new FileInfo(Path.Combine(directory.Parent.FullName, c_Candidate)), c_Candidate));
            return files.OrderBy(file => file.m_Path, StringComparer.Ordinal).ToArray();
        }

        private FileField DescribeInternal(FileInfo file, string relativePath)
        {
            if (!file.Exists) throw new FileNotFoundException("A frozen CCD file is missing.", file.FullName);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("A frozen CCD file must not be a reparse point.");
            var bytes = File.ReadAllBytes(file.FullName);
            if (bytes.Length == 0) throw new IOException("A frozen CCD file is empty: " + relativePath);
            return new FileField { m_Path = relativePath, m_Bytes = bytes.LongLength, m_Sha256 = ContentReleaseManifest.Digest(bytes) };
        }

        private static string Digest(ReceiptField receipt)
        {
            var unsigned = new ReceiptField
            {
                m_Format = receipt.m_Format,
                m_ContentVersion = receipt.m_ContentVersion,
                m_Compatibility = receipt.m_Compatibility,
                m_VersionCode = receipt.m_VersionCode,
                m_Files = receipt.m_Files
            };
            return ContentReleaseManifest.Digest(Encoding.UTF8.GetBytes(JsonUtility.ToJson(unsigned)));
        }
    }
}
#endif
