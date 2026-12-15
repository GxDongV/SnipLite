using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace SnipLite;

// Owned by the feature process. No timer, disk state or reference from the resident tray.
internal sealed class TranslationCache(long capacity = 8 * 1024 * 1024)
{
    internal static TranslationCache Shared { get; } = new();

    private readonly record struct Key(TranslationProviderKind Kind, Guid Configuration, string Source,
        string Target, string Digest);
    private sealed record Entry(Key Key, PageTranslation Page, long Size);
    private readonly Lock _gate = new();
    private readonly Dictionary<Key, LinkedListNode<Entry>> _completed = [];
    private readonly LinkedList<Entry> _recent = [];
    private readonly Dictionary<Key, Pending> _pending = [];
    private long _bytes;

    private sealed class Pending
    {
        internal readonly TaskCompletionSource<PageTranslation> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal event Action<int>? Progress;
        internal bool HasViewers => Volatile.Read(ref Progress) != null;
        internal void Report(int count) => Progress?.Invoke(count);
    }

    // Length prefixes distinguish e.g. ["ab","c"] and ["a","bc"]. Ignore pixel coordinates.
    private static string Digest(string context, string[] texts)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Append(string value)
        {
            Span<byte> length = stackalloc byte[sizeof(int)];
            BitConverter.TryWriteBytes(length, value.Length);
            hash.AppendData(length);
            hash.AppendData(MemoryMarshal.AsBytes(value.AsSpan()));
        }
        Append(context);
        foreach (var text in texts) Append(text);
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal async Task<PageTranslation> TranslateAsync(TranslationProviderKind kind, ITranslationProvider provider,
        string context, string[] texts, string source, string target, bool force, Action<int> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var key = new Key(kind, provider.ConfigurationId, source, target, Digest(context, texts));
        Pending work;
        void Report(int count) => progress(count);
        bool start = false;
        lock (_gate)
        {
            // Refresh bypasses completed results only. A second refresh joins the same request.
            if (_pending.TryGetValue(key, out var active)) work = active;
            else
            {
                if (!force && _completed.TryGetValue(key, out var hit))
                {
                    _recent.Remove(hit);
                    _recent.AddFirst(hit);
                    return hit.Value.Page;
                }
                work = new();
                _pending.Add(key, work);
                start = true;
            }
            work.Progress += Report;
        }

        // A closing panel stops waiting immediately. Other viewers and a quick reopen can
        // still use the response to a request that has already been sent.
        void Detach() => work.Progress -= Report;
        using var registration = token.Register(Detach);
        try
        {
            if (start) _ = RunAsync(key, work, provider, context, texts);
            return await work.Completion.Task.WaitAsync(token);
        }
        finally { Detach(); }
    }

    private async Task RunAsync(Key key, Pending work, ITranslationProvider provider, string context, string[] texts)
    {
        try
        {
            if (!work.HasViewers) throw new OperationCanceledException();
            PageTranslation result;
            if (provider is IPageTranslationProvider page)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                result = await page.TranslatePageAsync(context, texts, key.Source, key.Target, timeout.Token);
                timeout.Token.ThrowIfCancellationRequested();
            }
            else result = await TranslateBlocksAsync(key, work, provider, texts);

            lock (_gate)
            {
                if (result.Missing == 0 && result.Results.Length == texts.Length &&
                    provider.ConfigurationId == key.Configuration && result.Results.All(r => !string.IsNullOrWhiteSpace(r.Text)))
                    Remember(key, result);
                _pending.Remove(key);
                work.Completion.SetResult(result);
            }
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _pending.Remove(key);
                work.Completion.SetException(ex);
                _ = work.Completion.Task.Exception; // All waiting panels may have closed.
            }
        }
    }

    private void Remember(Key key, PageTranslation result)
    {
        // Budget UTF-16 strings plus a conservative allowance for nodes, keys and array entries.
        long size = 640 + result.Results.Sum(r => 112L + 2L * r.Text.Length + 2L * (r.DetectedLanguage?.Length ?? 0));
        if (_completed.Remove(key, out var previous))
        {
            _recent.Remove(previous);
            _bytes -= previous.Value.Size;
        }
        if (size > capacity) return;
        while (_bytes + size > capacity && _recent.Last is { } oldest)
        {
            _recent.RemoveLast();
            _completed.Remove(oldest.Value.Key);
            _bytes -= oldest.Value.Size;
        }
        _completed.Add(key, _recent.AddFirst(new Entry(key, result, size)));
        _bytes += size;
    }

    private static async Task<PageTranslation> TranslateBlocksAsync(Key key, Pending work,
        ITranslationProvider provider, string[] texts)
    {
        using var cancellation = new CancellationTokenSource();
        var results = new TranslationResult[texts.Length];
        var groups = Enumerable.Range(0, texts.Length).GroupBy(i => texts[i], StringComparer.Ordinal);
        var pending = new ConcurrentQueue<IGrouping<string, int>>(groups);
        int completed = 0;
        void BeforeChunk()
        {
            // A provider may split one long block into many HTTP requests.
            if (!work.HasViewers || provider.ConfigurationId != key.Configuration) cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        }

        // Keep the existing two-worker limit and fan out duplicates within this page only.
        async Task TranslateNextAsync()
        {
            try
            {
                while (work.HasViewers && provider.ConfigurationId == key.Configuration && pending.TryDequeue(out var group))
                {
                    cancellation.Token.ThrowIfCancellationRequested();
                    var result = await provider.TranslateAsync(group.Key, key.Source, key.Target, cancellation.Token, BeforeChunk);
                    foreach (var index in group) results[index] = result;
                    work.Report(Interlocked.Add(ref completed, group.Count()));
                }
            }
            catch
            {
                cancellation.Cancel();
                throw;
            }
        }
        await Task.WhenAll(TranslateNextAsync(), TranslateNextAsync());
        if (completed != texts.Length) throw new OperationCanceledException();
        return new(results, 0);
    }
}
