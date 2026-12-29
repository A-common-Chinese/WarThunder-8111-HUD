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
    private ID2D1Factory1? _d2dFactory;
    private IDWriteFactory? _dwrite;
    private ID2D1RenderTarget? _renderTarget;
    private HudDrawer? _drawer;
    private ID3D11Texture2D? _backBuffer;

    public int Width { get; private set; }
    public int Height { get; private set; }
    /// <summary>Internal swap-chain resolution / window pixels. 4K defaults to 0.50 (see ResolveRenderScale).</summary>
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
        RenderScale = ResolveRenderScale(width, height);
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
    /// Internal overlay resolution scale. 4K full-screen premultiplied composition is bandwidth
    /// bound inside DWM; currently 4K renders at 0.75 (2880x1620) and DirectComposition upscales
    /// to 3840x2160 for sharper text; 1440p and below stay native (1.0).
    /// Override for tests with WTHUD_OVERLAY_SCALE=0.5..1.0 (or "full"/"off" to disable).
    /// </summary>
    private static float ResolveRenderScale(int width, int height)
    {
        var env = Environment.GetEnvironmentVariable("WTHUD_OVERLAY_SCALE");
        if (!string.IsNullOrWhiteSpace(env))
        {
            if (env.Equals("full", StringComparison.OrdinalIgnoreCase) || env.Equals("off", StringComparison.OrdinalIgnoreCase))
                return 1f;
            if (float.TryParse(env, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var f))
                return Math.Clamp(f, 0.25f, 1.0f);
        }
        long pixels = (long)width * height;
        // User-requested 2026-12-29: render 4K at 0.75 (2880x1620) for sharper HUD; 1440p and
        // below stay native. WTHUD_OVERLAY_SCALE=0.5/full still overrides for comparison.
        return pixels >= 7_000_000 ? 0.75f : 1.0f;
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

        float newScale = ResolveRenderScale(width, height);
        bool scaleChanged = Math.Abs(newScale - RenderScale) > 1e-4f;
        if (resized || scaleChanged)
        {
            lock (_gfxLock)
            {
                _winW = width; _winH = height;
                Width = width; Height = height;
                RenderScale = newScale;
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
            var scale = 96f / dpi;
            // The swap-chain is rendered at RenderScale; scale the composition visual back up
            // to the full physical window. For 1.0 this is the identity transform.
            _visual!.SetTransform(Matrix3x2.CreateScale(1f / Math.Max(0.01f, RenderScale)));
            DpiScale = 1f;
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
    /// Enqueue the latest frame and return immediately. The presenter thread coalesces frames:
    /// if it is still blocked in a slow Present, only the newest prims will be drawn next.
    /// </summary>
    public void Present(IReadOnlyList<HudPrim> prims)
    {
        if (_disposed || _drawer == null || _swapchain == null) return;
        HudPrim[] copy = prims as HudPrim[] ?? System.Linq.Enumerable.ToArray(prims);
        lock (_presentLock)
        {
            _pendingPrims = copy;
            _hasPending = true;
        }
        _presentSignal.Set();
    }

    private void PresentLoop()
    {
        while (_running)
        {
            _presentSignal.WaitOne(50);
            if (!_running) break;
            HudPrim[]? frame = null;
            lock (_presentLock)
            {
                if (_hasPending)
                {
                    frame = _pendingPrims;
                    _lastPrims = frame;
                    _pendingPrims = null;
                    _hasPending = false;
                    _forcePresent = false;
                }
                else if (_forcePresent && _lastPrims != null)
                {
                    frame = _lastPrims;
                    _forcePresent = false;
                }
            }
            if (frame == null) continue;
            if (!_visible) continue; // hidden: drop draws/presents; SetVisible(true) forces a repaint
            lock (_gfxLock)
            {
                if (_disposed || _drawer == null || _swapchain == null || _renderTarget == null) continue;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                // Prim coordinates stay in physical window pixels; map them into the scaled target.
                _renderTarget.Transform = Matrix3x2.CreateScale(RenderScale);
                _drawer.RenderFrame(frame, 0, 0, 0, 0);
                long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                bool skipped = false;
                try
                {
                    // Default: blocking Present on the dedicated presenter thread. It paces
                    // itself to DWM and never drops frames (measured 15-19 real fps at 60Hz
                    // main loop vs 6-10 with DoNotWait/24Hz), while the main loop keeps running.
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
                long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
                PresentTotal++;
                LastPresentSkipped = skipped;
                double msPerTick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                LastDrawMs = (t1 - t0) * msPerTick;
                LastPresentMs = (t2 - t1) * msPerTick;
                DrawMsTotal += LastDrawMs;
                PresentMsTotal += LastPresentMs;
            }
        }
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

    private bool _visible = true;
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





















