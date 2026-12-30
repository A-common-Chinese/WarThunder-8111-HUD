// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 A-common-Chinese
// This file is part of War Thunder HUD (8111), licensed under the GNU AGPL v3.0 or later.

using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
using WtHud.Graphics;
using WtHud.Hud;

namespace WtHud.Overlay;

/// <summary>
/// Fullscreen, click-through, topmost overlay window.
///
/// Composition path: D3D11 device -> DXGI flip swapchain created for composition
/// -> DirectComposition visual with premultiplied alpha. No injection, no hooks:
/// this is an ordinary window owned by our process and composed by DWM on top of
/// the game's borderless window.
/// </summary>
public sealed class OverlayWindow : IDisposable
{
    private const string ClassName = "WtHudOverlayClass";

    private readonly NativeMethods.WndProc _wndProc;
    private IntPtr _hwnd;
    private ID3D11Device? _device;
    private ID3D11DeviceContext? _context;
    private IDXGISwapChain1? _swapchain;
    private IDCompositionDevice? _dcomp;
    private IDCompositionTarget? _target;
    private IDCompositionVisual? _visual;
    private bool _rootSet;
    private ID2D1Factory1? _d2dFactory;
    private IDWriteFactory? _dwrite;
    private ID2D1RenderTarget? _renderTarget;
    private HudDrawer? _drawer;
    private ID3D11Texture2D? _backBuffer;

    public int Width { get; private set; }
    public int Height { get; private set; }
    /// <summary>Internal swap-chain resolution / window pixels. Set at runtime by SetRenderScale (MFD gear; native 1.0 default).</summary>
    public float RenderScale { get; private set; } = 1f;
    public int RenderWidth => Math.Max(1, (int)Math.Round(_winW * RenderScale));
    public int RenderHeight => Math.Max(1, (int)Math.Round(_winH * RenderScale));
    public int PresentSkipped { get; private set; }
    public int PresentTotal { get; private set; }
    public bool LastPresentSkipped { get; private set; }
    public long PresentedOk => PresentTotal - PresentSkipped;
    public double PresentMsTotal { get; private set; }
    public double DrawMsTotal { get; private set; }

    // Presenter-thread decoupling (1.0.2 P0-B): the main loop only enqueues the latest prims;
    // D2D draw + swapchain Present happen on a dedicated thread, so a slow/blocking DWM
    // composition can never stall telemetry polling, hotkeys, cursor or frame pacing.
    private readonly object _presentLock = new();
    private readonly object _gfxLock = new();
    private readonly AutoResetEvent _presentSignal = new(false);
    private Thread? _presentThread;
    private HudPrim[]? _pendingPrims;
    private HudPrim[]? _lastPrims;
    private bool _hasPending;
    private bool _forcePresent;
    private bool _presenting;
    private int _pendingCount, _lastCount;
    // Reusable copy buffers (removes the per-frame ToArray allocation / GC churn).
    private readonly List<HudPrim[]> _primPool = new();
    private int _primPoolCursor;
    // Adaptive gear (MFD: 自动): presenter measures real Present latency and steps 1.0/0.75/0.5.
    private volatile bool _autoGear;
    private readonly List<double> _autoGearSamples = new();
    private long _autoWindowStartTicks;
    private long _autoLastChangeTicks;
    private volatile bool _disposed;
    private volatile bool _running = true;
    public bool Running { get => _running; private set => _running = value; }

    /// <summary>Raised with the hotkey id: 1 = F10 toggle HUD, 2 = F9 toggle body-fixed mode.</summary>
    public Action<int>? HotkeyPressed;

    /// <summary>
    /// Raised when a left click lands on this window. In the healthy case the overlay is
    /// WS_EX_TRANSPARENT + HTTRANSPARENT and never sees a click; if this fires while the game is
    /// in the background, the compositor made us own the mouse anyway (game running in a
    /// borderless window, user on another monitor, clicking the game did nothing) and the host
    /// turns the click into "activate the game".
    /// </summary>
    public Action? LeftClickWhileInactive;

