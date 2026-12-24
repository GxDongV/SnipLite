using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace SnipLite;

internal sealed record CoreMessage(string Kind, string? Value = null, int Sequence = 0,
    Dictionary<string, Keys>? Bindings = null, Dictionary<string, string>? Errors = null,
    Dictionary<string, string>? Titles = null);

// Both ends run on their WinForms synchronization context. Serialize writes, even
// when a modal dialog pumps the message loop or two hotkeys arrive during startup.
internal sealed class CoreLink(PipeStream pipe) : IDisposable
{
    private readonly StreamReader _reader = new(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
    private readonly StreamWriter _writer = new(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
    private readonly Queue<CoreMessage> _pending = new();
    private bool _writing, _disposed;

    public void Send(CoreMessage message)
    {
        if (_disposed) return;
        _pending.Enqueue(message);
        if (!_writing) WritePending();
    }

    private async void WritePending()
    {
        _writing = true;
        try
        {
            while (_pending.TryDequeue(out var next))
                await _writer.WriteLineAsync(JsonSerializer.Serialize(next));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { Dispose(); }
        finally { _writing = false; }
    }

    public async Task ReceiveAsync(Action<CoreMessage> handle)
    {
        try
        {
            while (!_disposed && await _reader.ReadLineAsync() is { } line)
                handle(JsonSerializer.Deserialize<CoreMessage>(line) ?? throw new InvalidDataException());
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _disposed = true;
        _pending.Clear();
        pipe.Dispose();
    }

    internal const string WorkerArgument = "--feature-host";
    internal static string PipeName(Guid id) => $"SnipLite.Feature.{id:N}";

    public static void RunWorker(Guid id, int parentId)
    {
        using var pipe = new NamedPipeClientStream(".", PipeName(id), PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        pipe.Connect(5000);
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var server) || server != parentId) return;
        using var parent = Process.GetProcessById(parentId);
        if (!string.Equals(parent.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return;
        using var link = new CoreLink(pipe);
        using var context = new TrayContext(link: link);
        Application.Run(context);
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out int id);
    [DllImport("kernel32.dll")]
    internal static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out int id);
    [DllImport("user32.dll")]
    internal static extern bool AllowSetForegroundWindow(int processId);
}
