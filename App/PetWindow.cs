using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace GhostDesktop;

internal sealed class PetWindow : Window
{
    private readonly Sprite sprite = new();
    private readonly Settings settings;
    private readonly Action<Settings> store;
    private readonly Behavior boo;
    private readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Forms.NotifyIcon tray = new();
    private readonly ControlPanel panel;
    private Stage stage;
    private Rect? frame;
    private IntPtr handle;
    private double lastTime, nextSample, idle;
    private int lastX = int.MinValue, lastY = int.MinValue;
    private Point? press;
    private Vector offset;
    private bool doubleTap, exiting;

    internal PetWindow() : this(Settings.Read(), prefs => prefs.Save()) { }

    internal PetWindow(Settings preferences, Action<Settings> save)
    {
        Title = "Ghost Desktop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Top = 0;
        Content = sprite;
        sprite.Cursor = Cursors.Hand;
        settings = preferences;
        store = save;
        var start = settings.Locked ? new Point(settings.X,settings.Y) : Desktop.Cursor;
        stage = Desktop.GetStage(start,settings.Factor);
        boo = new Behavior(stage) { Windows = settings.WalkWindows };
        if (settings.Locked)
        {
            boo.SetMode(Mode.Stay);
            boo.Drag(start,stage);
        }
        panel = new ControlPanel(boo,settings);
        panel.Changed += () => { ApplySettings(); Save(); };
        panel.HideRequested += () => { timer.Stop(); Hide(); };
        panel.ExitRequested += Close;
        panel.Closing += (_, e) =>
        {
            if (exiting) return;
            e.Cancel = true;
            panel.Hide();
        };
        Closing += (_,_) => exiting = true;

        SourceInitialized += (_,_) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Desktop.NoActivation(handle);
            panel.Owner = this;
            Redraw();
        };
        Loaded += (_,_) =>
        {
            tray.Text = "Бу  •  Ghost Desktop\nКлик — позвать, правая кнопка — меню";
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ??
                System.Drawing.SystemIcons.Application;
            tray.MouseClick += (_,e) =>
            {
                if (e.Button == Forms.MouseButtons.Right)
                {
                    if (!IsVisible) Recall();
                    ShowPanel();
                }
                else if (e.Button == Forms.MouseButtons.Left) Recall();
            };
            tray.Visible = true;
            timer.Start();
        };
        Closed += (_,_) =>
        {
            timer.Stop();
            tray.Visible = false;
            tray.Icon?.Dispose();
            tray.Dispose();
        };

        MouseLeftButtonDown += StartHold;
        MouseMove += Drag;
        MouseLeftButtonUp += EndHold;
        LostMouseCapture += (_,_) => { press = null; boo.Drop(stage); };
        MouseRightButtonUp += (_,_) => { if (!IsMouseCaptured) ShowPanel(); };
        timer.Interval = TimeSpan.FromMilliseconds(33);
        timer.Tick += (_,_) => Tick();
        DpiChanged += (_,_) => { nextSample = 0; lastX = int.MinValue; };
        ApplySettings();
    }

    private void ApplySettings()
    {
        double factor = settings.Factor;
        Width = Sprite.W * factor;
        Height = Sprite.H * factor;
        sprite.SizeFactor = factor;
        sprite.Theme = settings.Color;
        stage = Desktop.GetStage(boo.Position,factor,frame);
        boo.Tick(0,stage,Desktop.Cursor,0);
        Redraw();
    }

    private void Save()
    {
        settings.Locked = boo.Mode == Mode.Stay;
        settings.X = boo.Position.X;
        settings.Y = boo.Position.Y;
        store(settings);
    }

    internal void Recall()
    {
        if (exiting) return;
        panel.Hide();
        if (IsMouseCaptured) ReleaseMouseCapture();
        stage = Desktop.GetStage(Desktop.Cursor,settings.Factor);
        boo.Recall(stage);
        Save();
        if (!IsVisible) Show();
        lastX = int.MinValue;
        Redraw();
        timer.Start();
    }

    private void ShowPanel()
    {
        if (exiting) return;
        if (panel.IsVisible) { panel.Hide(); return; }
        panel.Refresh();
        Desktop.PlaceMenu(panel,boo.Position,settings.Factor);
        panel.Show();
        panel.Activate();
        panel.Focus();
    }

    private void StartHold(object sender, MouseButtonEventArgs e)
    {
        panel.Hide();
        Point mouse = Desktop.Cursor;
        if (!CaptureMouse()) return;
        press = mouse;
        offset = boo.Position - mouse;
        doubleTap = e.ClickCount == 2;
    }

    private void Drag(object sender, MouseEventArgs e)
    {
        if (press is not Point start || !IsMouseCaptured) return;
        Point current = Desktop.Cursor;
        if (!boo.Held && (current-start).Length < 4*stage.Scale) return;
        if (!boo.Held) boo.Grab();
        stage = Desktop.GetStage(current,settings.Factor,frame);
        boo.Drag(current + offset,stage);
        Redraw();
    }

    private void EndHold(object sender, MouseButtonEventArgs e)
    {
        if (press == null) return;
        if (boo.Held)
        {
            boo.Drop(stage);
            if (boo.Mode == Mode.Stay) Save();
        }
        else if (doubleTap) boo.Surprise();
        else boo.Pat();
        press = null;
        ReleaseMouseCapture();
        Redraw();
    }

    private void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - lastTime,0,.08);
        lastTime = now;
        if (panel.IsVisible || press.HasValue) return;
        var cursor = Desktop.Cursor;
        if (now >= nextSample)
        {
            idle = Desktop.Idle();
            frame = settings.WalkWindows ? Desktop.Foreground(handle) : null;
            var near = boo.Mode == Mode.Follow ? cursor : boo.Position;
            stage = Desktop.GetStage(near,settings.Factor,frame);
            nextSample = now + .25;
        }
        boo.Tick(dt,stage,cursor,idle);
        timer.Interval = TimeSpan.FromMilliseconds(boo.Sleeping ? 75 : 33);
        Redraw();
    }

    private void Redraw()
    {
        sprite.Pose = boo.Pose;
        sprite.InvalidateVisual();
        if (handle == IntPtr.Zero) return;
        int x = (int)Math.Round(boo.Position.X - Sprite.X*stage.Scale);
        int y = (int)Math.Round(boo.Position.Y - Sprite.Y*stage.Scale);
        if (lastX == x && lastY == y) return;
        lastX = x;
        lastY = y;
        Desktop.Move(handle,x,y);
    }
}