    public OverlayWindow(int width, int height, int originX = 0, int originY = 0)
    {
        _originX = originX;
        _originY = originY;
        Width = width;
        Height = height;

        _wndProc = WndProcImpl;
        var wc = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            style = 0,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = NativeMethods.GetModuleHandle(null),
            hCursor = NativeMethods.CreateInvisibleCursor(),
            lpszClassName = ClassName,
        };
        NativeMethods.RegisterClassEx(ref wc);

        int exStyle = NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TRANSPARENT |
                      NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW |
                      NativeMethods.WS_EX_NOREDIRECTIONBITMAP;

        _hwnd = NativeMethods.CreateWindowEx(exStyle, ClassName, "WtHud Overlay",
            NativeMethods.WS_POPUP | NativeMethods.WS_VISIBLE, 0, 0, width, height,
            IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException("CreateWindowEx failed: " + Marshal.GetLastWin32Error());

        // All hotkey registration is centralized in ApplyHotkeys(cfg), which runs right after
        // construction. Do not pre-register fixed/default keys here: the old Ctrl+Alt+Up/Down/
        // PgUp/PgDn and Ctrl+Alt+R grabs leaked until ApplyHotkeys ran, and defaults duplicated
        // the config-driven registration.

        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        NativeMethods.SetWindowPos(_hwnd, (IntPtr)NativeMethods.HWND_TOPMOST, originX, originY, width, height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

        _winW = width; _winH = height;
        RenderScale = 1f; // native default; Program applies the MFD render gear (cfg/overlayRenderScale)
        ApplyCursorHoleRegion(width, height);
        InitGraphics(width, height);
        _presentThread = new Thread(PresentLoop)
        {
            IsBackground = true,
            Name = "WtHud Presenter",
            Priority = ThreadPriority.AboveNormal,
        };
        _presentThread.Start();
    }

    /// <summary>
    /// Cuts a small hole out of the window region at the screen centre. War Thunder clips the
    /// OS cursor there; with the hole that pixel region belongs to the game window again, so the
    /// game keeps hiding its own cursor. The HUD already leaves a gap at the boresight, so the
    /// hole does not remove any symbology.
    /// </summary>
    private int _winW, _winH;
    private int _originX, _originY;
    private int _holeDx, _holeDy;

    /// <summary>Last DPI factor applied to the composition visual (1.0 = 96 dpi).</summary>
    public float DpiScale { get; private set; } = 1f;

    /// <summary>Half-size in pixels of the transparent centre hole (0 = no hole).</summary>
    public int CursorHoleHalfPx { get; private set; } = 70;

    /// <summary>
    /// (Re)registers the configurable HUD hotkeys that are bound to keyboard keys.  Empty
    /// bindings and mouse buttons are skipped: the input thread handles those passively
    /// (the game keeps receiving the click).  Movement/FOV are ordinary polled bindings now;
    /// the old fixed combos and Ctrl+Alt+R were removed.
    /// Returns the number of configurable hotkeys that failed to register (0 = all OK).
    /// Must be called on the thread that created the window: UnregisterHotKey/RegisterHotKey
    /// are thread-affine, otherwise every re-registration fails with "already in use".
    /// </summary>
    public int ApplyHotkeys(HudConfig cfg)
    {
        int failed = 0;
        for (int id = 1; id <= 15; id++) NativeMethods.UnregisterHotKey(_hwnd, id);

        void Bind(int id, string text, uint fallbackVk, string fallbackName, uint forcedMods = 0)
        {
            var b = WtHud.Input.KeyBinding.Parse(text, fallbackVk, fallbackName);
            if (b.VirtualKey == 0) return;          // 清空 = 不注册，也不报失败
            if (b.IsMouse) return;                  // 鼠标绑定由输入线程被动轮询
            uint mods = forcedMods | NativeMethods.MOD_NOREPEAT;
            if (b.Ctrl) mods |= NativeMethods.MOD_CONTROL_KEY;
            if (b.Shift) mods |= NativeMethods.MOD_SHIFT_KEY;
            if (b.Alt) mods |= NativeMethods.MOD_ALT_KEY;
            if (!NativeMethods.RegisterHotKey(_hwnd, id, mods, b.VirtualKey))
            {
                failed++;
                Log.Warn("热键注册失败（可能已被其它程序占用）", ("hotkey", b.Text), ("id", id.ToString()), ("err", Marshal.GetLastWin32Error().ToString()));
            }
        }

        Bind(1, cfg.ShowKey, 0x79, "F10");            // show / hide HUD
        Bind(2, cfg.BodyFixedKey, 0x78, "F9");        // body-fixed mode
        Bind(3, cfg.ExitKey, 0x7A, "F11");            // exit (double press)
        Bind(6, cfg.PitchZeroKey, 0x76, "F7");        // pitch zero
        Bind(7, cfg.BankFlipKey, 0x77, "F8");         // bank flip
        Bind(10, cfg.SaveKey, 0x7B, "CTRL+F12");      // save config (plain F12 is Steam screenshots)
        Bind(12, cfg.SettingsKey, 0x70, "F1");        // settings dialog
        // 不再强制附加 Ctrl+Alt：键位允许完全自定义（默认值本身是 CTRL+ALT+H）。
        Bind(14, cfg.CursorHoleKey, 0x48, "CTRL+ALT+H");
        Bind(15, cfg.FormationTurnAssistKey, 0x54, "CTRL+SHIFT+T");   // 长机转向辅助开关
        return failed;
    }

    /// <summary>Re-assert the invisible cursor right after a region change (Windows re-evaluates
    /// the cursor owner whenever the window shape changes, which flashes the arrow).</summary>
    public void ForceInvisibleCursor()
    {
        if (_invisibleCursor != IntPtr.Zero) NativeMethods.SetCursor(_invisibleCursor);
    }

    /// <summary>
    /// Ask the foreground window (the game) to re-run its WM_SETCURSOR handler. Changing the
    /// overlay region makes Windows re-evaluate which window owns the cursor and it can fall back
    /// to the game class cursor (an arrow), which then never clears because the game pins the
    /// pointer to the screen centre. A single posted WM_SETCURSOR makes the game hide it again.
    /// </summary>
    public void NudgeForegroundCursor()
    {
        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == _hwnd) return;
        IntPtr lParam = (IntPtr)(NativeMethods.HTCLIENT | (NativeMethods.WM_MOUSEMOVE << 16));
        NativeMethods.PostMessage(fg, NativeMethods.WM_SETCURSOR, fg, lParam);
    }

