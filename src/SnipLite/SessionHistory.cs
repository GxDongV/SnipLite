using System.IO.MemoryMappedFiles;
using System.Text;

namespace SnipLite;

// Transfer pins, unsaved fallback captures and clipboard state between workers.
// Captures already stored in the history directory are reopened by the next worker.
// The tray holds a handle, never maps the image data into its working set.
internal sealed class SessionHistory : IDisposable
{
    private readonly MemoryMappedFile _section;
    public string Name { get; }
    private SessionHistory(string name, MemoryMappedFile section) => (Name, _section) = (name, section);

    public static SessionHistory Open(string name) =>
        new(name, MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read));

    internal sealed record Pin(byte[] Png, Point Location, string? SourceText = null);
    internal sealed record State(CaptureHistory.Entry[] Captures, Pin[] Pins, int Group, uint? Sequence);

    public static SessionHistory Save(State state)
    {
        var index = new Dictionary<byte[], int>();
        foreach (var image in state.Captures.Select(c => c.Png).Concat(state.Pins.Select(p => p.Png)))
            index.TryAdd(image, index.Count);
        // Append text separately so the original image and clipboard fields stay compatible.
        var hasText = state.Pins.Any(pin => pin.SourceText != null);
        var size = 64L + state.Captures.Length * 28L + state.Pins.Length * 12L +
            index.Keys.Sum(png => 4L + png.Length);
        if (hasText) size += state.Pins.Sum(pin => 5L + Encoding.UTF8.GetByteCount(pin.SourceText ?? ""));
        var name = "SnipLite.History." + Guid.NewGuid().ToString("N");
        var section = MemoryMappedFile.CreateNew(name, size);
        try
        {
            using var output = new BinaryWriter(section.CreateViewStream());
            output.Write(index.Count);
            foreach (var image in index.Keys)
            {
                output.Write(image.Length);
                output.Write(image);
            }
            output.Write(state.Captures.Length);
            foreach (var c in state.Captures)
            {
                output.Write(index[c.Png]);
                output.Write(c.Bounds.X); output.Write(c.Bounds.Y);
                output.Write(c.Bounds.Width); output.Write(c.Bounds.Height);
                output.Write(c.Time.ToBinary());
            }
            output.Write(state.Pins.Length);
            foreach (var pin in state.Pins)
            {
                output.Write(index[pin.Png]);
                output.Write(pin.Location.X); output.Write(pin.Location.Y);
            }
            output.Write(state.Group);
            output.Write(state.Sequence.HasValue);
            if (state.Sequence is { } sequence) output.Write(sequence);
            output.Write(hasText);
            if (hasText)
                foreach (var pin in state.Pins) output.Write(pin.SourceText ?? "");
            return new(name, section);
        }
        catch { section.Dispose(); throw; }
    }

    public State Read()
    {
        using var input = new BinaryReader(_section.CreateViewStream(0, 0, MemoryMappedFileAccess.Read));
        var images = new byte[input.ReadInt32()][];
        for (var i = 0; i < images.Length; i++)
        {
            images[i] = new byte[input.ReadInt32()];
            input.BaseStream.ReadExactly(images[i]);
        }
        var captures = new CaptureHistory.Entry[input.ReadInt32()];
        for (var i = 0; i < captures.Length; i++)
            captures[i] = new(images[input.ReadInt32()],
                new(input.ReadInt32(), input.ReadInt32(), input.ReadInt32(), input.ReadInt32()),
                DateTime.FromBinary(input.ReadInt64()));
        var pins = new Pin[input.ReadInt32()];
        for (var i = 0; i < pins.Length; i++)
            pins[i] = new(images[input.ReadInt32()], new(input.ReadInt32(), input.ReadInt32()));
        var group = input.ReadInt32();
        uint? sequence = input.ReadBoolean() ? input.ReadUInt32() : null;
        // Older sections have zero-filled padding after the sequence.
        if (input.ReadBoolean())
        {
            for (var i = 0; i < pins.Length; i++)
            {
                var text = input.ReadString();
                if (text.Length > 0) pins[i] = pins[i] with { SourceText = text };
            }
        }
        return new(captures, pins, group, sequence);
    }

    public void Dispose() => _section.Dispose();
}
