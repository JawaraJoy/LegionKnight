#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Rush.ContentDelivery;

namespace Rush.Editor.ContentDelivery
{
    /// <summary>Checks the catalog and settings Unity will embed against the frozen remote baseline.</summary>
    internal sealed class CcdEmbeddedBaselineCheck
    {
        private const string c_RemoteHashKey = "AddressablesMainContentCatalogRemoteHash";
        private const int c_MaxSettingsLength = 262144;

        internal void Validate(string runtimeFolder, string androidFolder, string version, string expectedRemoteHashUrl) =>
            ValidateInternal(runtimeFolder, androidFolder, version, expectedRemoteHashUrl);

        private void ValidateInternal(string runtimeFolder, string androidFolder, string version, string expectedRemoteHashUrl)
        {
            if (string.IsNullOrWhiteSpace(runtimeFolder) || string.IsNullOrWhiteSpace(androidFolder) ||
                !ContentReleaseManifest.IsVersion(version) || string.IsNullOrWhiteSpace(expectedRemoteHashUrl))
                throw new InvalidOperationException("The embedded CCD baseline check requires complete release settings.");
            try
            {
                ValidatePairInternal(Path.Combine(runtimeFolder, "catalog.bin"), Path.Combine(androidFolder, "catalog_" + version + ".bin"));
                ValidatePairInternal(Path.Combine(runtimeFolder, "catalog.hash"), Path.Combine(androidFolder, "catalog_" + version + ".hash"));
                string json = File.ReadAllText(Path.Combine(runtimeFolder, "settings.json"));
                if (string.IsNullOrWhiteSpace(json) || json.Length > c_MaxSettingsLength)
                    throw new InvalidOperationException("Addressables runtime settings are empty or too large.");
                var settings = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (settings["m_buildTarget"]?.Type != JTokenType.String || (string)settings["m_buildTarget"] != "Android" ||
                    settings["m_DisableCatalogUpdateOnStart"]?.Type != JTokenType.Boolean || (bool)settings["m_DisableCatalogUpdateOnStart"] != true ||
                    settings["m_IsLocalCatalogInBundle"]?.Type != JTokenType.Boolean || (bool)settings["m_IsLocalCatalogInBundle"] != false)
                    throw new InvalidOperationException("Addressables runtime settings must target Android, disable automatic catalog updates and use an unbundled local catalog.");
                var locations = settings["m_CatalogLocations"] as JArray;
                if (locations == null) throw new InvalidOperationException("Addressables runtime catalog locations are missing.");
                int remoteKeys = 0;
                string actualUrl = null;
                foreach (var value in locations)
                {
                    var location = value as JObject;
                    var keys = location?["m_Keys"] as JArray;
                    if (keys == null || keys.Any(key => key.Type != JTokenType.String))
                        throw new InvalidOperationException("Addressables runtime catalog locations are malformed.");
                    int matches = keys.Count(key => (string)key == c_RemoteHashKey);
                    if (matches == 0) continue;
                    remoteKeys += matches;
                    if (location["m_InternalId"]?.Type != JTokenType.String)
                        throw new InvalidOperationException("The embedded remote catalog hash URL is missing.");
                    actualUrl = (string)location["m_InternalId"];
                }
                if (remoteKeys != 1 || !string.Equals(actualUrl, expectedRemoteHashUrl, StringComparison.Ordinal))
                    throw new InvalidOperationException("The embedded catalog must point once to the exact frozen CCD remote hash URL.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException || error is ArgumentException)
            {
                throw new InvalidOperationException("The embedded CCD baseline is missing, malformed or unreadable.", error);
            }
        }

        private void ValidatePairInternal(string embeddedPath, string frozenPath)
        {
            var embedded = File.ReadAllBytes(embeddedPath);
            var frozen = File.ReadAllBytes(frozenPath);
            if (embedded.Length == 0 || embedded.LongLength != frozen.LongLength ||
                ContentReleaseManifest.Digest(embedded) != ContentReleaseManifest.Digest(frozen))
                throw new InvalidOperationException("The embedded CCD catalog differs from its frozen baseline: " + Path.GetFileName(embeddedPath));
        }
    }
}
#endif