    /// <summary>
    /// Moves/resizes the overlay to follow the game client area. Recreates the swap-chain buffers
    /// when the size changes so the HUD is never stretched or clipped.
    /// </summary>
    public void SetFrame(int x, int y, int width, int height)
    {
        if (width < 64 || height < 64) return;
        if (x == _originX && y == _originY && width == _winW && height == _winH) return;

        bool resized = width != _winW || height != _winH;
        _originX = x; _originY = y;

        NativeMethods.SetWindowPos(_hwnd, (IntPtr)NativeMethods.HWND_TOPMOST, x, y, width, height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

        if (resized)
        {
            lock (_gfxLock)
            {
                _winW = width; _winH = height;
                Width = width; Height = height;
                try
                {
                    _swapchain!.ResizeBuffers(2, (uint)RenderWidth, (uint)RenderHeight,
                        Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DXGI.SwapChainFlags.None);
                    CreateRenderTarget();
                }
                catch (Exception ex)
                {
                    Log.Warn("覆盖层尺寸设置失败", ("error", ex.Message));
                }
            }
        }

        ApplyDpiScale();
        ApplyCursorHoleRegion(width, height);
        Console.WriteLine($"overlay frame -> {x},{y} {width}x{height}");
    }

    /// <summary>
    /// Switch the internal render gear at runtime (MFD: 原生 1.0 / 平衡 0.75 / 性能 0.5).
    /// Resizes the composition swap-chain + D2D target under the gfx lock, scales the visual,
    /// and forces a repaint; the presenter thread keeps running. Native (1.0) is a no-op.
    /// </summary>
    public void SetRenderScale(float scale)
    {
        if (!float.IsFinite(scale)) scale = 1f;
        scale = Math.Clamp(scale, 0.25f, 1f);
        if (Math.Abs(scale - RenderScale) < 1e-4f) return;
        lock (_gfxLock)
        {
            if (_disposed || _swapchain == null) return;
            RenderScale = scale;
            try
            {
                _swapchain.ResizeBuffers(2, (uint)RenderWidth, (uint)RenderHeight,
                    Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DXGI.SwapChainFlags.None);
                CreateRenderTarget();
            }
            catch (Exception ex)
            {
                Log.Warn("覆盖层渲染挡位切换失败", ("error", ex.Message));
            }
        }
        ApplyDpiScale();
        lock (_presentLock) _forcePresent = true;
        _presentSignal.Set();
        Console.WriteLine($"overlay render gear -> {scale:F2}x {RenderWidth}x{RenderHeight}");
    }

    /// <summary>Moves the cursor hole by an offset from the window centre (game viewport offset).</summary>
    public void SetCursorHoleCenter(int dx, int dy)
    {
        if (dx == _holeDx && dy == _holeDy) return;
        _holeDx = dx; _holeDy = dy;
        Console.WriteLine($"hole center -> dx={dx} dy={dy} (window {_originX},{_originY} {_winW}x{_winH})");
        ApplyCursorHoleRegion(_winW, _winH);
    }

    /// <summary>Resize the centre hole; smaller values occlude less HUD symbology.</summary>
    public void SetCursorHole(int halfPx)
    {
        CursorHoleHalfPx = Math.Clamp(halfPx, 0, 240);
        ApplyCursorHoleRegion(_winW, _winH);
    }

    /// <summary>
    /// Cuts a small hole out of the window region at the screen centre. War Thunder clips the
    /// OS cursor there; with the hole that pixel region belongs to the game window again, so the
    /// game keeps hiding its own cursor. Keep it as small as the game still accepts, otherwise it
    /// swallows HUD symbols (notably the flight-path marker near the boresight).
    /// </summary>
    private void ApplyCursorHoleRegion(int width, int height)
    {
        int hole = CursorHoleHalfPx;
        if (width <= 0 || height <= 0) return;

        if (hole <= 0)
        {
            IntPtr whole = NativeMethods.CreateRectRgn(0, 0, width, height);
            NativeMethods.SetWindowRgn(_hwnd, whole, true);
            Console.WriteLine("overlay region: full screen (no cursor hole)");
            return;
        }

        int cx = width / 2, cy = height / 2;
        IntPtr full = NativeMethods.CreateRectRgn(0, 0, width, height);
        IntPtr holeRgn = NativeMethods.CreateRectRgn(cx + _holeDx - hole, cy + _holeDy - hole,
                                                     cx + _holeDx + hole, cy + _holeDy + hole);
        NativeMethods.CombineRgn(full, full, holeRgn, NativeMethods.RGN_DIFF);
        NativeMethods.SetWindowRgn(_hwnd, full, true);
        NativeMethods.DeleteObject(holeRgn);
        Console.WriteLine($"overlay region: full screen minus {hole * 2}x{hole * 2} at centre");
    }

    private void InitGraphics(int width, int height)
    {
        D3D11.D3D11CreateDevice(null!, DriverType.Hardware, DeviceCreationFlags.BgraSupport, null!,
            out ID3D11Device device, out ID3D11DeviceContext context).CheckError();
        _device = device;
        _context = context;

        D2D1.D2D1CreateFactory(Vortice.Direct2D1.FactoryType.SingleThreaded, out ID2D1Factory? factory).CheckError();
        _d2dFactory = (factory ?? throw new InvalidOperationException("D2D1 factory unavailable"))
            .QueryInterface<ID2D1Factory1>();

        DWrite.DWriteCreateFactory(Vortice.DirectWrite.FactoryType.Shared, out IDWriteFactory? write).CheckError();
        _dwrite = write ?? throw new InvalidOperationException("DWrite factory unavailable");

        using var dxgiDevice = _device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgiDevice.GetAdapter();
        using var factory2 = adapter.GetParent<IDXGIFactory2>();

        var desc = new SwapChainDescription1
        {
            Width = (uint)RenderWidth,
            Height = (uint)RenderHeight,
            Format = Format.B8G8R8A8_UNorm,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied,
            Flags = SwapChainFlags.None,
        };
        _swapchain = factory2.CreateSwapChainForComposition(_device, desc);

        _dcomp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgiDevice);
        _dcomp.CreateTargetForHwnd(_hwnd, true, out var compTarget);
        _target = compTarget;
        _visual = _dcomp.CreateVisual();
        _visual.SetContent(_swapchain);
        ApplyDpiScale();
        _target.SetRoot(_visual);
        _dcomp.Commit();
        _rootSet = true;

        CreateRenderTarget();
    }

