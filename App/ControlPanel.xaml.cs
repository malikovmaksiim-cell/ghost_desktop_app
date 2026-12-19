using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GhostDesktop;

public partial class ControlPanel : Window
{
    private readonly Behavior boo;
    private readonly Settings settings;
    internal event Action? Changed, HideRequested, ExitRequested;
    private static readonly Brush Selected = new SolidColorBrush(Color.FromRgb(78,72,111));
    private static readonly Brush Purple = new SolidColorBrush(Color.FromRgb(162,139,243));

    internal ControlPanel(Behavior behavior, Settings preferences)
    {
        boo = behavior;
        settings = preferences;
        InitializeComponent();
        Refresh();
        Deactivated += (_,_) => Hide();
        PreviewKeyDown += (_,e) => { if (e.Key == Key.Escape) Hide(); };
    }

    internal void Refresh()
    {
        bool pinned = boo.Mode == Mode.Stay;
        bool playing = boo.Mode == Mode.Follow;
        Status.Text = boo.Sleeping ? "Видит сны" : playing ? "Ловит курсор" :
            pinned ? "Закреплён на месте" : "Гуляет по столу";
        PlayText.Text = playing ? "Закончить" : "Играть";
        NapText.Text = boo.Sleeping ? "Разбудить" : "Спать";
        Pin.ToolTip = pinned ? "Отпустить гулять" : "Закрепить на месте";
        Pin.Background = pinned ? Selected : Brushes.Transparent;
        Pin.Foreground = pinned ? Brushes.White : Brushes.Lavender;
        Portrait.Theme = settings.Color;
        Portrait.Pose = new Pose(0, Act.Hello, 0, new Vector(), 0, false, false, false);
        Portrait.InvalidateVisual();
        foreach (var b in new[] { Moon, Mint, Peach, Lilac })
        {
            bool selected = (string)b.Tag == settings.Color.ToString();
            b.BorderBrush = selected ? b.Background : Brushes.Transparent;
            b.Content = selected ? "✓" : "";
            b.FontWeight = FontWeights.Bold;
            b.Foreground = Brushes.MidnightBlue;
        }
        foreach (var b in new[] { Small, Medium, Large })
            b.Background = (string)b.Tag == settings.Size.ToString() ? Selected : Brushes.Transparent;
        Track.Background = settings.WalkWindows ? Purple : Selected;
        Knob.HorizontalAlignment = settings.WalkWindows ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    private void Apply(bool dismiss = false)
    {
        Changed?.Invoke();
        if (dismiss) Hide();
        else Refresh();
    }
    private void TogglePlay(object sender, RoutedEventArgs e)
    {
        boo.SetMode(boo.Mode == Mode.Follow ? Mode.Walk : Mode.Follow);
        Apply(true);
    }
    private void TogglePin(object sender, RoutedEventArgs e)
    {
        boo.SetMode(boo.Mode == Mode.Stay ? Mode.Walk : Mode.Stay);
        Apply();
    }
    private void ToggleNap(object sender, RoutedEventArgs e)
    {
        if (boo.Sleeping) boo.Wake(); else boo.Nap();
        Apply(true);
    }
    private void Feed(object sender, RoutedEventArgs e) { boo.Snack(); Apply(true); }
    private void ToggleWindows(object sender, RoutedEventArgs e)
    {
        boo.Windows = settings.WalkWindows = !settings.WalkWindows;
        Apply();
    }
    private void PickColor(object sender, RoutedEventArgs e)
    {
        settings.Color = int.Parse((string)((Button)sender).Tag);
        Apply();
    }
    private void PickSize(object sender, RoutedEventArgs e)
    {
        settings.Size = int.Parse((string)((Button)sender).Tag);
        Apply();
    }
    private void ExitPet(object sender, RoutedEventArgs e) => ExitRequested?.Invoke();
    private void ToTray(object sender, RoutedEventArgs e)
    {
        Hide();
        HideRequested?.Invoke();
    }
}
