using System.Diagnostics;
using System.Runtime.InteropServices;
using SnipLite.Plugin.Abstractions;

namespace SnipLite.ScrollCapture;

internal class ScrollCaptureForm : ScrollCaptureOverlay
{
    private const int SampleIntervalMilliseconds = 40;
    private const int StableSamplesRequired = 3;
    private const int WheelResponseTimeoutMilliseconds = 750;

    private readonly IPluginHost _host;
    private readonly Rectangle _region;
    private readonly ScrollStepSize _stepSize;
    private readonly ScrollTargetWait _targetWait = new();
    private readonly IScrollTarget _scrollTarget;
    private bool _waitingForTarget;
    private readonly CancellationTokenSource _lifetime;
    private readonly CancellationTokenRegistration _cancellation;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = SampleIntervalMilliseconds };
    private readonly ScrollStatus _status = new();
    private readonly ScrollButton _pause = new() { Glyph = "pause" };
    private readonly ScrollButton _undo = new() { Glyph = "undo" };
    private readonly Button _trimAbove;
    private readonly Button _trimBelow;
    private readonly ScrollButton _finish = new() { Glyph = "finish", Primary = true };
    private readonly ScrollButton _cancel = new() { Glyph = "close" };
    private readonly ScrollToggle _automatic = new();
    private readonly ScrollCard _card = new();
    private readonly ToolTip _tips = new();
    private readonly Font _uiFont = new("Microsoft YaHei UI", 9f);
    private AutoScrollController? _scroller;
    private bool _awaitingScroll;
    private long _scrollIssuedAt;
    private int _unchangedAttempts;
    private int _uncertainFrames;
    private bool _finishRequested;
    private bool _finishing;
    private ScrollImageStore? _store;
    private FrameSample? _pending;
    private FrameSample? _lastManualSample;
    private int _stableSamples;
    private PluginImage? _result;
    private CaptureOutline? _outline;
    private ScrollProgressPreview? _progress;
    private bool _reviewPending;
    private string? _statusBeforeReview;
    private string _statusMessage = "";
    private bool _paused;
    private bool _autoStopped;
    private bool _busy;
    private bool _closeRequested;
    private int _generation;

    private string T(string en, string zh, string? tw = null) => new PluginText(en, zh, tw).Get(_host.Language);
    protected override bool ShowWithoutActivation => true;

    public ScrollCaptureForm(IPluginHost host, Rectangle region, CancellationToken cancellationToken,
        IScrollTarget? scrollTarget = null, bool autoScroll = true, Action<bool>? saveAutoScroll = null)
    {
        _host = host; _region = region; _stepSize = new ScrollStepSize(region.Height);
        _scrollTarget = scrollTarget ?? new WindowScrollTarget(region);
        _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // All bounds are computed in device pixels below. Avoid a second WinForms
        // scaling pass changing the compact toolbar's layout on first display.
        AutoScaleMode = AutoScaleMode.None;
        Text = T("Scrolling screenshot", "长截图", "捲動截圖");
        Font = _uiFont;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; KeyPreview = true;
        _card.Dock = DockStyle.Fill;
        _undo.Text = T("Undo", "撤销", "復原");
        _finish.Text = T("Finish", "完成");
        _cancel.Text = T("Cancel", "取消");
        _automatic.Checked = autoScroll;
        _automatic.Text = T("Auto scroll", "自动滚动", "自動捲動");
        _trimAbove = TrimButton(true, T("Remove above selection", "删除选框以上内容", "刪除選框以上內容"));
        _trimBelow = TrimButton(false, T("Remove below selection", "删除选框以下内容", "刪除選框以下內容"));
        _automatic.TabIndex = 0; _pause.TabIndex = 1; _undo.TabIndex = 2;
        _trimAbove.TabIndex = 3; _trimBelow.TabIndex = 4; _finish.TabIndex = 5; _cancel.TabIndex = 6;
        _tips.SetToolTip(_undo, T("Undo last strip", "撤销上一段", "復原上一段"));
        // Standalone updates also run on hosts whose v1 SDK predates this property.
        var showHints = typeof(IPluginHost).GetProperty(nameof(IPluginHost.ShowShortcutHints))?.GetValue(host) is not false;
        _tips.SetToolTip(_cancel, showHints ? T("Cancel capture (Esc)", "取消截图（Esc）", "取消截圖（Esc）")
            : T("Cancel capture", "取消截图", "取消截圖"));
        _card.Controls.AddRange(new Control[] { _automatic, _pause, _undo, _trimAbove, _trimBelow, _finish, _cancel, _status });
        Controls.Add(_card);
        SizeForDpi();
        SetStatus(T("Preparing capture…", "正在准备截图…", "正在準備截圖…"));
        UpdateButtons();
        _pause.Click += (_, _) =>
        {
            EndReview();
            _autoStopped = false;
            _paused = !_paused; _generation++; ResetStability(); _unchangedAttempts = 0;
            if (_paused && _progress is null) UpdateProgress();
            if (!_paused && _progress is not null && _progress.Bounds.IntersectsWith(_region)) CloseProgress();
            // After a pause the page may have moved. Confirm it against the last
            // accepted image before issuing another wheel message.
            _awaitingScroll = !_paused; _scrollIssuedAt = 0;
            _waitingForTarget = false; _targetWait.Reset();
            if (_paused) { _scroller?.Dispose(); _scroller = null; }
            else if (_automatic.Checked) PrepareAutoScroll();
            UpdateButtons();
            if (!_paused && !_automatic.Checked)
                ShowManualReady();
            else
                SetStatus(_paused ? T("Paused. Return to the last captured position before resuming.", "已暂停，恢复前请回到最后成功的位置。") : T("Capturing. The pointer can move freely; use Pause to stop scrolling.", "捕获中，鼠标可自由移动，点击暂停可停止滚动。"));
        };
        _automatic.CheckedChanged += (_, _) =>
        {
            EndReview();
            saveAutoScroll?.Invoke(_automatic.Checked);
            _generation++; ResetStability(); _awaitingScroll = false; _unchangedAttempts = 0;
            _waitingForTarget = false; _targetWait.Reset();
            _scroller?.Dispose(); _scroller = null;
            _scrollIssuedAt = 0;
            if (!_automatic.Checked && _autoStopped)
            {
                _autoStopped = _paused = false;
                if (_progress?.Bounds.IntersectsWith(_region) == true) CloseProgress();
            }
            UpdateButtons();
            if (_store is not null && !_paused && _automatic.Checked)
            {
                _awaitingScroll = true;
                PrepareAutoScroll();
            }
            else if (_store is not null && !_paused)
                ShowManualReady();
        };
        _undo.Click += (_, _) =>
        {
            if (_busy || _store is null) return;
            try
            {
                if (_store.Undo())
                {
                    EndReview();
                    _stepSize.ViewportHeight = _region.Height - _store.FixedEdges.Vertical;
                    _autoStopped = false;
                    _paused = true; _generation++; ResetStability(); _awaitingScroll = false;
                    _scroller?.Dispose(); _scroller = null; UpdateButtons();
                    UpdateProgress();
                    SetStatus(T("Undone. Scroll back to the previous captured position, then resume.", "已撤销，请滚回上一段成功的位置后继续。"));
                }
            }
            catch (Exception ex) { Fail(ex); }
        };
        _finish.Click += async (_, _) => await FinishAsync();
        _cancel.Click += (_, _) => Close();
        _timer.Tick += async (_, _) => await SampleAsync();
        _cancellation = _lifetime.Token.Register(() =>
        {
            try
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    if (InvokeRequired) BeginInvoke(() => { if (!IsDisposed) Close(); });
                    else Close();
                }
            }
            catch (InvalidOperationException) { }
        });
        host.StyleWindow(this);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SizeForDpi();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        SizeForDpi();
        UpdateProgress();
    }

    private void SizeForDpi()
    {
        ClientSize = new Size((int)Math.Round(584 * DeviceDpi / 96f), (int)Math.Round(94 * DeviceDpi / 96f));
        using var outline = ScrollDrawing.Rounded(ClientRectangle, 7 * DeviceDpi / 96f);
        var previous = Region;
        Region = new Region(outline);
        previous?.Dispose();
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_card?.Parent != this) return;
        int Px(int value) => (int)Math.Round(value * DeviceDpi / 96f);
        var x = Px(12); var gap = Px(6); var y = Px(12); var height = Px(32);
        var toggleWidth = Px(124);
        _automatic.Bounds = new Rectangle(x, y, toggleWidth, height); x += toggleWidth + Px(12);
        var buttonWidth = Math.Max(Px(66), (_card.Width - x - Px(12) - 5 * gap - 2 * height) / 4);
        foreach (var button in new Button[] { _pause, _undo, _trimAbove, _trimBelow, _finish, _cancel })
        {
            var width = button == _trimAbove || button == _trimBelow ? height :
                button == _pause ? buttonWidth + Px(10) : button == _undo ? buttonWidth - Px(10) : buttonWidth;
            button.Bounds = new Rectangle(x, y, width, height); x += width + gap;
        }
        _status.Bounds = new Rectangle(Px(12), Px(50), _card.Width - Px(24), _card.Height - Px(54));
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            var position = ToolbarBounds(_region, Size, Screen.AllScreens.Select(s => s.WorkingArea));
            if (position is null) throw new InvalidOperationException(T("Leave room above, below or beside the selection for the capture controls. Select a smaller region.", "请在选区上方、下方或侧面留出控制条空间，缩小选区后重试。"));
            Bounds = position.Value;
            _outline = new CaptureOutline(_region, ScrollPalette.For(this).Accent); _outline.Show(this);
            if (_scrollTarget is WindowScrollTarget native && native.Window != 0) SetForegroundWindow(native.Window);
            if (_automatic.Checked) PrepareAutoScroll();
            _busy = true; UpdateButtons();
            await Task.Delay(160, _lifetime.Token);
            using var first = _host.CaptureRegion(_region);
            _store = new ScrollImageStore(first);
            UpdateProgress(first);
            _host.Log($"Scroll capture started: plugin={typeof(ScrollCaptureForm).Assembly.GetName().Version}; region={_region}; automatic={_automatic.Checked}; target={(_scrollTarget as WindowScrollTarget)?.Description}");
            if (!_automatic.Checked && !_paused)
                ShowManualReady();
            else
                SetStatus(_paused ? T("Automatic scrolling could not start. Try manual mode.", "自动滚动无法启动，可切换为手动模式。") :
                    T("Scrolling automatically. The pointer can move freely; pause or finish at any time.", "正在自动滚动，鼠标可自由移动，可随时暂停或完成。"));
            _timer.Start();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { _closeRequested = true; }
        catch (Exception ex) { Fail(ex); _closeRequested = true; }
        finally { EndWork(); }
    }

    internal static Rectangle? ToolbarBounds(Rectangle region, Size size, IEnumerable<Rectangle> areas)
    {
        foreach (var area in PreferredWorkAreas(region, areas))
        {
            if (size.Width > area.Width || size.Height > area.Height) continue;
            var x = Math.Clamp(region.Left, area.Left, area.Right - size.Width);
            var y = Math.Clamp(region.Top, area.Top, area.Bottom - size.Height);
            foreach (var point in new[] { new Point(x, region.Top - size.Height - 8), new Point(x, region.Bottom + 8),
                         new Point(region.Left - size.Width - 8, y), new Point(region.Right + 8, y),
                         area.Location, new Point(area.Right - size.Width, area.Bottom - size.Height) })
            {
                var rect = new Rectangle(point, size);
                if (area.Contains(rect) && !rect.IntersectsWith(region)) return rect;
            }
        }
        return null;
    }

    private async Task SampleAsync()
    {
        if ((GetAsyncKeyState(0x1B) & 0x8000) != 0) { Close(); return; }
        if (_busy || _store is null || _lifetime.IsCancellationRequested) return;
        if (_paused || _statusBeforeReview is not null) return;
        if (_automatic.Checked)
        {
            if (_scroller?.CheckTarget() != true) { TargetUnavailable(); return; }
            if (_waitingForTarget)
            {
                _waitingForTarget = false; _targetWait.Reset(); ResetStability();
                _host.Log("Automatic scroll target recovered; confirming frame before continuing.");
                SetStatus(T("Target available again. Continuing capture.", "目标已恢复，正在继续截图。"));
            }
        }
        if (_automatic.Checked && !_awaitingScroll)
        {
            IssueScroll(_stepSize.Notches);
            return;
        }
        _busy = true;
        var generation = _generation;
        try
        {
            var sampleStarted = Stopwatch.GetTimestamp();
            using var frame = _host.CaptureRegion(_region);
            var captureTime = Stopwatch.GetElapsedTime(sampleStarted);
            var store = _store;
            var previous = store.LastSample;
            var fixedEdges = store.FixedEdges;
            var firstMovement = store.Count == 1;
            var automatic = _automatic.Checked;
            var pending = _pending;
            var stableSamples = _stableSamples;
            var lastManualSample = _lastManualSample;
            long? wheelElapsed = automatic && _scrollIssuedAt != 0 ? Environment.TickCount64 - _scrollIssuedAt : null;
            var estimatedOffset = automatic ? _stepSize.EstimatedOffset : 0;
            var referenceTop = store.LiveTop;
            var token = _lifetime.Token;
            var computation = await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var samplingStarted = Stopwatch.GetTimestamp();
                var sample = new FrameSample(frame);
                var samplingTime = Stopwatch.GetElapsedTime(samplingStarted);
                if (automatic)
                {
                    // Compare each frame to the start of the stable run so small
                    // changes cannot accumulate across several equal-looking pairs.
                    var sameView = pending is not null && FrameMatcher.IsVisuallyUnchanged(pending, sample);
                    if (!sameView || stableSamples < StableSamplesRequired - 1)
                        return (Sample: sample, SameView: sameView, Alignment: (FrameAlignment?)null, Edges: fixedEdges, SamplingTime: samplingTime, MatchTime: TimeSpan.Zero);

                    // A wheel message can be delivered before the application paints.
                    // Wait for motion before counting a still view as an unsuccessful scroll.
                    if (wheelElapsed is < WheelResponseTimeoutMilliseconds && FrameMatcher.IsVisuallyUnchanged(previous, sample))
                        return (Sample: sample, SameView: true, Alignment: (FrameAlignment?)null, Edges: fixedEdges, SamplingTime: samplingTime, MatchTime: TimeSpan.Zero);
                }
                else if (lastManualSample is not null && sample.Gray.AsSpan().SequenceEqual(lastManualSample.Gray))
                {
                    // Retain the accepted stitch reference while skipping repeated rejected frames.
                    return (Sample: sample, SameView: true, Alignment: (FrameAlignment?)null, Edges: fixedEdges, SamplingTime: samplingTime, MatchTime: TimeSpan.Zero);
                }

                var matchStarted = Stopwatch.GetTimestamp();
                var edges = fixedEdges;
                FrameAlignment alignment;
                if (!automatic && edges != Padding.Empty)
                {
                    // Fixed UI can stay visually unchanged even while a narrow scrolling body moves.
                    alignment = AnalyzeManualFrame(previous.ScrollingBody(edges), sample.ScrollingBody(edges), token);
                }
                else
                {
                    alignment = automatic ? FrameMatcher.Analyze(previous, sample, token) : AnalyzeManualFrame(previous, sample, token);
                    if (firstMovement && alignment.Match.Kind != MatchKind.Unchanged)
                    {
                        (alignment, edges) = MatchFirstMovement(store, frame, sample, alignment, token);
                        if (!automatic && edges != Padding.Empty && alignment.Match.Kind is MatchKind.Forward or MatchKind.Reverse)
                            alignment = AnalyzeManualFrame(previous.ScrollingBody(edges), sample.ScrollingBody(edges), token);
                    }
                    else if (alignment.Match.Kind == MatchKind.Uncertain && edges != Padding.Empty)
                        alignment = MatchWithEdges(previous, sample, edges, alignment, token);
                }
                if ((alignment.Match.Kind is MatchKind.Forward or MatchKind.Reverse) && alignment.Match.Offset >= sample.Height - edges.Vertical)
                    alignment = new FrameAlignment(new FrameMatch(MatchKind.Uncertain), alignment.Search with { Status = AlignmentStatus.NoCandidates });
                // After a fast reversal the page can overlap a saved viewport but not the last live frame.
                if (!automatic && store.Count > 1 && alignment.Match.Kind == MatchKind.Uncertain &&
                    alignment.Search.Status is not (AlignmentStatus.LowTexture or AlignmentStatus.SizeChanged) &&
                    store.FindReference(sample, token) is { } recovered)
                {
                    referenceTop = recovered.Top;
                    alignment = recovered.Alignment;
                }
                if (alignment.Match.Kind == MatchKind.Uncertain &&
                    alignment.Search.Status is AlignmentStatus.Ambiguous or AlignmentStatus.NearbyUnverified or AlignmentStatus.HighError &&
                    estimatedOffset > 0 && estimatedOffset <= sample.Height - FrameMatcher.MinimumOverlap(sample.Height) &&
                    !FrameMatcher.HasOverlapDetail(previous, sample, estimatedOffset))
                    alignment = alignment with { Search = alignment.Search with { Status = AlignmentStatus.LowTexture } };
                return (Sample: sample, SameView: true, Alignment: (FrameAlignment?)alignment, Edges: edges, SamplingTime: samplingTime,
                    MatchTime: Stopwatch.GetElapsedTime(matchStarted));
            }, token);
            token.ThrowIfCancellationRequested();
            if (generation != _generation || IsDisposed) return;
            if (!automatic)
            {
                if (computation.Alignment is not null) _lastManualSample = computation.Sample;
            }
            else if (!computation.SameView)
            {
                _pending = computation.Sample;
                _stableSamples = 1;
                _uncertainFrames = 0;
            }
            else if (_stableSamples < StableSamplesRequired)
                _stableSamples++;
            if (computation.Alignment is not { } alignment) return;
            switch (alignment.Match.Kind)
            {
                case MatchKind.Reverse when !automatic:
                case MatchKind.Forward:
                    _uncertainFrames = _unchangedAttempts = 0;
                    _awaitingScroll = false;
                    _scrollIssuedAt = 0;
                    var writeStarted = Stopwatch.GetTimestamp();
                    var displacement = alignment.Match.Kind == MatchKind.Reverse ? -alignment.Match.Offset : alignment.Match.Offset;
                    var oldHeight = store.Height;
                    if (!store.Track(frame, computation.Sample, displacement, computation.Edges, referenceTop))
                    {
                        _paused = true;
                        SetStatus(T("Image/cache limit reached. Finish this image to continue.", "已达到图像或缓存上限，请完成当前长图。"));
                    }
                    else
                    {
                        var writeTime = Stopwatch.GetElapsedTime(writeStarted);
                        _stepSize.ViewportHeight = _region.Height - computation.Edges.Vertical;
                        if (automatic) _stepSize.Observe(alignment.Match.Offset);
                        if (store.Height == oldHeight)
                        {
                            _progress?.Invalidate();
                            if (!automatic) ShowManualReady();
                            break;
                        }
                        UpdateProgress(frame);
                        if (firstMovement && computation.Edges != Padding.Empty)
                            _host.Log($"Scroll capture detected stationary edges: {computation.Edges}; region={_region}");
                        var verification = alignment.Search.EdgeAgreement is { } agreement
                            ? $"; sparse overlap verified; edge agreement={agreement:P1}; overlap error={alignment.Search.Verification:F3}"
                            : alignment.Search.Verification is { } score
                                ? $"; nearby offsets verified; overlap error={score:F3}" : "";
                        var settleTime = wheelElapsed is { } elapsed ? $"; wheel to stable frame={elapsed} ms" : "";
                        _host.Log($"Scroll capture extended: offset={displacement}; height={_store.Height}{verification}{settleTime}; capture={(captureTime + computation.SamplingTime).TotalMilliseconds:F1} ms; match={computation.MatchTime.TotalMilliseconds:F1} ms; write={writeTime.TotalMilliseconds:F1} ms");
                        SetStatus(automatic ? T("Captured. Continue, or finish.", "已拼接，可继续或完成。") :
                            T("Captured. Scroll up or down, or finish.", "已拼接，可继续上下滚动或完成。", "已拼接，可繼續上下捲動或完成。"));
                    }
                    break;
                case MatchKind.Unchanged:
                    _uncertainFrames = 0;
                    if (referenceTop != store.LiveTop)
                    {
                        store.Track(frame, computation.Sample, 0, computation.Edges, referenceTop);
                        _progress?.Invalidate();
                    }
                    if (store.ViewTop != store.LiveTop)
                    {
                        store.MoveView(store.LiveTop);
                        _progress?.Invalidate();
                    }
                    if (_automatic.Checked)
                    {
                        _stepSize.ConfirmPosition();
                        if (++_unchangedAttempts >= 3)
                        {
                            _paused = _autoStopped = true;
                            _awaitingScroll = false;
                            _scroller?.Dispose();
                            _scroller = null;
                            if (_progress is null) UpdateProgress();
                            if (_store.Count > 1)
                                SetStatus(T("Scrolling stopped. Review, resume or finish.", "页面已停止滚动，可回看、继续或完成。", "頁面已停止捲動，可回看、繼續或完成。"));
                            else SetStatus(T("No scrolling detected. Turn off auto scroll to scroll manually.", "未检测到滚动，可关闭自动滚动后手动滚动。"));
                        }
                        else _awaitingScroll = false;
                    }
                    else ShowManualReady();
                    break;
                case MatchKind.Reverse:
                case MatchKind.Uncertain:
                    if (!automatic)
                    {
                        ShowManualMatchHint(alignment);
                        break;
                    }
                    if (++_uncertainFrames < 3) return;
                    if (_automatic.Checked && alignment.Search.Status == AlignmentStatus.LowTexture && _stepSize.CanProbe)
                    {
                        _uncertainFrames = _unchangedAttempts = 0;
                        var remaining = _stepSize.EstimatedOverlapAfterProbe;
                        _host.Log($"Scroll capture probing for detail: estimated offset={_stepSize.EstimatedOffset}; estimated overlap after probe={remaining}; region={_region}");
                        SetStatus(T("Scrolling a little further to find matching content.",
                            "正在稍向下滚动，寻找可以拼接的内容。", "正在稍向下捲動，尋找可以拼接的內容。"));
                        IssueScroll(1);
                        break;
                    }
                    _paused = _autoStopped = true;
                    _host.Log($"Scroll capture alignment rejected: region={_region}; kind={alignment.Match.Kind}; {alignment.Search}");
                    SetStatus(_automatic.Checked && alignment.Search.Status == AlignmentStatus.LowTexture && _stepSize.EstimatedOffset > 0
                        ? T("Paused · Further scrolling may lose overlap. Scroll back to content with detail.",
                            "已暂停 · 再滚动可能丢失重叠，请回到有特征的位置。", "已暫停 · 再捲動可能失去重疊，請回到有特徵的位置。")
                        : AlignmentFailure(alignment.Search.Status));
                    break;
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex) { _paused = true; Fail(ex); }
        finally { EndWork(); }
    }

    private static FrameAlignment AnalyzeManualFrame(FrameSample previous, FrameSample current, CancellationToken token) =>
        previous.Gray.AsSpan().SequenceEqual(current.Gray)
            ? new(new(MatchKind.Unchanged), new(AlignmentStatus.Unchanged))
            : FrameMatcher.Analyze(previous, current, token);

    private void ShowManualReady() =>
        SetStatus(T("Manual capture. Scroll up or down in the selection.", "手动连续截图 · 请在选区内上下滚动。", "手動連續截圖 · 請在選區內上下捲動。"));

    private void ShowManualMatchHint(FrameAlignment alignment)
    {
        var hint = alignment.Search.Status == AlignmentStatus.LowTexture
                ? T("Little detail. Scroll slowly or return to the last captured area.",
                    "画面特征较少，请缓慢滚动，或回到上次拼接的位置。", "畫面特徵較少，請緩慢捲動，或回到上次拼接的位置。")
                : T("Looking for overlap. Scroll back slightly if you have scrolled too far.",
                    "正在寻找重叠内容，如果滚得太远，请稍微往回滚。", "正在尋找重疊內容，如果捲得太遠，請稍微往回捲。");
        if (_statusMessage != hint)
            _host.Log($"Manual scroll frame skipped: region={_region}; kind={alignment.Match.Kind}; {alignment.Search}");
        SetStatus(hint);
    }

    private static (FrameAlignment Alignment, Padding Edges) MatchFirstMovement(ScrollImageStore store,
        Bitmap frame, FrameSample sample, FrameAlignment alignment, CancellationToken token)
    {
        using var first = store.ReadFirstFrame();
        // StationaryEdges compares the upper viewport to the lower viewport.
        Padding Detect(FrameMatch match) => match.Kind == MatchKind.Reverse
            ? StationaryEdges.Find(frame, first, match.Offset)
            : StationaryEdges.Find(first, frame, match.Offset);
        if (alignment.Match.Kind is MatchKind.Forward or MatchKind.Reverse)
        {
            var edges = Detect(alignment.Match);
            return alignment.Match.Offset < sample.Height - edges.Vertical ? (alignment, edges) : (alignment, Padding.Empty);
        }

        var candidate = StationaryEdges.Find(first, frame);
        if (candidate == Padding.Empty) return (alignment, candidate);
        var bodyMatch = MatchWithEdges(store.LastSample, sample, candidate, alignment, token);
        if (bodyMatch.Match.Kind is not (MatchKind.Forward or MatchKind.Reverse)) return (alignment, Padding.Empty);
        var confirmed = Detect(bodyMatch.Match);
        return confirmed == candidate ? (bodyMatch, confirmed) : (alignment, Padding.Empty);
    }

    private static FrameAlignment MatchWithEdges(FrameSample previous, FrameSample current, Padding edges,
        FrameAlignment original, CancellationToken token)
    {
        var body = FrameMatcher.Analyze(previous.ScrollingBody(edges), current.ScrollingBody(edges), token);
        return body.Match.Kind is MatchKind.Forward or MatchKind.Reverse ? body : original;
    }

    private void IssueScroll(int notches)
    {
        var sent = _scroller?.Step(notches) == true;
        // A timed-out message may already have scrolled. Count it against the
        // overlap budget and sample before issuing another wheel message.
        if (sent || _scroller?.CanRetry == true)
        {
            _stepSize.Issued(notches);
            _awaitingScroll = true;
            _scrollIssuedAt = Environment.TickCount64;
            ResetStability();
        }
        if (!sent) TargetUnavailable();
    }

    private async Task FinishAsync()
    {
        if (_store is null || _finishing) return;
        if (_busy) { _finishRequested = true; return; }
        _finishRequested = false;
        _finishing = true;
        if (_progress is not null) _progress.Enabled = false;
        _timer.Stop();
        try
        {
            if (!_automatic.Checked && !_paused && _statusBeforeReview is null)
            {
                UpdateButtons();
                await SampleAsync();
                if (IsDisposed || _lifetime.IsCancellationRequested) return;
            }
            _busy = true;
            UpdateButtons();
            var bitmap = await Task.Run(() => _store.Build(_lifetime.Token), _lifetime.Token);
            if (_lifetime.IsCancellationRequested) { bitmap.Dispose(); return; }
            _result = new PluginImage(bitmap, _region); _closeRequested = true;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _paused = true;
            _scroller?.Dispose();
            _scroller = null;
            _host.Log("Could not compose scrolling screenshot.", ex);
            SetStatus(T("Composition failed. Capture paused; retry or resume.", "合成失败，已暂停，可重试或继续。", "合成失敗，已暫停，可重試或繼續。"));
            if (!_closeRequested && !_lifetime.IsCancellationRequested && !IsDisposed) _timer.Start();
        }
        finally
        {
            _finishing = false;
            if (_progress is not null) _progress.Enabled = true;
            EndWork();
        }
    }

    private void EndWork()
    {
        _busy = false;
        if (IsDisposed) return;
        UpdateButtons();
        if (_closeRequested || _lifetime.IsCancellationRequested) Close();
        else if (_finishRequested) _ = FinishAsync();
        else if (_reviewPending) _ = ReviewAsync();
    }

    private void PrepareAutoScroll()
    {
        _scroller?.Dispose();
        _stepSize.Reset();
        _unchangedAttempts = _uncertainFrames = 0;
        // Resume must keep the original target, rather than bind to a window covering it.
        _targetWait.Reset(); _waitingForTarget = false;
        if (_scrollTarget is WindowScrollTarget native && native.Window != 0 && native.IsAvailable())
            SetForegroundWindow(native.Window);
        _scroller = new AutoScrollController(_scrollTarget);
        if (!_scroller.Start()) TargetUnavailable();
    }

    private void TargetUnavailable()
    {
        ResetStability();
        if (_targetWait.ShouldWait(_scroller?.CanRetry == true, Environment.TickCount64))
        {
            if (!_waitingForTarget) _host.Log("Automatic scroll waiting: " + _scroller?.Failure);
            _waitingForTarget = true;
            SetStatus(T("Waiting for the target to become available…", "正在等待目标窗口恢复…"));
            return;
        }
        _waitingForTarget = false; _paused = _autoStopped = true;
        _host.Log("Automatic scroll paused: " + _scroller?.Failure);
        UpdateButtons();
        SetStatus(T("Automatic scrolling paused. Restore the target, then resume; you can also use manual mode.", "自动滚动已暂停。请恢复目标窗口后继续，也可关闭自动滚动并手动滚动。"));
    }

    private void ResetStability()
    {
        _pending = null;
        _lastManualSample = null;
        _stableSamples = 0;
        _uncertainFrames = 0;
    }

    private Button TrimButton(bool above, string label)
    {
        var fallback = above ? "↑" : "↓";
        var button = (_host as IPluginSettingsUi)?.CreateSettingsButton(fallback) ?? new Button { Text = fallback };
        button.AutoSize = false;
        button.Padding = Padding.Empty;
        button.Cursor = Cursors.Hand;
        button.ImageKey = button.Name = above ? "trim-above" : "trim-below";
        button.AccessibleName = label;
        _tips.SetToolTip(button, label);
        button.Click += (_, _) =>
        {
            if (_finishing || _store is not { } store || !store.CanTrimView(above)) return;
            store.Trim(above, above ? store.ViewTop : store.ViewTop + store.FrameHeight);
            _progress?.Invalidate();
            UpdateTrimButtons();
            SetStatus(string.Format(T("Keeping {0:N0} px", "保留 {0:N0} 像素", "保留 {0:N0} 像素"), store.KeepBottom - store.KeepTop));
        };
        return button;
    }

    private void UpdateTrimButtons()
    {
        _trimAbove.Enabled = !_finishing && _store?.CanTrimView(true) == true;
        _trimBelow.Enabled = !_finishing && _store?.CanTrimView(false) == true;
    }

    private void UpdateButtons()
    {
        UpdateTrimButtons();
        UpdatePauseButton();
        _undo.Enabled = !_busy && !_finishing && _store is { Count: > 1 };
        _finish.Enabled = !_busy && !_finishing && _store is not null;
        _pause.Enabled = _store is not null && !_finishing;
    }

    private void UpdatePauseButton()
    {
        var compact = _store is not null && _progress is null;
        _pause.Glyph = _paused ? "resume" : "pause";
        _pause.Text = _paused ? T("Resume", "继续", "繼續")
            : compact ? T("Preview", "暂停预览", "暫停預覽") : T("Pause", "暂停", "暫停");
    }

    private string AlignmentFailure(AlignmentStatus status)
    {
        return status switch
        {
            AlignmentStatus.SizeChanged => T("Paused · Frame size changed", "已暂停 · 前后帧尺寸变动", "已暫停 · 前後幀尺寸變動"),
            AlignmentStatus.LowTexture => T("Paused · Too little visual detail", "已暂停 · 画面纹理不足", "已暫停 · 畫面紋理不足"),
            AlignmentStatus.NoCandidates => T("Paused · Selection too short for matching", "已暂停 · 选区高度不足以拼接", "已暫停 · 選區高度不足以拼接"),
            AlignmentStatus.Ambiguous or AlignmentStatus.RepaintAmbiguous or AlignmentStatus.BroadPeak or AlignmentStatus.NearbyUnverified =>
                T("Paused. Scroll back slightly, then resume.", "已暂停，请稍微往回滚动后继续。", "已暫停，請稍微往回捲動後繼續。"),
            AlignmentStatus.Reverse => T("Paused · Reverse scrolling detected", "已暂停 · 检测到反向滚动", "已暫停 · 偵測到反向捲動"),
            _ => T("Paused · Cannot align this frame", "已暂停 · 无法可靠拼接", "已暫停 · 無法可靠拼接")
        };
    }

    private void RequestReview()
    {
        if (_finishing || _store is null || _outline is null || _progress is null) return;
        UpdateTrimButtons();
        // With inactive-window scrolling disabled Windows sends the wheel to the focused owner.
        if (Visible && !ContainsFocus && _progress.TrimRow is not null && (_paused || _progress.Capture)) Activate();
        if (_statusBeforeReview is null)
        {
            _statusBeforeReview = _statusMessage;
            _generation++;
            ResetStability();
            SetStatus(T("Reviewing capture", "正在回看长截图", "正在回看長截圖"));
        }
        // Invalidate coalesces pointer input into one paint of the latest viewport.
        // Keep at most one decode in flight, even when the pointer changes direction.
        _reviewPending = !_outline.ShowView(_progress, _store);
        if (_reviewPending && !_busy) _ = ReviewAsync();
    }

    private void EndReview()
    {
        if (_statusBeforeReview is not { } status) return;
        _statusBeforeReview = null;
        // Discard any review image still being decoded when the pointer leaves.
        _generation++;
        _reviewPending = false;
        _outline?.ClearRows();
        if (_store is not null) _store.MoveView(_store.LiveTop);
        UpdateTrimButtons();
        _progress?.Invalidate();
        SetStatus(status);
    }

    private async Task ReviewAsync()
    {
        var store = _store!;
        _reviewPending = false;
        // Decode a sliding window with up to half a screen on either side.
        // Limit extra rows to 16 MiB, including for very wide captures.
        var extra = Math.Min(store.FrameHeight, 4 * 1024 * 1024 / store.Width);
        var height = Math.Min(store.Height, store.FrameHeight + extra);
        var top = Math.Clamp(store.ViewTop - extra / 2, 0, store.Height - height);
        var generation = _generation;
        var token = _lifetime.Token;
        _busy = true;
        try
        {
            var image = await Task.Run(() => store.ReadRows(top, top + height, token), token);
            if (token.IsCancellationRequested || generation != _generation || _outline is null || IsDisposed
                || store.ViewTop < top || store.ViewTop + store.FrameHeight > top + height)
                image.Dispose();
            else
            {
                _outline.CacheRows(image, top);
                _reviewPending = false;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { if (generation == _generation && !IsDisposed) Fail(ex); }
        finally { EndWork(); }
    }

    private ScrollProgressPreview CreateProgress()
    {
        var preview = new ScrollProgressPreview(_host);
        preview.ReviewRequested += RequestReview;
        preview.ReviewEnded += EndReview;
        return preview;
    }

    private void UpdateProgress(Bitmap? latestFrame = null)
    {
        if (_outline is null || _store is null) return;
        var bounds = (latestFrame is null ? null : _progress?.Bounds) ??
            ScrollProgressPreview.FindBounds(_region, Bounds, Screen.AllScreens.Select(screen => screen.WorkingArea), DeviceDpi,
                paused: _paused);
        if (bounds is null)
            CloseProgress();
        else
        {
            try
            {
                _progress ??= CreateProgress();
                _progress.Bounds = bounds.Value;
                if (!_progress.Visible) _progress.Show(this);
                _progress.UpdateImage(_store, latestFrame);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or ExternalException)
            {
                CloseProgress();
                _host.Log("Could not update scroll capture progress preview.", ex);
            }
        }
        UpdatePauseButton();
        SetStatus(_statusMessage);
    }

    private void CloseProgress()
    {
        EndReview();
        _progress?.Dispose();
        _progress = null;
    }

    private void SetStatus(string text)
    {
        _statusMessage = text;
        if (_progress is null && _store is not null)
            text = string.Format(T("Captured {0:N0} px · {1}", "已截 {0:N0} 像素 · {1}", "已截 {0:N0} 像素 · {1}"), _store.Height, text);
        if (_status.Text == text) return;
        _status.Text = text;
        _status.AccessibleName = text;
        _tips.SetToolTip(_status, text);
    }
    private void Fail(Exception ex) { _host.Log("Scroll capture failed.", ex); SetStatus(ex.GetBaseException().Message); }
    public PluginImage? TakeResult() { var result = _result; _result = null; return result; }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _timer.Stop();
        if (_busy) { e.Cancel = true; _closeRequested = true; _lifetime.Cancel(); }
        base.OnFormClosing(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!_finishing && _progress is { Enabled: true } preview &&
            preview.HandleWheel(preview.PointToClient(PointToScreen(e.Location)), e.Delta))
        {
            if (e is HandledMouseEventArgs wheel) wheel.Handled = true;
            return;
        }
        base.OnMouseWheel(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_paused && !_finishing && _statusBeforeReview is not null && keyData is Keys.Up or Keys.Down
            && _progress?.NudgeGrip(keyData == Keys.Up ? -1 : 1) == true) return true;
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose(); _cancellation.Dispose(); _lifetime.Dispose(); _result?.Dispose();
            CloseProgress();
            _outline?.Dispose();
            _scroller?.Dispose();
            _tips.Dispose(); _uiFont.Dispose();
            try { _store?.Dispose(); } catch (IOException ex) { _host.Log("Cannot remove scroll capture cache.", ex); }
        }
        base.Dispose(disposing);
    }
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
}