    /// <summary>
    /// Composition visuals are measured in DIPs; with a 125/150% display the swap-chain would be
    /// scaled up and the HUD would drift toward the top-left. Scale the visual by 1/dpi so one
    /// swap-chain pixel maps to exactly one physical pixel.
    /// </summary>
    private void ApplyDpiScale()
    {
        try
        {
            var dpi = NativeMethods.GetDpiForWindow(_hwnd);
            if (dpi == 0) dpi = 96;
            // CreateTargetForHwnd in this per-monitor-aware process maps the swap-chain 1:1 to
            // physical pixels (identity is correct at RenderScale=1 even at 150% DPI; applying
            // 96/dpi here shrinks the HUD to the top-left, as tested earlier).
            // For RenderScale<1 the swap-chain is smaller than the window, so upscale the
            // composition visual back to the full physical window. This transform is only
            // queued until IDCompositionDevice.Commit(); without the commit a live gear change
            // leaves the smaller swap-chain anchored at the top-left (the 0.75/0.5 bug).
            _visual!.SetTransform(Matrix3x2.CreateScale(1f / Math.Max(0.01f, RenderScale)));
            DpiScale = 1f; // physical-pixel mapping (no inverse-DPI transform applied)
            if (_rootSet) _dcomp?.Commit();
        }
        catch (Exception ex)
        {
            Log.Warn("覆盖层 DPI 缩放读取失败", ("error", ex.Message));
        }
    }

