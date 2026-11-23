#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Rush.ContentDelivery;
using Rush.Editor.ContentDelivery;

namespace Rush.Tests
{
    public sealed class CcdDeliveryVerificationTests
    {
        private const string c_Url = "https://example.invalid/content/?path=Android/content.json";
        private const string c_Version = "test-content";
        private const string c_Compatibility = "android-test-284";
        private static readonly byte[] s_Expected = { 10, 20, 30 };

        [Test] public async Task TransientHttpAndTransportFailureRetryUntilExactContentArrives()
        {
            int requests = 0, delays = 0;
            var verifier = new CcdPublicVerifier(_ =>
            {
                requests++;
                if (requests == 1) return Task.FromResult(new CcdPublicResponse(false, 404, null, "Not found"));
                if (requests == 2) throw new IOException("Temporary connection interruption");
                return Task.FromResult(new CcdPublicResponse(true, 200, s_Expected));
            }, _ => { delays++; return Task.CompletedTask; });
            await verifier.Verify(c_Url, s_Expected);
            Assert.That(requests, Is.EqualTo(3));
            Assert.That(delays, Is.EqualTo(2));
        }

        [Test] public async Task NewlyPublishedManifestCanBecomeAvailableAfterOneMinute()
        {
            const int propagationMilliseconds = 60000;
            int elapsed = 0;
            var verifier = new CcdPublicVerifier(_ => Task.FromResult(elapsed >= propagationMilliseconds
                ? new CcdPublicResponse(true, 200, s_Expected)
                : new CcdPublicResponse(false, 404, null, "Not available yet")),
                milliseconds => { elapsed += milliseconds; return Task.CompletedTask; });
            await verifier.Verify(c_Url, s_Expected);
            Assert.That(elapsed, Is.GreaterThanOrEqualTo(propagationMilliseconds));
        }

        [Test] public void PermanentHashMismatchNeverPassesAndReportsFileAndHttpStatus()
        {
            int requests = 0;
            var verifier = new CcdPublicVerifier(_ =>
            {
                requests++;
                return Task.FromResult(new CcdPublicResponse(true, 200, new byte[] { 10, 20, 99 }));
            }, _ => Task.CompletedTask);
            var error = Assert.ThrowsAsync<CcdVerificationException>(() => verifier.Verify(c_Url, s_Expected));
            Assert.That(requests, Is.InRange(2, 5));
            Assert.That(error.Message, Does.Contain("content.json").And.Contain("HTTP 200").And.Contain("hash mismatch"));
        }

        [Test] public async Task FailedVerificationKeepsMarkerAndRetryDoesNotPublishAgain()
        {
            int publications = 0, stores = 0, verifications = 0;
            string marker = null;
            var checkpoint = new CcdPublicationCheckpoint(c_Version, c_Compatibility, ContentReleaseManifest.Digest(s_Expected));
            Func<Task<string>> publish = () => { publications++; return Task.FromResult("Published immutable test release"); };
            Action<string> store = json => { stores++; marker = json; };
            Assert.ThrowsAsync<CcdVerificationException>(() => checkpoint.Complete(null, publish, store, () =>
            {
                verifications++;
                Assert.That(marker, Is.Not.Null, "Publication must be persisted before the first public GET.");
                throw new CcdVerificationException("CDN not propagated yet");
            }));
            Assert.That(marker, Is.Not.Empty);
            await checkpoint.Complete(marker, publish, store, () =>
            {
                verifications++;
                return Task.CompletedTask;
            });
            Assert.That(publications, Is.EqualTo(1));
            Assert.That(stores, Is.EqualTo(1));
            Assert.That(verifications, Is.EqualTo(2));
        }

        [Test] public async Task ReusedMarkerStillRejectsPermanentContentMismatch()
        {
            string marker = null;
            int publications = 0;
            var checkpoint = new CcdPublicationCheckpoint(c_Version, c_Compatibility, ContentReleaseManifest.Digest(s_Expected));
            Func<Task<string>> publish = () => { publications++; return Task.FromResult("Published immutable test release"); };
            await checkpoint.Complete(null, publish, json => marker = json, () => Task.CompletedTask);
            int requests = 0;
            var verifier = new CcdPublicVerifier(_ =>
            {
                requests++;
                return Task.FromResult(new CcdPublicResponse(true, 200, new byte[] { 1, 2, 3 }));
            }, _ => Task.CompletedTask);
            Assert.ThrowsAsync<CcdVerificationException>(() => checkpoint.Complete(marker, publish,
                _ => Assert.Fail("A reused marker must not be overwritten."),
                () => verifier.Verify(c_Url, s_Expected)));
            Assert.That(publications, Is.EqualTo(1));
            Assert.That(requests, Is.InRange(2, 5));
        }

        [TestCase("version")]
        [TestCase("compatibility")]
        [TestCase("manifest")]
        public async Task MarkerForDifferentContentCannotSkipPublicationOrVerification(string field)
        {
            string marker = null;
            string digest = ContentReleaseManifest.Digest(s_Expected);
            var original = new CcdPublicationCheckpoint(c_Version, c_Compatibility, digest);
            await original.Complete(null, () => Task.FromResult("Published immutable test release"), json => marker = json, () => Task.CompletedTask);
            var different = new CcdPublicationCheckpoint(field == "version" ? "another-version" : c_Version,
                field == "compatibility" ? "android-another-284" : c_Compatibility,
                field == "manifest" ? ContentReleaseManifest.Digest(new byte[] { 99 }) : digest);
            int publications = 0, verifications = 0;
            Assert.ThrowsAsync<InvalidOperationException>(() => different.Complete(marker,
                () => { publications++; return Task.FromResult("Unexpected publication"); },
                _ => Assert.Fail("A mismatched marker must not be overwritten."),
                () => { verifications++; return Task.CompletedTask; }));
            Assert.That(publications, Is.Zero);
            Assert.That(verifications, Is.Zero);
        }

        [Test] public void EmptyExistingMarkerFailsClosed()
        {
            var checkpoint = new CcdPublicationCheckpoint(c_Version, c_Compatibility, ContentReleaseManifest.Digest(s_Expected));
            Assert.ThrowsAsync<InvalidOperationException>(() => checkpoint.Complete(string.Empty,
                () => { Assert.Fail("Corrupt marker must not cause republication."); return Task.FromResult(string.Empty); },
                _ => Assert.Fail("Corrupt marker must not be overwritten."),
                () => { Assert.Fail("Corrupt marker must be rejected before verification."); return Task.CompletedTask; }));
        }
    }
}
#endif
