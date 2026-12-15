using SnipLite;

namespace SnipLiteChecks;

internal static partial class Program
{
    private static void CheckTextPinDrag()
    {
        var settings = new AppSettings { PinAutoOcr = false, HistoryImageLimit = 0, PinShadow = false, FlashNewPin = false };
        var area = Screen.PrimaryScreen!.WorkingArea;
        var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        using var pin = new PinForm(new Bitmap(240, 120), center, settings: settings);
        pin.Show();
        Application.DoEvents();
        var type = typeof(PinForm);
        T Field<T>(string name) => (T)type.GetField(name, CaptureMembers)!.GetValue(pin)!;
        type.GetField("_ocrDocument", CaptureMembers)!.SetValue(pin,
            new OcrDocument([new RecognizedWord("文字覆盖整张贴图", new RectangleF(0, 0, 240, 120), 0)]));
        void Drag(Keys modifiers, bool select) => WithModifiers(modifiers, () =>
        {
            void Mouse(string name, int x) => type.GetMethod(name, CaptureMembers)!.Invoke(pin,
                [new MouseEventArgs(MouseButtons.Left, 1, x, 60, 0)]);
            var before = pin.Location;
            Mouse("OnMouseMove", 80);
            Check(pin.Cursor == (select ? Cursors.IBeam : Cursors.Default), $"text cursor with {modifiers}");
            Mouse("OnMouseDown", 80);
            Check(pin.Capture && Field<bool>("_selectingText") == select && Field<bool>("_dragging") != select,
                $"drag intent with {modifiers}, direct={settings.PinDirectTextSelection}");
            if (select) Mouse("OnMouseMove", 120);
            else type.GetMethod("MovePin", CaptureMembers)!.Invoke(pin, [Field<Point>("_grab") + new Size(40, 0)]);
            Mouse("OnMouseUp", 120);
            Check(!pin.Capture && (Field<int>("_textEnd") >= 0) == select &&
                pin.Location == (select ? before : before + new Size(40, 0)), "drag moves the pin or selects text exclusively");
        });
        Drag(Keys.None, true);
        Drag(Keys.Control, false);
        settings.PinDirectTextSelection = false;
        Drag(Keys.Control, true);
        Drag(Keys.None, false);
        settings.PinTextModifier = Keys.Shift;
        Drag(Keys.Shift, true);
        settings.PinDirectTextSelection = true;
        Drag(Keys.Shift, false);
        pin.Close();
    }

    private static void PinFlashChecks()
    {
        var settings = new AppSettings { PinAutoOcr = false, HistoryImageLimit = 0, PinShadow = false,
            ActivateNewPin = false, FlashNewPin = true, PinTranslucentFlash = true };
        using var pin = new PinForm(new Bitmap(200, 140), opacityPercent: 85, settings: settings);
        var type = typeof(PinForm);
        T Read<T>(string field) => (T)type.GetField(field, CaptureMembers)!.GetValue(pin)!;
        var timer = Read<System.Windows.Forms.Timer>("_flashTimer");
        void Tick() => timer.GetType().GetMethod("OnTick", CaptureMembers)!.Invoke(timer, [EventArgs.Empty]);
        pin.Show();
        Application.DoEvents();
        Check(timer.Enabled && pin.Opacity == .65, "new pin flashes immediately");
        Tick();
        Check(!timer.Enabled && pin.Opacity == .85, "a single tick restores the configured opacity");
        type.GetMethod("Flash", CaptureMembers)!.Invoke(pin, [1]);
        type.GetMethod("OnMouseDown", CaptureMembers)!.Invoke(pin,
            [new MouseEventArgs(MouseButtons.Left, 1, 100, 70, 0)]);
        Check(pin.Capture && Read<bool>("_dragging") && !timer.Enabled && pin.Opacity == .85,
            "the first press interrupts the flash and starts dragging");
        var origin = pin.Location;
        var cursor = Read<Point>("_grab") + new Size(12, 8);
        type.GetMethod("MovePin", CaptureMembers)!.Invoke(pin, [cursor]);
        Check(pin.Location == origin + new Size(12, 8), "first drag moves the pin before any timer tick");
        pin.Close();
    }