    private void CreateRenderTarget()
    {
        DisposeRenderTarget();
        _backBuffer = _swapchain!.GetBuffer<ID3D11Texture2D>(0);
        using var surface = _backBuffer.QueryInterface<IDXGISurface>();
        var props = new RenderTargetProperties(
            RenderTargetType.Default,
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            96, 96, RenderTargetUsage.None, Vortice.Direct2D1.FeatureLevel.Default);
        _renderTarget = _d2dFactory!.CreateDxgiSurfaceRenderTarget(surface, props);
        // Prim coordinates stay in physical window pixels; map them into the scaled target.
        _renderTarget.Transform = Matrix3x2.CreateScale(RenderScale);
        _drawer = new HudDrawer(_d2dFactory, _dwrite!, _renderTarget);
    }

    /// <summary>Draws one transparent frame and presents it.</summary>
    /// <summary>Milliseconds spent inside the D2D frame (BeginDraw → EndDraw).</summary>
    public double LastDrawMs { get; private set; }

    /// <summary>Milliseconds spent in Present.</summary>
    public double LastPresentMs { get; private set; }

    /// <summary>
    /// True when the presenter has finished its previous frame and has no pending frame.
    /// The main loop uses this as backpressure: while DWM stalls Present, skip building frames
    /// that would only be overwritten in the pending slot (saves build/draw/alloc/GPU work).
    /// </summary>
    public bool CanAcceptFrame
    {
        get { lock (_presentLock) return _visible && !_hasPending && !_presenting; }
    }

    public bool AutoGear => _autoGear;

