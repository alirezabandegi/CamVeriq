using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace CamVeriq.Core.Cloud;

public sealed record RecordingUpload(Guid SegmentId, string Sha256, int Attempts, DateTimeOffset AvailableAfter);
public sealed record UploadReceipt(Guid SegmentId, string Sha256);

// This metadata queue is independent of the desktop and currently exercised with synthetic segments.
// The recording spool and trusted destination are owned by the eventual embedded host.
public sealed class UploadQueue : IDisposable
{
    private const int MaxJobs = 2000;
    private const int MaxLedgerBytes = 1_048_576;
    private readonly string _ledgerPath;
    private readonly FileStream _lease;
    private readonly TimeProvider _clock;
    private Dictionary<Guid, RecordingUpload> _entries;

    public UploadQueue(string privateDirectory, TimeProvider? clock = null)
    {
        Directory.CreateDirectory(privateDirectory);
        _ledgerPath = Path.Combine(privateDirectory, "upload-queue.json");
        _clock = clock ?? TimeProvider.System;
        _lease = new FileStream(Path.Combine(privateDirectory, "upload-queue.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            _entries = Load();
        }
        catch
        {
            _lease.Dispose();
            throw;
        }
    }

    public void Enqueue(Guid segmentId, ReadOnlySpan<byte> sha256)
    {
        RequireOpen();
        if (segmentId == Guid.Empty || sha256.Length != 32)
            throw new ArgumentException("A segment ID and a SHA-256 digest are required.");
        var digest = Convert.ToHexString(sha256);
        if (_entries.TryGetValue(segmentId, out var existing))
        {
            if (existing.Sha256 != digest)
                throw new InvalidOperationException("The segment ID already belongs to different bytes.");
            return;
        }

        if (_entries.Count >= MaxJobs)
            throw new InvalidOperationException("The persistent upload queue is full.");

        var next = new Dictionary<Guid, RecordingUpload>(_entries)
        {
            [segmentId] = new(segmentId, digest, 0, _clock.GetUtcNow())
        };
        Commit(next);
    }

    public RecordingUpload? NextReady()
    {
        RequireOpen();
        var now = _clock.GetUtcNow();
        return _entries.Values.Where(item => item.AvailableAfter <= now)
            .OrderBy(item => item.AvailableAfter).ThenBy(item => item.SegmentId).FirstOrDefault();
    }

    public void RetryLater(Guid segmentId)
    {
        RequireOpen();
        if (!_entries.TryGetValue(segmentId, out var entry))
            throw new KeyNotFoundException("The segment is not queued.");
        int attempts = Math.Min(entry.Attempts + 1, 16);
        var delay = TimeSpan.FromSeconds(Math.Min(1 << attempts, 900));
        var next = new Dictionary<Guid, RecordingUpload>(_entries)
        {
            [segmentId] = entry with { Attempts = attempts, AvailableAfter = _clock.GetUtcNow() + delay }
        };
        Commit(next);
    }

    public bool Complete(UploadReceipt receipt)
    {
        RequireOpen();
        if (!_entries.TryGetValue(receipt.SegmentId, out var entry) ||
            !IsDigest(receipt.Sha256) ||
            !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(entry.Sha256), Convert.FromHexString(receipt.Sha256)))
            return false;

        var next = new Dictionary<Guid, RecordingUpload>(_entries);
        next.Remove(receipt.SegmentId);
        Commit(next);
        return true;
    }

    private Dictionary<Guid, RecordingUpload> Load()
    {
        var file = new FileInfo(_ledgerPath);
        if (!file.Exists)
            return [];
        if (file.Length > MaxLedgerBytes)
            throw new InvalidDataException("The upload queue exceeds its size limit.");

        using var stream = file.OpenRead();
        var entries = JsonSerializer.Deserialize<RecordingUpload[]>(stream, new JsonSerializerOptions
        {
            MaxDepth = 5,
            AllowDuplicateProperties = false
        });
        if (entries is null || entries.Length > MaxJobs)
            throw new InvalidDataException("The upload queue format is invalid.");

        var ledger = new Dictionary<Guid, RecordingUpload>(entries.Length);
        foreach (var item in entries)
        {
            if (item is null || item.SegmentId == Guid.Empty || !IsDigest(item.Sha256) ||
                item.Attempts is < 0 or > 16 || !ledger.TryAdd(item.SegmentId, item))
                throw new InvalidDataException("The upload queue contains an invalid entry.");
        }
        return ledger;
    }

    private void Commit(Dictionary<Guid, RecordingUpload> next)
    {
        string temporary = _ledgerPath + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, next.Values.ToArray());
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, _ledgerPath, overwrite: true);
        _entries = next;
    }

    private static bool IsDigest(string? value) =>
        value?.Length == 64 && value.All(ch => ch is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f');

    private void RequireOpen() => ObjectDisposedException.ThrowIf(_lease.SafeFileHandle.IsClosed, this);
    public void Dispose() => _lease.Dispose();
}
