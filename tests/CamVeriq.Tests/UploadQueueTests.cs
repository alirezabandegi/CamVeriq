using System.IO;
using System.Security.Cryptography;
using CamVeriq.Core.Cloud;
using Xunit;

namespace CamVeriq.Tests;

public sealed class UploadQueueTests
{
    [Fact]
    public void RetrySurvivesProcessRestartAndRequiresMatchingReceipt()
    {
        string directory = Directory.CreateTempSubdirectory("camveriq-queue-").FullName;
        var clock = new TestClock();
        byte[] digest = SHA256.HashData("Synthetic segment"u8);
        var id = Guid.NewGuid();
        try
        {
            using (var queue = new UploadQueue(directory, clock))
            {
                queue.Enqueue(id, digest);
                queue.Enqueue(id, digest);
                Assert.Equal(id, queue.NextReady()!.SegmentId);
                Assert.Throws<InvalidOperationException>(() => queue.Enqueue(id, new byte[32]));
                Assert.Throws<IOException>(() => new UploadQueue(directory, clock));
                queue.RetryLater(id);
            }

            using (var queue = new UploadQueue(directory, clock))
            {
                Assert.Null(queue.NextReady());
                clock.Now += TimeSpan.FromSeconds(3);
                Assert.Equal(1, queue.NextReady()!.Attempts);
                Assert.False(queue.Complete(new UploadReceipt(id, Convert.ToHexString(new byte[32]))));
                Assert.True(queue.Complete(new UploadReceipt(id, Convert.ToHexString(digest))));
                Assert.Null(queue.NextReady());
            }

            using var reopened = new UploadQueue(directory, clock);
            Assert.Null(reopened.NextReady());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InvalidLedgerDoesNotSilentlyResetQueue()
    {
        string directory = Directory.CreateTempSubdirectory("camveriq-queue-").FullName;
        try
        {
            string ledger = Path.Combine(directory, "upload-queue.json");
            File.WriteAllText(ledger, "null");
            Assert.Throws<InvalidDataException>(() => new UploadQueue(directory));
            Assert.Equal("null", File.ReadAllText(ledger));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
