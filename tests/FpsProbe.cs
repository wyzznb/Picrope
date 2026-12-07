using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// 帧率探针：模拟图绳的透明分层窗口 + 每帧位移，统计 CompositionTarget.Rendering 的真实帧率。
internal static class FpsProbe
{
    [STAThread]
    public static void Main(string[] args)
    {
        bool over = Array.IndexOf(args, "--override") >= 0;
        bool anim = Array.IndexOf(args, "--animation") >= 0;
        bool opaque = Array.IndexOf(args, "--opaque") >= 0;
        bool big = Array.IndexOf(args, "--big") >= 0;
        bool full = Array.IndexOf(args, "--full") >= 0;
        if (over) Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(240));

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = !opaque,
            Background = opaque ? Brushes.White : Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            Width = big ? 2560 : 1000,
            Height = 220,
            Left = 0,
            Top = 0
        };
        var canvas = new Canvas();
        var box = new Rectangle { Width = 120, Height = 120, Fill = Brushes.SteelBlue };
        var text = new TextBlock { Text = "", FontSize = 20, Foreground = Brushes.Black };
        Canvas.SetTop(text, 150);
        canvas.Children.Add(box);
        canvas.Children.Add(text);
        Rectangle sheet = null;
        if (full)
        {
            // 全窗口损伤：铺满窗口的矩形每帧位移，迫使整窗重绘。
            sheet = new Rectangle { Width = big ? 2560 : 1000, Height = 220, Fill = new LinearGradientBrush(Colors.White, Colors.Gainsboro, 0) };
            canvas.Children.Add(sheet);
        }
        window.Content = canvas;
        window.Show();

        if (anim)
        {
            // 用一个零影响的循环动画把 WPF 渲染节拍拉到 240Hz。
            var drive = new DoubleAnimation(0.99, 1, TimeSpan.FromSeconds(1)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
            Timeline.SetDesiredFrameRate(drive, 240);
            text.BeginAnimation(UIElement.OpacityProperty, drive);
        }

        int frames = 0;
        double x = 0, sheetMove = 0;
        var clock = Stopwatch.StartNew();
        EventHandler tick = null;
        tick = delegate
        {
            frames++;
            x = x >= 860 ? 0 : x + 3;
            Canvas.SetLeft(box, x);
            if (full && sheet != null) { sheetMove += 1; Canvas.SetTop(sheet, sheetMove % 8); }
            if (clock.Elapsed.TotalSeconds >= 3)
            {
                CompositionTarget.Rendering -= tick;
                double fps = frames / clock.Elapsed.TotalSeconds;
                double tier = RenderCapability.Tier >> 16;
                Console.WriteLine((over ? "override240" : "default") + (anim ? "+anim" : "") + (opaque ? "+opaque" : "+layered") + (big ? "+big2560" : "+w1000") + (full ? "+full" : "") + ": frames=" + frames + " fps=" + fps.ToString("0.0") + " tier=" + tier);
                app.Shutdown();
            }
        };
        CompositionTarget.Rendering += tick;
        app.Run();
    }
}