    /// <summary>
    /// Enqueue the latest frame and return immediately. The presenter thread coalesces frames:
    /// if it is still blocked in a slow Present, only the newest prims will be drawn next.
    /// Copies into a recycled prim buffer (no per-frame ToArray allocation).
    /// </summary>
    public void Present(IReadOnlyList<HudPrim> prims)
    {
        if (_disposed || _drawer == null || _swapchain == null) return;
        int n = prims.Count;
        lock (_presentLock)
        {
            var copy = RentPrimBuffer(n);
            if (prims is HudPrim[] arr) Array.Copy(arr, copy, n);
            else for (int i = 0; i < n; i++) copy[i] = prims[i];
            _pendingPrims = copy;
            _pendingCount = n;
            _hasPending = true;
        }
        _presentSignal.Set();
    }

    // Caller holds _presentLock. Buffers still referenced by _lastPrims / _pendingPrims are never reused.
    private HudPrim[] RentPrimBuffer(int length)
    {
        for (int k = 0; k < _primPool.Count; k++)
        {
            int idx = (_primPoolCursor + k) % _primPool.Count;
            var buf = _primPool[idx];
            if (buf.Length < length) continue;
            if (ReferenceEquals(buf, _lastPrims) || ReferenceEquals(buf, _pendingPrims)) continue;
            _primPoolCursor = (idx + 1) % _primPool.Count;
            return buf;
        }
        var nb = new HudPrim[Math.Max(length, 256)];
        _primPool.Add(nb);
        _primPoolCursor = 0;
        return nb;
    }

    private void PresentLoop()
    {
        while (_running)
        {
            _presentSignal.WaitOne(50);
            if (!_running) break;
            HudPrim[]? frame = null;
            int count = 0;
            lock (_presentLock)
            {
                if (_hasPending)
                {
                    frame = _pendingPrims;
                    count = _pendingCount;
                    _lastPrims = frame;
                    _lastCount = count;
                    _pendingPrims = null;
                    _pendingCount = 0;
                    _hasPending = false;
                    _forcePresent = false;
                    _presenting = true;
                }
                else if (_forcePresent && _lastPrims != null)
                {
                    frame = _lastPrims;
                    count = _lastCount;
                    _forcePresent = false;
                    _presenting = true;
                }
            }
            if (frame == null) continue;
            if (!_visible)
            {
                // hidden: drop draws/presents; SetVisible(true) forces a repaint
                lock (_presentLock) _presenting = false;
                continue;
            }
            bool recorded = false;
            double presentMs = 0;
            lock (_gfxLock)
            {
                if (!_disposed && _drawer != null && _swapchain != null && _renderTarget != null)
                {
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    // Prim coordinates stay in physical window pixels; map them into the scaled target.
                    _renderTarget.Transform = Matrix3x2.CreateScale(RenderScale);
                    // Pooled buffers may be longer than the current frame; pass an exact slice
                    // (ArraySegment is an IReadOnlyList<HudPrim> with no allocation).
                    _drawer.RenderFrame(new ArraySegment<HudPrim>(frame, 0, count), 0, 0, 0, 0);
                    long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                    bool skipped = false;
                    try
                    {
                        // Default: blocking Present on the dedicated presenter thread. It paces
                        // itself to DWM and never drops frames, while the main loop keeps running.
                        // WTHUD_PRESENT_MODE=dontwait keeps the old best-effort drop behavior.
                        bool dontWait = string.Equals(Environment.GetEnvironmentVariable("WTHUD_PRESENT_MODE"), "dontwait", StringComparison.OrdinalIgnoreCase);
                        var result = _swapchain.Present(0, dontWait ? PresentFlags.DoNotWait : PresentFlags.None);
                        if (result.Failure) { skipped = true; PresentSkipped++; }
                    }
                    catch (Exception)
                    {
                        /* DXGI_ERROR_WAS_STILL_DRAWING: skip this frame */
                        skipped = true;
                        PresentSkipped++;
                    }
                    // QA-only: simulate DWM backpressure to validate auto gear/backpressure in demo mode.
                    var simDelay = Environment.GetEnvironmentVariable("WTHUD_TEST_PRESENT_DELAY_MS");
                    if (!string.IsNullOrWhiteSpace(simDelay) && double.TryParse(simDelay, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var simMs) && simMs > 0)
                        Thread.Sleep((int)Math.Min(5000, simMs));
                    long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                    PresentTotal++;
                    LastPresentSkipped = skipped;
                    double msPerTick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    LastDrawMs = (t1 - t0) * msPerTick;
                    LastPresentMs = (t2 - t1) * msPerTick;
                    DrawMsTotal += LastDrawMs;
                    PresentMsTotal += LastPresentMs;
                    presentMs = LastPresentMs;
                    recorded = true;
                }
            }
            lock (_presentLock)
            {
                _presenting = false;
                if (recorded && _autoGear) _autoGearSamples.Add(presentMs);
            }
            if (recorded && _autoGear) EvaluateAutoGear();
        }
    }

