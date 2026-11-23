#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rush.ContentDelivery;

namespace Rush.Editor.ContentDelivery
{
    /// <summary>Excludes only the generated project linker mirror; the authoritative runtime linker remains sealed by the caller.</summary>
    internal sealed class CcdConfigurationInputFiles
    {
        private const string c_LinkName = "link.xml";
        private readonly string m_ConfigFolder;
        private readonly string m_ConfigInputFolder;
        private readonly string m_RuntimeFolder;

        internal CcdConfigurationInputFiles(string configFolder, string runtimeFolder)
        {
            if (string.IsNullOrWhiteSpace(configFolder) || string.IsNullOrWhiteSpace(runtimeFolder))
                throw new ArgumentException("Addressables configuration and runtime directories are required.");
            m_ConfigInputFolder = configFolder;
            m_ConfigFolder = Path.GetFullPath(configFolder);
            m_RuntimeFolder = Path.GetFullPath(runtimeFolder);
        }

        internal string[] Files => FilesInternal;

        private string[] FilesInternal
        {
            get
            {
                if (!Directory.Exists(m_ConfigFolder))
                    throw new InvalidOperationException("The Addressables configuration directory is missing.");
                var generated = Path.GetFullPath(Path.Combine(m_ConfigFolder, c_LinkName));
                var generatedMeta = generated + ".meta";
                var files = new List<string>();
                var directories = new Stack<string>();
                directories.Push(m_ConfigFolder);
                while (directories.Count > 0)
                {
                    string directory = directories.Pop();
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidOperationException("Addressables configuration directories must not be links.");
                    foreach (var child in Directory.GetDirectories(directory))
                        directories.Push(child);
                    foreach (var file in Directory.GetFiles(directory))
                    {
                        if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                            throw new InvalidOperationException("Addressables configuration files must not be links.");
                        string absolute = Path.GetFullPath(file);
                        if (string.Equals(absolute, generated, StringComparison.OrdinalIgnoreCase))
                        {
                            ValidateGeneratedCopyInternal(absolute);
                            continue;
                        }
                        if (string.Equals(absolute, generatedMeta, StringComparison.OrdinalIgnoreCase)) continue;
                        files.Add(Path.Combine(m_ConfigInputFolder, Path.GetRelativePath(m_ConfigFolder, absolute)));
                    }
                }
                return files.OrderBy(file => file, StringComparer.Ordinal).ToArray();
            }
        }

        private void ValidateGeneratedCopyInternal(string generatedPath)
        {
            string sourcePath = Path.Combine(m_RuntimeFolder, "AddressablesLink", c_LinkName);
            if (!File.Exists(sourcePath) || (File.GetAttributes(sourcePath) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("The authoritative Addressables linker source is missing or is a link.");
            var source = File.ReadAllBytes(sourcePath);
            var generated = File.ReadAllBytes(generatedPath);
            if (source.Length == 0 || source.LongLength != generated.LongLength ||
                ContentReleaseManifest.Digest(source) != ContentReleaseManifest.Digest(generated))
                throw new InvalidOperationException("The generated Addressables linker copy differs from its authoritative runtime source.");
        }
    }
}
#endif