    private static void LongPinChecks()
    {
        var work = Screen.PrimaryScreen!.WorkingArea;
        var center = new Point(work.Left + work.Width / 2, work.Top + work.Height / 2);
        var settings = new AppSettings { PinAutoOcr = false, PinZoomAtCursor = false, FlashNewPin = false,
            PinShadow = true, PinSmoothScaling = true, HistoryImageLimit = 0, ActivateNewPin = false };
        using var pin = new PinForm(new Bitmap(640, 24000), center, settings: settings);
        using (var graphics = Graphics.FromImage(pin.Image))
        {
            graphics.Clear(Color.Navy);
            graphics.FillRectangle(Brushes.Orange, 0, 12000, 640, 12000);
        }
        var type = typeof(PinForm);
        T Field<T>(string name) => (T)type.GetField(name, CaptureMembers)!.GetValue(pin)!;
        void Move(int dx, int dy)
        {
            type.GetField("_grab", CaptureMembers)!.SetValue(pin, center);
            type.GetMethod("MovePin", CaptureMembers)!.Invoke(pin, [new Point(center.X + dx, center.Y + dy)]);
            pin.Update();
        }
        void Wheel(int delta) => type.GetMethod("OnMouseWheel", CaptureMembers)!.Invoke(pin,
            [new MouseEventArgs(MouseButtons.None, 0, pin.Width / 2, pin.Height / 2, delta)]);
        pin.Show();
        Application.DoEvents();
        Check(pin.Height == work.Height && Field<float>("_scale") < .1f, "full long image fits on first pin");
        var before = Field<float>("_scale");
        Wheel(120);
        pin.Update();
        Check(Math.Abs(Field<float>("_scale") / before - 1.1) < .001 && Field<Point>("_offset").Y > 0,
            "wheel zooms smoothly from a sub-10 percent fit");
        Check(pin.Height == work.Height && Field<Size>("_scaledSize").Height > work.Height, "screen height does not limit zoom");
        Wheel(-120);
        Check(Math.Abs(Field<float>("_scale") - before) < .0001, "wheel can return to fit");
        type.GetMethod("Reset", CaptureMembers)!.Invoke(pin, null);
        pin.Update();
        Check(Field<Size>("_scaledSize") == pin.Image.Size && pin.Height == work.Height, "original scale without a 24000px HWND");
        var offset = Field<Point>("_offset");
        Move(0, -75);
        Check(Field<Point>("_offset").Y == offset.Y + 75, "drag pans at original scale");
        var doc = OcrDocument.FromCharacters([new RecognizedCharacter("test", new RectangleF(100, 12000, 40, 20), "")]);
        type.GetField("_ocrDocument", CaptureMembers)!.SetValue(pin, doc);
        var pt = new Point(112, 12008 - Field<Point>("_offset").Y);
        Check((int)type.GetMethod("HitText", CaptureMembers)!.Invoke(pin, [pt, false])! == 0, "OCR hit after pan");
        using (var pixels = new Bitmap(pin.Width, pin.Height))
        {
            pin.DrawToBitmap(pixels, pin.ClientRectangle);
            Check(pixels.GetPixel(pt.X, pt.Y).ToArgb() == Color.Orange.ToArgb()
                && pixels.GetPixel(pt.X, pt.Y - 24).ToArgb() == Color.Navy.ToArgb(), "visible pixels use same offset as OCR");
        }
        Wheel(-120);
        pin.Update();
        var cache = Field<Bitmap>("_scaledCache");
        Check(cache.Height <= work.Height + 512 && cache.Height < pin.Image.Height, "bounded display cache");
        var area = Field<Rectangle>("_cacheArea");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 80; i++) Move(i % 2 == 0 ? 1 : -1, -2);
        Console.WriteLine($"80 small pan updates {clock.ElapsedMilliseconds} ms, cache {cache.Size}");
        Check(Field<Rectangle>("_cacheArea") == area && Field<Bitmap>("_scaledCache") == cache, "pan reuses sampled pixels");
        Move(0, -220);
        Check(Field<Rectangle>("_cacheArea") != area, "long drag replenishes visible pixels");
        Move(70, 0);
        var anchor = new Point(pin.Left + 37, pin.Top + 30);
        double ImageY() => (anchor.Y - pin.Top + Field<Point>("_offset").Y) / (double)Field<Size>("_scaledSize").Height;
        var originalY = ImageY();
        type.GetMethod("SetScale", CaptureMembers)!.Invoke(pin, [2f, anchor, Screen.PrimaryScreen!]);
        Check(Math.Abs(originalY - ImageY()) * 24000 < 1, "zoom at the edge preserves the same image row");
        type.GetMethod("SetScale", CaptureMembers)!.Invoke(pin, [before, anchor, Screen.PrimaryScreen!]);
        Check(work.Contains(pin.Bounds) && Field<Point>("_offset") == Point.Empty, "zoom back to fit restores the full image");
        pin.Update();
        pin.Hide();
        Check(Field<Bitmap?>("_scaledCache") == null, "hidden pin releases its scaled cache");
        pin.Show();
        pin.Refresh();
        Check(Field<Bitmap?>("_scaledCache") != null, "restoring a pin rebuilds its scaled cache");
        Check(pin.Image.Size == new Size(640, 24000), "pan and zoom preserve original");
        pin.Close();
    }
}