    /// <summary>Pure adaptive gear step for a measurement window (public for selftest).</summary>
    public static float NextAutoGear(float current, double avgPresentMs, double p95PresentMs)
    {
        current = Math.Clamp(current, 0.5f, 1f);
        if (avgPresentMs > 80.0 || p95PresentMs > 150.0) return 0.5f;
        if (avgPresentMs > 25.0 || p95PresentMs > 50.0)
        {
            if (current >= 0.99f) return 0.75f;
            if (current > 0.51f) return 0.5f;
            return current;
        }
        if (avgPresentMs < 6.0 && p95PresentMs < 15.0)
        {
            if (current <= 0.51f) return 0.75f;
            if (current <= 0.76f) return 1.0f;
        }
        return current;
    }

    private void EvaluateAutoGear()
    {
        if (!_autoGear || _disposed) return;
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double msPerTick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (_autoWindowStartTicks == 0) _autoWindowStartTicks = now;
        if ((now - _autoWindowStartTicks) * msPerTick < 2000.0) return;
        double[] samples;
        lock (_presentLock)
        {
            samples = _autoGearSamples.ToArray();
            _autoGearSamples.Clear();
            _autoWindowStartTicks = now;
        }
        if (samples.Length < 3) return;
        if ((now - _autoLastChangeTicks) * msPerTick < 3000.0) return;
        Array.Sort(samples);
        double sum = 0;
        for (int i = 0; i < samples.Length; i++) sum += samples[i];
        double avg = sum / samples.Length;
        double p95 = samples[Math.Clamp((int)Math.Round((samples.Length - 1) * 0.95), 0, samples.Length - 1)];
        float target = NextAutoGear(RenderScale, avg, p95);
        if (Math.Abs(target - RenderScale) > 1e-4f)
        {
            _autoLastChangeTicks = now;
            Console.WriteLine($"overlay auto gear -> {target:F2}x (present avg={avg:F1}ms p95={p95:F1}ms, samples={samples.Length})");
            SetRenderScale(target);
        }
    }

    /// <summary>
    /// Select the render gear from the MFD value. requested &lt;= 0 means AUTO (adaptive);
    /// positive values are fixed 1.0 / 0.75 / 0.5. Called at startup and on the 500ms config poll.
    /// </summary>
    public void SetRenderGear(float requested)
    {
        if (requested <= 0.001f)
        {
            if (!_autoGear)
            {
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                lock (_presentLock)
                {
                    _autoGearSamples.Clear();
                    _autoWindowStartTicks = now;
                    _autoLastChangeTicks = now - (long)(10000.0 * System.Diagnostics.Stopwatch.Frequency / 1000.0);
                }
                _autoGear = true;
                Console.WriteLine($"overlay render gear -> AUTO (adaptive; current {RenderScale:F2}x)");
            }
            return;
        }
        _autoGear = false;
        SetRenderScale(requested);
    }

    /// <summary>Processes pending window messages; returns false once the window is gone.</summary>
    public bool PumpMessages()
    {
        while (NativeMethods.PeekMessage(out var msg, IntPtr.Zero, 0, 0, NativeMethods.PM_REMOVE))
        {
            if (msg.message == NativeMethods.WM_QUIT)
            {
                Running = false;
                return false;
            }
            NativeMethods.TranslateMessage(ref msg);
            NativeMethods.DispatchMessage(ref msg);
        }
        return Running;
    }

    public void RequestClose() => Running = false;

