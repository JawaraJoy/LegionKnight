#if UNITY_EDITOR && UNITY_ANDROID
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rush.Editor.ContentDelivery
{
    public sealed class AndroidLauncherIconBuildHook : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        private const int c_CallbackOrder = 2000;
        private const string c_LauncherFolder = "launcher";
        private const string c_ResourceFolder = "src/main/res";
        private const string c_FallbackFolder = "mipmap-mdpi";
        private const string c_SourceFolder = "drawable-nodpi";
        private const string c_FallbackName = "app_icon";
        private const string c_SourceName = "aetherjump_launcher_source";
        private const string c_SourceReference = "@drawable/aetherjump_launcher_source";
        private const string c_AndroidNamespace = "http://schemas.android.com/apk/res/android";
        // Adaptive layers are 108dp; the visible viewport is 72dp. Inset each
        // edge by 18/108 so the original image fills that viewport at 1x scale.
        private const string c_ForegroundInset = "16.6666667%";
        private static readonly string[] s_BitmapExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        public int callbackOrder => c_CallbackOrder;
        private Texture2D DefaultIcon => PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Application).FirstOrDefault(icon => icon != null);

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android)
                SynchronizeDefaultIconInternal();
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            PrepareLauncherIconsInternal(path);
        }

        private void SynchronizeDefaultIconInternal()
        {
            var icon = DefaultIcon;
            if (icon == null)
                throw new BuildFailedException("Set the AetherJump Default Icon before building Android.");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var slot in slots)
                    slot.SetTextures(Enumerable.Repeat(icon, slot.minLayerCount).ToArray());
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            }
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile == null)
                return;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }

        private void PrepareLauncherIconsInternal(string path)
        {
            var library = new DirectoryInfo(Path.GetFullPath(path));
            var gradleRoot = library.Parent ?? throw new BuildFailedException("Android Gradle root is missing.");
            var launcher = Path.Combine(gradleRoot.FullName, c_LauncherFolder);
            var resources = Path.GetFullPath(Path.Combine(launcher, c_ResourceFolder));
            if (!File.Exists(Path.Combine(launcher, "build.gradle")) ||
                !File.Exists(Path.Combine(library.FullName, "build.gradle")) ||
                !resources.StartsWith(launcher + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(resources))
                throw new BuildFailedException("Refusing to change icons outside the generated Android launcher module.");
            foreach (var item in new[] { resources, Path.Combine(resources, c_SourceFolder), Path.Combine(resources, c_FallbackFolder) })
            {
                for (var directory = new DirectoryInfo(item); directory != null; directory = directory.Parent)
                {
                    if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new BuildFailedException("Generated Android icon path contains a reparse point.");
                    if (string.Equals(directory.FullName, gradleRoot.FullName, StringComparison.OrdinalIgnoreCase))
                        break;
                }
            }
            var assetPath = AssetDatabase.GetAssetPath(DefaultIcon);
            var extension = Path.GetExtension(assetPath).ToLowerInvariant();
            if (!s_BitmapExtensions.Contains(extension))
                throw new BuildFailedException("Default Icon must reference a PNG, JPG or WebP asset.");
            var source = Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));
            if (!File.Exists(source))
                throw new BuildFailedException("The Default Icon source is missing: " + assetPath);

            var fallback = Path.Combine(resources, c_FallbackFolder);
            var drawable = Path.Combine(resources, c_SourceFolder);
            Directory.CreateDirectory(fallback);
            Directory.CreateDirectory(drawable);
            // Preserve the source bytes. Android scales the drawable at render
            // time; no artwork, texture importer or compression setting changes.
            File.Copy(source, Path.Combine(fallback, c_FallbackName + extension), true);
            File.Copy(source, Path.Combine(drawable, c_SourceName + extension), true);
            foreach (var other in s_BitmapExtensions.Where(value => value != extension))
            {
                var obsolete = Path.Combine(fallback, c_FallbackName + other);
                if (File.Exists(obsolete))
                    File.Delete(obsolete);
            }

            XNamespace android = c_AndroidNamespace;
            var patched = 0;
            foreach (var file in Directory.GetFiles(resources, c_FallbackName + ".xml", SearchOption.AllDirectories))
            {
                var document = XDocument.Load(file);
                if (document.Root == null || document.Root.Name.LocalName != "adaptive-icon")
                    continue;
                var monochrome = document.Root.Element("monochrome");
                var background = new XElement("bitmap", new XAttribute(android + "src", c_SourceReference),
                    new XAttribute(android + "gravity", "fill"), new XAttribute(android + "filter", "true"));
                var foreground = new XElement(background);
                var inset = new XElement("inset", new XAttribute(android + "insetLeft", c_ForegroundInset),
                    new XAttribute(android + "insetTop", c_ForegroundInset), new XAttribute(android + "insetRight", c_ForegroundInset),
                    new XAttribute(android + "insetBottom", c_ForegroundInset), foreground);
                var root = new XElement("adaptive-icon", new XAttribute(XNamespace.Xmlns + "android", android),
                    new XElement("background", background), new XElement("foreground", inset));
                if (monochrome != null)
                    root.Add(new XElement(monochrome));
                document.Root.ReplaceWith(root);
                document.Save(file);
                patched++;
            }
            if (patched == 0)
                throw new BuildFailedException("No generated Adaptive icon XML was found.");
        }
    }
}
#endif