using System.Drawing.Imaging;
using SnipLite.ScrollCapture;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void BidirectionalScroll()
    {
        CheckTrimWheel();
        CheckPreviewWheelRouting();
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

    private static void CheckPreviewWheelRouting()
    {
        using var frame = new Bitmap(160, 1200);
        using var host = new RecoveryHost(frame);
        using var store = new ScrollImageStore(frame);
        using var preview = new ScrollProgressPreview(host) { Location = new(-20000, -20000) };
        _ = preview.Handle;
        int Px(int value) => (int)Math.Round(value * preview.DeviceDpi / 96d);
        preview.ClientSize = new Size(Px(194), Px(410));
        preview.UpdateImage(store, frame);
        var bounds = preview.ImageBounds;
        int center = bounds.Left + bounds.Width / 2;
        void Wheel(int y, int notches)
        {
            var point = preview.PointToScreen(new Point(center, y));
            SendLanguageListMessage(preview.Handle, 0x020A, notches * 120 << 16, (point.Y << 16) | (point.X & 0xffff));
        }
        foreach (bool top in new[] { true, false })
        {
            int y = top ? bounds.Top - Px(5) : bounds.Bottom + Px(5);
            int sign = top ? -1 : 1;
            int Trimmed() => top ? store.KeepTop : store.Height - store.KeepBottom;
            for (int i = 0; i < 6; ++i) Wheel(y, sign);
            Check(Trimmed() == 51, $"hovered {(top ? "top" : "bottom")} grip accelerates after six WM_MOUSEWHEEL messages (actual {Trimmed()})");
            foreach (int expected in new[] { 50, 49, 46, 40, 30, 0 })
            {
                Wheel(y, -sign);
                Check(Trimmed() == expected, $"reverse wheel accelerates back to the original edge (expected {expected}, actual {Trimmed()})");
            }
            Wheel(y, -sign);
            Check(Trimmed() == 0, "restoring stops at the image edge");
            Wheel(y, 6 * sign);
            Check(Trimmed() == 51, "changing direction at the edge starts a fresh sequence");
            Wheel(y + 1, sign);
            int after = Trimmed();
            Check(after > 51, "the original pointer still adjusts the grip after it moves away");
            Wheel(y, -sign);
            Check(Trimmed() == after - 1, "reversing at the original pointer restores exactly one row");
            Wheel(bounds.Top + bounds.Height / 2, sign);
            Check(preview.TrimRow is null && Trimmed() == after - 1, "moving to the image switches back to navigation");
            Wheel(y, sign);
            Check(Trimmed() == after - 1, "the previous grip position no longer trims after navigation");
        }

        store.Trim(true, 0);
        int grip = bounds.Top - Px(5);
        void Mouse(string method) => typeof(ScrollProgressPreview).GetMethod(method, CaptureMembers)!
            .Invoke(preview, [new MouseEventArgs(MouseButtons.Left, 1, center, grip, 0)]);
        Mouse("OnMouseDown");
        Wheel(grip, -6);
        Mouse("OnMouseUp");
        Check(store.KeepTop == 51, "holding and releasing the grip preserves an accelerated wheel adjustment");
        Wheel(grip, 1);
        Check(store.KeepTop == 50, "the pointer can keep trimming after releasing the moving grip");
        SendLanguageListMessage(preview.Handle, 0x02A3, 0, 0); // WM_MOUSELEAVE
        Wheel(grip, -1);
        Check(preview.TrimRow is null && store.KeepTop == 50, "leaving the preview clears the previous wheel target");

        using var owner = new ScrollCaptureForm(host, new Rectangle(0, 0, 160, 120), CancellationToken.None, host.Target, autoScroll: false);
        typeof(ScrollCaptureForm).GetField("_progress", CaptureMembers)!.SetValue(owner, preview);
        store.Trim(true, 0);
        var screen = preview.PointToScreen(new Point(center, grip));
        SendLanguageListMessage(owner.Handle, 0x020A, -720 << 16, (screen.Y << 16) | (screen.X & 0xffff));
        Check(store.KeepTop == 51, "a wheel message sent to the toolbar uses the preview's screen coordinates");
        Wheel(grip, 1);
        Check(store.KeepTop == 50, "owner and preview share a single grip target");
        Wheel(grip, 5);
        Check(store.KeepTop == 0, "combined reverse events restore the same distance across window routing");
    }

    private static void CheckTrimWheel()
    {
        foreach (int direction in new[] { 1, -1 })
        {
            int delta = direction * SystemInformation.MouseWheelScrollDelta;
            var wheel = new TrimWheel();
            Check(wheel.Advance(delta, 0) == direction && wheel.Advance(delta, 250) == direction,
                "slow wheel movement advances a single source row");
            wheel.Reset();
            int[] expected = [1, 1, 3, 6, 10, 30, 60, 120, 220, 400, 650, 1000];
            for (int i = 0; i < expected.Length; i++)
            {
                int step = direction * wheel.Advance(delta, i == 11 ? 340 : i * 30, 28000);
                Check(step == expected[i], $"notch {i + 1} follows the sliding-window curve");
            }
            Check(wheel.Advance(delta, 340) == 0, "same-timestamp bursts cannot exceed the budget");
            Check(wheel.Advance(-delta, 345) == -direction, "reversing never inherits acceleration");
            int Flick(int interval)
            {
                wheel.Reset();
                int rows = 0;
                for (int i = 0; i < 6; i++)
                    rows += direction * wheel.Advance(delta, interval * i, 10000);
                return rows;
            }
            Check(Flick(30) == 51 && Flick(90) == 23, "six notches in 150 ms travel farther than six in 450 ms");
            Check(Flick(250) == 6, "spaced single notches always stay precise");
            wheel.Reset();
            Check(wheel.Advance(delta * 3, 0) == direction * 5 &&
                wheel.Advance(delta * 2, 250) == direction * 16 &&
                wheel.Advance(delta, 349) == direction * 30,
                "a short finger lift and combined wheel messages preserve the sixth-notch threshold");
            Check(wheel.Advance(delta, 350) == direction * 6, "only expired notches leave the window at 350 ms");
            Check(wheel.Advance(delta, 700) == direction, "a full window without input restores precision");
            wheel.Reset();
            Check(wheel.Advance(delta * 6, 0) == direction * 51, "a batched flick applies all six steps in sequence");
            wheel.Reset();
            Check(wheel.Advance(delta, 1) == direction, "a new drag always starts in precision mode");
            wheel.Reset();
            var fine = new TrimWheel();
            for (int i = 0; i < 10; i++)
            {
                int step = wheel.Advance(delta, i * 40);
                int partial = 0;
                for (int j = 0; j < 4; j++)
                    partial += fine.Advance(delta / 4, i * 40 + j * 10);
                Check(partial == step, "quarter-notch events preserve the same acceleration as a standard wheel");
            }
            wheel.Reset();
            Check(wheel.Advance(delta * 50, 0) == direction * 1000, "a single oversized message cannot exceed the cap");
            int total = 0;
            for (int ms = 1; ms <= 2000; ms++)
            {
                var step = direction * wheel.Advance(delta, ms);
                if (ms > 1000) total += step;
            }
            Check(total is >= 19999 and <= 20000, "sustained free spin is speed limited");
            Check(wheel.Advance(delta, 2500) == direction, "a pause restores precision without replaying excess movement");
            wheel.Reset();
            int remaining = 80;
            for (int ms = 0; ms < 1000; ms += 5)
                remaining -= direction * wheel.Advance(delta * 10, ms, remaining);
            Check(remaining >= 35, "short selections slow down near the opposite grip");
            wheel.Reset();
            Check(wheel.Advance(delta / 2, 0) == 0 && wheel.Advance(delta / 2, 10) == direction &&
                wheel.Advance(delta / 2, 250) == 0 && wheel.Advance(delta / 2, 260) == direction,
                "high-resolution wheel speed is based on notches, not partial messages");
            Check(wheel.Advance(delta / 2, 270) == 0 && wheel.Advance(-delta, 280) == -direction,
                "fractional motion does not cancel the first reverse notch");
        }
    }
}
