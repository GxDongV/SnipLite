using System.Drawing.Imaging;
using SnipLite.ScrollCapture;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void BidirectionalScroll()
    {
        using var page = new Bitmap(160, 850);
        var random = new Random(912);
        for (var y = 0; y < page.Height; y++)
        for (var x = 0; x < page.Width; x++)
            page.SetPixel(x, y, Color.FromArgb(random.Next(256), random.Next(256), random.Next(256)));

        foreach (var fixedEdges in new[] { false, true })
        {
            var region = new Rectangle(0, 0, page.Width, 180);
            const int start = 320;
            Bitmap Slice(int top, int height) => page.Clone(new Rectangle(0, top, page.Width, height), PixelFormat.Format32bppArgb);
            Bitmap Frame(int offset)
            {
                var frame = Slice(offset, region.Height);
                if (fixedEdges)
                {
                    using var g = Graphics.FromImage(frame);
                    g.DrawImageUnscaled(page, 0, -630);
                    using var body = Slice(offset + 21, 135);
                    g.DrawImageUnscaled(body, 0, 21);
                }
                return frame;
            }
            using var host = new RecoveryHost(page) { CaptureFrame = Frame, Offset = start };
            using var session = new ScrollCaptureForm(host, region, CancellationToken.None, host.Target, autoScroll: false);
            using var first = Frame(start);
            var store = new ScrollImageStore(first);
            var type = typeof(ScrollCaptureForm);
            type.GetField("_store", CaptureMembers)!.SetValue(session, store);
            using var preview = new ScrollProgressPreview(host);
            preview.UpdateImage(store, first);
            int min = start, max = start;
            void Step(int offset)
            {
                host.Offset = offset;
                var task = (Task)type.GetMethod("SampleAsync", CaptureMembers)!.Invoke(session, null)!;
                var deadline = Environment.TickCount64 + 5000;
                while (!task.IsCompleted && Environment.TickCount64 < deadline) { Application.DoEvents(); Thread.Sleep(1); }
                Check(task.IsCompleted, "manual frame processed");
                task.GetAwaiter().GetResult();
                min = Math.Min(min, offset);
                max = Math.Max(max, offset);
                Check(store.Height == region.Height + max - min && store.ViewTop == offset - min && store.LiveTop == store.ViewTop,
                    $"page offset {offset}, fixed={fixedEdges}, height={store.Height}, viewport={store.ViewTop}, edges={store.FixedEdges}");
                using var frame = Frame(offset);
                preview.UpdateImage(store, frame);
            }

            foreach (var offset in new[] { 273, 219, 156, 100, 156, 218, 274, 343, 408, 453, 417, 361, 300, 240, 179, 126, 76 })
                Step(offset);
            Check(store.Count == 9 && store.Latest.Height == 24 && preview.LatestHeight == 24, "only new rows stored after crossing both ends");
            Check(store.FixedEdges == (fixedEdges ? new Padding(0, 21, 0, 24) : Padding.Empty), "fixed UI detected on initial upward movement");
            using var expected = Slice(min, store.Height);
            if (fixedEdges)
            {
                using var g = Graphics.FromImage(expected);
                using var header = Slice(630, 21);
                using var footer = Slice(786, 24);
                g.DrawImageUnscaled(header, 0, 0);
                g.DrawImageUnscaled(footer, 0, expected.Height - 24);
            }
            using (var image = store.Build()) AssertPixels(image, expected, expected.Height);
            using (var rendered = new Bitmap(page.Width, store.Height))
            {
                using (var g = Graphics.FromImage(rendered))
                    preview.DrawStrips(g, new Rectangle(Point.Empty, rendered.Size), 0, rendered.Height);
                AssertPixels(rendered, expected, expected.Height);
            }

            Step(113);
            store.MoveView(store.Tail);
            type.GetField("_statusBeforeReview", CaptureMembers)!.SetValue(session, "manual");
            type.GetMethod("EndReview", CaptureMembers)!.Invoke(session, null);
            Check(store.ViewTop == 37, "leaving review restores the actual page, even in the middle");
            store.Trim(true, 63);
            store.Trim(false, store.Height - 44);
            using var kept = store.Build();
            Step(55);
            Check(store.KeepTop == 84 && store.KeepBottom == store.Height - 44, "both trims remain anchored on prepend");
            using (var image = store.Build()) AssertPixels(image, kept, kept.Height);
            Check(store.Undo() && store.KeepTop == 63 && store.LiveTop == 0, "undo restores top boundary and last upward frame");
            using (var image = store.Build()) AssertPixels(image, kept, kept.Height);
            Check(store.Undo() && store.LiveTop == store.Tail, "chronological undo returns to earlier bottom extension");
            Check(store.Undo() && store.LiveTop == store.Tail && store.Height == 180 + 408 - 100, "undo can remove either end");
            Check(host.Target.Steps == 0, "bidirectional capture never injects wheels");
        }
    }
}
