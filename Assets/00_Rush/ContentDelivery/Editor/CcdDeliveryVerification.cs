#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using Rush.ContentDelivery;
using UnityEngine;
using UnityEngine.Networking;

namespace Rush.Editor.ContentDelivery
{
    internal sealed class CcdVerificationException : IOException
    {
        internal CcdVerificationException(string message) : base(message) { }
    }

    internal readonly struct CcdPublicResponse
    {
        internal bool Succeeded { get; }
        internal long HttpStatus { get; }
        internal byte[] Bytes { get; }
        internal string Error { get; }

        internal CcdPublicResponse(bool succeeded, long httpStatus, byte[] bytes, string error = null)
        {
            Succeeded = succeeded;
            HttpStatus = httpStatus;
            Bytes = bytes;
            Error = error;
        }
    }

    /// <summary>Public CDN verification tolerates propagation delays without accepting different content.</summary>
    internal sealed class CcdPublicVerifier
    {
        private const int c_Attempts = 4;
        private const int c_TimeoutSeconds = 60;
        // Allow a full minute of backoff for newly assigned public badge URLs.
        private const int c_RetryDelayMilliseconds = 10000;
        private readonly Func<string, Task<CcdPublicResponse>> m_Fetch;
        private readonly Func<int, Task> m_Delay;

        internal CcdPublicVerifier(Func<string, Task<CcdPublicResponse>> fetch = null, Func<int, Task> delay = null)
        {
            m_Fetch = fetch ?? FetchInternal;
            m_Delay = delay ?? Task.Delay;
        }

        internal Task Verify(string url, byte[] expected) => VerifyInternal(url, expected);

        private async Task VerifyInternal(string url, byte[] expected)
        {
            if (expected == null || expected.Length == 0)
                throw new ArgumentException("Expected CCD content must not be empty.", nameof(expected));
            string expectedDigest = ContentReleaseManifest.Digest(expected);
            string reason = "No response";
            for (int attempt = 0; attempt < c_Attempts; attempt++)
            {
                try
                {
                    var response = await m_Fetch(url);
                    string status = "HTTP " + response.HttpStatus;
                    if (response.Succeeded && response.Bytes != null)
                    {
                        if (response.Bytes.LongLength == expected.LongLength &&
                            ContentReleaseManifest.Digest(response.Bytes) == expectedDigest) return;
                        reason = status + "; content length/hash mismatch (expected " + expected.LongLength +
                            " bytes, received " + response.Bytes.LongLength + ")";
                    }
                    else reason = status + "; " + (response.Error ?? "request failed");
                }
                catch (Exception error) { reason = "Transport " + error.GetType().Name; }
                if (attempt + 1 < c_Attempts) await m_Delay(c_RetryDelayMilliseconds * (attempt + 1));
            }
            string file = Uri.UnescapeDataString(url.Substring(url.LastIndexOf('/') + 1));
            throw new CcdVerificationException("CCD verification failed for " + file + " after " + c_Attempts + " attempts: " + reason);
        }

        private async Task<CcdPublicResponse> FetchInternal(string url)
        {
            using var request = UnityWebRequest.Get(url);
            request.timeout = c_TimeoutSeconds;
            request.SetRequestHeader("Cache-Control", "no-cache");
            var operation = request.SendWebRequest();
            var completed = new TaskCompletionSource<bool>();
            operation.completed += _ => completed.TrySetResult(true);
            if (!operation.isDone) await completed.Task;
            return new CcdPublicResponse(request.result == UnityWebRequest.Result.Success, request.responseCode,
                request.downloadHandler.data, request.error);
        }
    }

    /// <summary>Remembers a completed publication, separately from its public verification receipt.</summary>
    internal sealed class CcdPublicationCheckpoint
    {
        private const int c_FormatVersion = 1;
        [Serializable] private sealed class PublicationField
        {
            [SerializeField] private int m_FormatVersion;
            [SerializeField] private string m_ContentVersion;
            [SerializeField] private string m_Compatibility;
            [SerializeField] private string m_ManifestSha256;
            [SerializeField] private string m_Publication;
            [SerializeField] private string m_PublishedUtc;
            internal string Publication => m_Publication;

            internal PublicationField(string version, string compatibility, string digest, string publication)
            {
                m_FormatVersion = c_FormatVersion;
                m_ContentVersion = version;
                m_Compatibility = compatibility;
                m_ManifestSha256 = digest;
                m_Publication = publication;
                m_PublishedUtc = DateTime.UtcNow.ToString("o");
            }

            internal bool Matches(string version, string compatibility, string digest) =>
                m_FormatVersion == c_FormatVersion && m_ContentVersion == version &&
                m_Compatibility == compatibility && m_ManifestSha256 == digest &&
                !string.IsNullOrEmpty(m_Publication);
        }

        private readonly string m_Version;
        private readonly string m_Compatibility;
        private readonly string m_ManifestDigest;

        internal CcdPublicationCheckpoint(string version, string compatibility, string manifestDigest)
        {
            m_Version = version;
            m_Compatibility = compatibility;
            m_ManifestDigest = manifestDigest;
        }

        internal Task<string> Complete(string markerJson, Func<Task<string>> publish,
            Action<string> storeMarker, Func<Task> verify) => CompleteInternal(markerJson, publish, storeMarker, verify);

        private async Task<string> CompleteInternal(string markerJson, Func<Task<string>> publish,
            Action<string> storeMarker, Func<Task> verify)
        {
            PublicationField publication;
            if (markerJson != null)
            {
                try { publication = JsonUtility.FromJson<PublicationField>(markerJson); }
                catch (ArgumentException error) { throw new InvalidOperationException("Invalid CCD publication checkpoint.", error); }
                if (publication == null || !publication.Matches(m_Version, m_Compatibility, m_ManifestDigest))
                    throw new InvalidOperationException("CCD publication checkpoint does not match this version, compatibility line and manifest.");
            }
            else
            {
                string published = await publish();
                if (string.IsNullOrEmpty(published)) throw new InvalidOperationException("CCD publication returned no receipt.");
                publication = new PublicationField(m_Version, m_Compatibility, m_ManifestDigest, published);
                // Persist before verifying so a transient CDN failure never republishes this immutable badge.
                storeMarker(JsonUtility.ToJson(publication, true));
            }
            // A marker proves publication only. Every reuse still verifies all public content.
            await verify();
            return publication.Publication;
        }
    }
}
#endif
