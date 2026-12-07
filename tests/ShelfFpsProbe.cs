using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

// 挂绳窗口性能探针：复现「多层卡片 + 投影 + BitmapCache + 整体位移」的组合，
// 逐项开关，定位到底是哪一项让软件渲染掉帧。
internal static class ShelfFpsProbe
{
    [STAThread]
    public static void Main(string[] args)
    {
        int count = 50;
        bool effect = false, cache = false, mask = false, slide = true, opacity = false, scale = false;
        foreach (var arg in args)
        {
            if (arg.StartsWith("--count=")) count = int.Parse(arg.Substring(8));
            else if (arg == "--effect") effect = true;
            else if (arg == "--cache") cache = true;
            else if (arg == "--mask") mask = true;
            else if (arg == "--static") slide = false;
            else if (arg == "--opacity") opacity = true;
            else if (arg == "--scale") scale = true;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false,
            Width = 1000, Height = 220, Left = 40, Top = 40
        };
        var host = new Canvas { Width = 1000, Height = 220 };
        var track = new Canvas { Width = 1000, Height = 220 };
        host.Children.Add(track);
        var move = new TranslateTransform(0, 0);
        host.RenderTransform = move;
        window.Content = host;

        for (int i = 0; i < count; i++)
        {
            var card = new Grid { Width = 164, Height = 178 };
            var surface = new Border { CornerRadius = new CornerRadius(12), Background = Brushes.White, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gainsboro };
            if (effect) surface.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Opacity = 0.2 };
            surface.Child = new Rectangle { Fill = new SolidColorBrush(Color.FromRgb((byte)(40 + i * 4), 120, 200)), Margin = new Thickness(6) };
            card.Children.Add(surface);
            if (cache) card.CacheMode = new BitmapCache { RenderAtScale = scale ? 1.5 : 1 };
            if (opacity) card.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.2, 1, TimeSpan.FromSeconds(0.4)));
            Canvas.SetLeft(card, 30 + i * 176);
            Canvas.SetTop(card, 10);
            track.Children.Add(card);
        }

        if (mask)
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            brush.GradientStops.Add(new GradientStop(Colors.White, 0.08));
            brush.GradientStops.Add(new GradientStop(Colors.White, 0.92));
            brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            host.OpacityMask = brush;
        }

        window.Show();

        int frames = 0;
        double y = 0;
        var watch = Stopwatch.StartNew();
        EventHandler tick = null;
        tick = delegate
        {
            frames++;
            if (slide) { y = y <= -240 ? 0 : y - 2; move.Y = y; }
            if (watch.Elapsed.TotalSeconds >= 3)
            {
                CompositionTarget.Rendering -= tick;
                double fps = frames / watch.Elapsed.TotalSeconds;
                Console.WriteLine(string.Format("cards={0} effect={1} cache={2} mask={3} slide={4} opacity={5} scale150={6} -> fps={7:0.0}",
                    count, effect, cache, mask, slide, opacity, scale, fps));
                app.Shutdown();
            }
        };
        CompositionTarget.Rendering += tick;
        app.Run();
    }
}