    private volatile bool _visible = true;
    private readonly IntPtr _invisibleCursor = NativeMethods.CreateInvisibleCursor();

    /// <summary>
    /// Show/hide the overlay window. Hiding it while the game is not focused is what makes
    /// clicks pass through to other applications: a topmost, transparent-by-hit-test window
    /// still owns the mouse over its whole area in some compositor states.
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        NativeMethods.ShowWindow(_hwnd, visible ? NativeMethods.SW_SHOWNOACTIVATE : NativeMethods.SW_HIDE);
        if (visible)
        {
            lock (_presentLock) _forcePresent = true;
            _presentSignal.Set();
            ApplyDpiScale();
            ApplyCursorHoleRegion(_winW, _winH);
            NativeMethods.SetWindowPos(_hwnd, (IntPtr)NativeMethods.HWND_TOPMOST, _originX, _originY, Width, Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
    }

    public bool IsVisible => _visible;

    private IntPtr WndProcImpl(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_NCHITTEST:
                // Click-through: never claim the mouse.
                return (IntPtr)NativeMethods.HTTRANSPARENT;
            case NativeMethods.WM_SETCURSOR:
                // Own an invisible cursor so nothing is painted over the game, regardless of
                // which window Windows decides is the cursor owner.
                if (_invisibleCursor != IntPtr.Zero) NativeMethods.SetCursor(_invisibleCursor);
                return (IntPtr)1;
            case NativeMethods.WM_HOTKEY:
                HotkeyPressed?.Invoke(wParam.ToInt32());
                return IntPtr.Zero;
            case NativeMethods.WM_LBUTTONDOWN:
                // 正常情况收不到（窗口是穿透的）。收到了就说明这一下点击被我们吃掉了，
                // 交给宿主去激活游戏，别让它变成"点了没反应"。
                LeftClickWhileInactive?.Invoke();
                return IntPtr.Zero;
            case NativeMethods.WM_LBUTTONUP:
                return IntPtr.Zero;
            case NativeMethods.WM_DESTROY:
                NativeMethods.PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void DisposeRenderTarget()
    {
        _drawer?.Dispose();
        _drawer = null;
        _renderTarget?.Dispose();
        _renderTarget = null;
        _backBuffer?.Dispose();
        _backBuffer = null;
    }

    /// <summary>把覆盖层插到另一个窗口下面（两者都保持 topmost）。
    /// 面板打开时用它：HUD 仍可见，但压不到 MFD 面板上面。</summary>
    public void PlaceBelow(IntPtr other)
    {
        if (other == IntPtr.Zero || _hwnd == IntPtr.Zero) return;
        NativeMethods.SetWindowPos(_hwnd, other, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    public void Dispose()
    {
        _disposed = true;
        _running = false;
        _presentSignal.Set();
        try { _presentThread?.Join(2500); } catch { }
        _presentThread = null;
        lock (_gfxLock)
        {
            DisposeRenderTarget();
            _visual?.Dispose();
            _target?.Dispose();
            _dcomp?.Dispose();
            _swapchain?.Dispose();
            _d2dFactory?.Dispose();
            _dwrite?.Dispose();
            _context?.Dispose();
            _device?.Dispose();
        }
        _presentSignal.Dispose();
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwnd, 1);
            NativeMethods.UnregisterHotKey(_hwnd, 2);
            NativeMethods.UnregisterHotKey(_hwnd, 3);
            NativeMethods.UnregisterHotKey(_hwnd, 4);
            NativeMethods.UnregisterHotKey(_hwnd, 5);
            NativeMethods.UnregisterHotKey(_hwnd, 6);
            NativeMethods.UnregisterHotKey(_hwnd, 7);
            NativeMethods.UnregisterHotKey(_hwnd, 8);
            NativeMethods.UnregisterHotKey(_hwnd, 9);
            NativeMethods.UnregisterHotKey(_hwnd, 10);
            NativeMethods.UnregisterHotKey(_hwnd, 11);
            NativeMethods.UnregisterHotKey(_hwnd, 12);
            NativeMethods.UnregisterHotKey(_hwnd, 13);
            NativeMethods.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }
}





















