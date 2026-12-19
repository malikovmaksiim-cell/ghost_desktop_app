using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GhostDesktop;

internal static class Program
{
    private static int checkedCount;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checkedCount++;
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--live"]) { TestWindow(); return; }
        var area = new Rect(0,0,1920,1040);
        var ledge = Stage.Perch(area,new Rect(200,350,930,500),1);
        var floor = new Stage(area,1,null);
        var room = floor with { Ledge = ledge };
        Check(ledge is Rect { Left: 270, Right: 1060, Top: 350 }, "Ledge margins");
        Check(Stage.Perch(area,new Rect(0,0,1920,1040),1) == null, "Maximized window");
        Check(Stage.Perch(area,new Rect(0,200,90,120),1) == null, "Too narrow");
        Check(Stage.Perch(area,new Rect(0,140,600,300),1.5) == null, "DPI clearance");
        var boo = new Behavior(floor,42);
        void Run(int frames, Stage stage, double idle = 0)
        {
            for (int i=0; i<frames; i++) boo.Tick(1/30d,stage,new Point(45,70),idle);
        }
        Check(boo.Position.Y == floor.Ground, "Starts at taskbar");
        Run(600,room);
        Check(boo.Position.Y == 350 && boo.Position.X >= 270 && boo.Position.X <= 1060, "Can land on a window");
        Run(150,floor);
        Check(boo.Position.Y == floor.Ground, "Returns when window disappears");
        boo.Windows = false;
        Run(1100,room);
        Check(boo.Position.Y == floor.Ground, "Windows switch");
        boo.SetMode(Mode.Stay);
        var anchored = boo.Position;
        Run(480,room);
        Check(boo.Position == anchored, "Pin prevents movement");
        boo.Nap();
        Run(60,floor);
        Check(boo.Sleeping,"Manual sleep stays asleep");
        boo.Pat();
        Check(!boo.Sleeping, "Click wakes");
        Run(150,floor,0);
        Run(100,floor,125);
        Check(boo.Sleeping, "Idle sleep");
        Run(5,floor);
        Check(!boo.Sleeping, "Wake on activity");
        boo.SetMode(Mode.Follow);
        Run(260,floor);
        Check((boo.Position-new Point(45,70)).Length < 140, "Pursuit");
        Point resting = boo.Position;
        for (int i=0; i<10; i++) boo.Tick(1/30d,floor,resting-new Vector(0,55),0);
        Check(boo.Position == resting, "Allows catching the ghost");
        boo.Pat();
        Check(boo.Mode == Mode.Walk && boo.Pose.Action == Act.Pet, "Click ends pursuit");
        boo.Grab();
        boo.Drag(new Point(-400,2000),floor);
        Check(boo.Position == new Point(floor.Left,floor.Ground), "Drag clamped");
        boo.Windows = true;
        boo.Drag(new Point(690,353),room);
        boo.Drop(room);
        Check(boo.Position.Y == 350 && !boo.Held, "Snap when dropped");
        var other = new Stage(new Rect(-1600,-400,1600,900),1.65,null);
        Run(300,other);
        Check(other.Area.Contains(boo.Position), "Negative monitor coordinates");
        boo.Snack();
        Check(boo.Pose.Action == Act.Snack,"Cookie");
        Run(90,other);
        Check(boo.Pose.Action == Act.Idle, "Snack completes");
        boo.Surprise();
        Check(boo.Pose.Action == Act.Boo, "Surprise");
        boo.Recall(floor);
        Check(boo.Position.Y == floor.Ground && boo.Mode == Mode.Walk, "Recall from tray");
        Console.WriteLine($"{checkedCount} behavior checks passed.");
        var app = new Application();
        var menu = new ControlPanel(boo,new Settings());
        var root = (FrameworkElement)menu.Content;
        root.Measure(new Size(menu.Width,menu.Height));
        root.Arrange(new Rect(0,0,menu.Width,menu.Height));
        root.UpdateLayout();
        var panel = Render((int)menu.Width,(int)menu.Height,root);
        var sprites = Draw(1080,560,dc =>
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(37,34,65)),null,new Rect(0,0,1080,560));
            for (int row = 0; row<2; row++)
            for (int i=0; i<4; i++)
            {
                var act = (Act)((i+row*4)%7);
                dc.PushTransform(new TranslateTransform(i*270,row*280+10));
                dc.PushTransform(new ScaleTransform(1.5,1.5));
                Art.Draw(dc,new Pose(1.3,act,1.08,new Vector(.5,-.4),0,false,false,false),i);
                dc.Pop();
                dc.Pop();
            }
        });
        Check(Frame(sprites).Length > 12000 && Frame(panel).Length > 8000, "Drawing and menu render");
        Console.WriteLine("All poses and control panel rendered.");
        if (args.Length != 1) return;
        Directory.CreateDirectory(args[0]);
        File.WriteAllBytes(Path.Combine(args[0],"states.png"),Frame(sprites));
        File.WriteAllBytes(Path.Combine(args[0],"panel.png"),Frame(panel));
        Icon(Path.Combine(args[0],"Boo.ico"));
    }

    private static void TestWindow()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var s = new Settings();
        int saves = 0;
        var pet = new PetWindow(s, _ => saves++);
        Exception? error = null;
        pet.Loaded += async (_,_) =>
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(380);
                Check(pet.IsVisible && pet.Topmost && !pet.ShowInTaskbar && pet.AllowsTransparency, "Overlay");
                Check(new WindowInteropHelper(pet).Handle != IntPtr.Zero, "Window handle");
                Check(pet.PointToScreen(new Point(90,148)).Y > 0 || System.Windows.Forms.Screen.AllScreens.Length > 1, "Rendered position");
                var menu = pet.OwnedWindows.OfType<ControlPanel>().Single();
                void Open()
                {
                    pet.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Right)
                        { RoutedEvent = UIElement.MouseRightButtonUpEvent });
                    Check(menu.IsVisible && menu.IsLoaded, "Open menu");
                }
                void Press(string name)
                {
                    ((Button)menu.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                Open();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Check(menu.IsVisible, "Menu remains open");
                Press("Lilac"); Press("Large"); Press("Pin");
                Check(s.Locked && s.Color == 3 && s.Size == 2 && saves == 3 && pet.Width > 200, "Preferences");
                Press("Nap");
                Check(!menu.IsVisible, "Action dismisses");
                Open();
                Check(((TextBlock)menu.FindName("NapText")).Text == "Разбудить", "Sleep toggle");
                Press("Nap");
                Open(); Press("Stash");
                Check(!pet.IsVisible, "Hide in tray");
                pet.Recall();
                Check(pet.IsVisible && !s.Locked, "Recall");
                Open(); Press("Quit");
                Check(!pet.IsVisible, "Close menu and pet");
            }
            catch (Exception ex) { error = ex; app.Shutdown(1); }
        };
        app.Run(pet);
        if (error != null) throw error;
        Console.WriteLine($"{checkedCount} live window checks passed.");
    }

    private static RenderTargetBitmap Render(int w, int h, Visual v)
    {
        var target = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        target.Render(v);
        target.Freeze();
        return target;
    }

    private static RenderTargetBitmap Draw(int w, int h, Action<DrawingContext> paint)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) paint(dc);
        return Render(w,h,visual);
    }

    private static byte[] Frame(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var buffer = new MemoryStream();
        encoder.Save(buffer);
        return buffer.ToArray();
    }

    private static void Icon(string file)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var frames = sizes.Select(n => Frame(Draw(n,n,dc =>
        {
            double k = n/132d;
            dc.PushTransform(new ScaleTransform(k,k));
            dc.PushTransform(new TranslateTransform(-24,-21));
            Art.Draw(dc,new Pose(0,Act.Idle,0,default,0,false,false,false),0,true);
            dc.Pop();
            dc.Pop();
        }))).ToArray();
        using var writer = new BinaryWriter(File.Create(file));
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)frames.Length);
        int start = 6 + frames.Length*16;
        for (int i=0; i<frames.Length; i++)
        {
            writer.Write((byte)sizes[i]);
            writer.Write((byte)sizes[i]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(frames[i].Length);
            writer.Write(start);
            start += frames[i].Length;
        }
        foreach (var bytes in frames) writer.Write(bytes);
    }
}
