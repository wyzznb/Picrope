using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Data;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace ScreenLine
{
    internal sealed class CaptureMark
    {
        public string Tool, Text;
        public Point Start, End;
        public Color Color;
        public double Size;
        public readonly List<Point> Points = new List<Point>();
        // 重绘时复用画笔与排版结果，避免每次移动鼠标都重新构造并重新排版文字。
        internal Pen CachedPen;
        internal string PenKey;
        internal FormattedText CachedText;
        internal string TextKey;
    }

    internal sealed class CaptureSurface : FrameworkElement
    {
        internal BitmapSource Picture;
        internal Rect Selection = Rect.Empty;
        internal Rect Hover = Rect.Empty;
        internal readonly List<CaptureMark> Marks = new List<CaptureMark>();
        internal CaptureMark Pending;
        internal CaptureMark Selected;
        internal double Scale = 1;

        internal static Rect Region(Point start, Point end, Rect bounds)
        {
            var region = new Rect(start, end); region.Intersect(bounds); return region;
        }

        internal static readonly Typeface TextFace = new Typeface("Microsoft YaHei UI");

        internal static double TextSize(double size) { return Math.Max(16, size * 7); }

        internal static double TextSize(CaptureMark mark) { return TextSize(mark.Size); }

        internal static FormattedText Format(string value, double size, Brush brush)
        {
            return new FormattedText(value ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TextFace, size, brush, 1);
        }

        internal static Pen PenOf(CaptureMark mark)
        {
            string key = mark.Color.ToString() + "|" + mark.Size.ToString("0.###");
            if (mark.CachedPen == null || mark.PenKey != key)
            {
                var brush = new SolidColorBrush(mark.Color); brush.Freeze();
                var pen = new Pen(brush, mark.Size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                pen.Freeze();
                mark.CachedPen = pen; mark.PenKey = key;
            }
            return mark.CachedPen;
        }

        internal static FormattedText TextOf(CaptureMark mark)
        {
            double size = TextSize(mark);
            string key = size.ToString("0.##") + "|" + mark.Color.ToString() + "|" + (mark.Text ?? "");
            if (mark.CachedText == null || mark.TextKey != key)
            {
                var brush = new SolidColorBrush(mark.Color); brush.Freeze();
                mark.CachedText = Format(mark.Text, size, brush); mark.TextKey = key;
            }
            return mark.CachedText;
        }

        internal static Rect TextBounds(CaptureMark mark)
        {
            if (mark == null || mark.Tool != "文字") return Rect.Empty;
            var text = TextOf(mark);
            return new Rect(mark.Start, new Size(Math.Max(text.Width, 2), Math.Max(text.Height, 2)));
        }

        internal CaptureMark TextAt(Point point)
        {
            for (int i = Marks.Count - 1; i >= 0; i--)
                if (Marks[i].Tool == "文字" && TextBounds(Marks[i]).Contains(point)) return Marks[i];
            return null;
        }

        internal BitmapSource Export()
        {
            var region = new Int32Rect((int)Selection.X, (int)Selection.Y, (int)Selection.Width, (int)Selection.Height);
            if (region.Width < 1 || region.Height < 1) throw new InvalidOperationException("请先选择截图区域。");
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
            using (var drawing = visual.RenderOpen())
            {
                drawing.PushTransform(new TranslateTransform(-region.X, -region.Y));
                DrawPicture(drawing); drawing.Pop();
            }
            var result = new RenderTargetBitmap(region.Width, region.Height, 96, 96, PixelFormats.Pbgra32);
            result.Render(visual); result.Freeze(); return result;
        }

        void DrawPicture(DrawingContext drawing)
        {
            if (Picture == null) return;
            drawing.DrawImage(Picture, new Rect(0, 0, Picture.PixelWidth, Picture.PixelHeight));
            if (Selection.IsEmpty) return;
            drawing.PushClip(new RectangleGeometry(Selection));
            foreach (var mark in Marks) DrawMark(drawing, mark);
            if (Pending != null) DrawMark(drawing, Pending);
            drawing.Pop();
        }

        void DrawMark(DrawingContext drawing, CaptureMark mark)
        {
            var pen = PenOf(mark);
            var region = Region(mark.Start, mark.End, new Rect(0, 0, Picture.PixelWidth, Picture.PixelHeight));
            if (mark.Tool == "矩形") drawing.DrawRectangle(null, pen, region);
            else if (mark.Tool == "圆形") drawing.DrawEllipse(null, pen, new Point(region.X + region.Width / 2, region.Y + region.Height / 2), region.Width / 2, region.Height / 2);
            else if (mark.Tool == "箭头")
            {
                drawing.DrawLine(pen, mark.Start, mark.End);
                Vector direction = mark.End - mark.Start;
                if (direction.Length > 0)
                {
                    direction.Normalize(); Vector normal = new Vector(-direction.Y, direction.X);
                    Point neck = mark.End - direction * Math.Max(12, mark.Size * 4);
                    drawing.DrawLine(pen, neck + normal * mark.Size * 2.5, mark.End);
                    drawing.DrawLine(pen, neck - normal * mark.Size * 2.5, mark.End);
                }
            }
            else if (mark.Tool == "画笔")
            {
                if (mark.Points.Count == 1) drawing.DrawEllipse(pen.Brush, null, mark.Start, mark.Size / 2, mark.Size / 2);
                for (int i = 1; i < mark.Points.Count; i++) drawing.DrawLine(pen, mark.Points[i - 1], mark.Points[i]);
            }
            else if (mark.Tool == "文字")
                drawing.DrawText(TextOf(mark), mark.Start);
            else if (mark.Tool == "马赛克" && !region.IsEmpty && region.Width >= 1 && region.Height >= 1)
            {
                // 缩小选区后用最近邻放大，只遮挡用户划定的部分。
                var cropped = new CroppedBitmap(Picture, new Int32Rect((int)region.X, (int)region.Y, (int)region.Width, (int)region.Height));
                double ratio = Math.Max(1 / Math.Min(cropped.PixelWidth, cropped.PixelHeight), 1 / Math.Max(8, mark.Size * 5));
                var mosaic = new TransformedBitmap(cropped, new ScaleTransform(ratio, ratio));
                drawing.DrawImage(mosaic, region);
            }
        }

        protected override void OnRender(DrawingContext drawing)
        {
            drawing.PushTransform(new ScaleTransform(1 / Scale, 1 / Scale));
            DrawPicture(drawing);
            if (Picture != null)
            {
                double width = Picture.PixelWidth, height = Picture.PixelHeight;
                Rect highlight = Selection.IsEmpty ? Hover : Selection;
                // 用四块矩形拼遮罩：比每帧重建 CombinedGeometry 便宜，4K 下差别很明显。
                if (highlight.IsEmpty) drawing.DrawRectangle(ShadeBrush, null, new Rect(0, 0, width, height));
                else
                {
                    if (highlight.Top > 0) drawing.DrawRectangle(ShadeBrush, null, new Rect(0, 0, width, highlight.Top));
                    if (highlight.Bottom < height) drawing.DrawRectangle(ShadeBrush, null, new Rect(0, highlight.Bottom, width, height - highlight.Bottom));
                    if (highlight.Left > 0) drawing.DrawRectangle(ShadeBrush, null, new Rect(0, highlight.Top, highlight.Left, highlight.Height));
                    if (highlight.Right < width) drawing.DrawRectangle(ShadeBrush, null, new Rect(highlight.Right, highlight.Top, width - highlight.Right, highlight.Height));
                }
                EnsurePens();
                if (Selection.IsEmpty && !Hover.IsEmpty)
                    drawing.DrawRectangle(null, edgePen, Hover);
                if (!Selection.IsEmpty)
                {
                    drawing.DrawRectangle(null, edgePen, Selection);
                    double size = 6 * Scale;
                    drawing.DrawRectangle(Brushes.White, gripPen, new Rect(Selection.Left - size / 2, Selection.Top - size / 2, size, size));
                    drawing.DrawRectangle(Brushes.White, gripPen, new Rect(Selection.Right - size / 2, Selection.Top - size / 2, size, size));
                    drawing.DrawRectangle(Brushes.White, gripPen, new Rect(Selection.Left - size / 2, Selection.Bottom - size / 2, size, size));
                    drawing.DrawRectangle(Brushes.White, gripPen, new Rect(Selection.Right - size / 2, Selection.Bottom - size / 2, size, size));
                }
                if (Selected != null && Marks.Contains(Selected))
                {
                    // 选中的文字画虚线框，提示可以拖动、可以点进去改字。
                    var bounds = TextBounds(Selected); bounds.Inflate(4 * Scale, 3 * Scale);
                    drawing.DrawRectangle(null, dashedPen, bounds);
                }
            }
            drawing.Pop();
        }

        static readonly SolidColorBrush ShadeBrush = FrozenBrush(Color.FromArgb(125, 0, 0, 0));
        static readonly SolidColorBrush EdgeBrush = FrozenBrush(Color.FromRgb(71, 153, 255));
        static readonly SolidColorBrush GripBrush = FrozenBrush(Colors.DodgerBlue);
        Pen edgePen, gripPen, dashedPen;
        double penScale = double.NaN;

        static SolidColorBrush FrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color); brush.Freeze(); return brush;
        }

        void EnsurePens()
        {
            if (edgePen != null && penScale == Scale) return;
            penScale = Scale;
            edgePen = new Pen(EdgeBrush, Scale); edgePen.Freeze();
            gripPen = new Pen(GripBrush, Scale); gripPen.Freeze();
            dashedPen = new Pen(EdgeBrush, Scale) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) }; dashedPen.Freeze();
        }
    }

    internal sealed class CaptureWindow : Window
    {
        internal readonly CaptureSurface Surface = new CaptureSurface();
        internal readonly Dictionary<string, Button> Tools = new Dictionary<string, Button>();
        readonly TaskCompletionSource<BitmapSource> completion = new TaskCompletionSource<BitmapSource>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly Canvas controls = new Canvas();
        readonly Border toolbar;
        readonly TextBlock dimensions = new TextBlock { Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(8, 4, 8, 4) };
        readonly Border badge;
        readonly TextBox text = new TextBox { MinWidth = 160, MaxWidth = 480, FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = 21, Padding = new Thickness(4), Visibility = Visibility.Collapsed };
        readonly Stack<List<CaptureMark>> past = new Stack<List<CaptureMark>>();
        readonly Stack<List<CaptureMark>> future = new Stack<List<CaptureMark>>();
        readonly List<Rect> windows;
        readonly double scale;
        string tool = "选择";
        Color color = Color.FromRgb(232, 69, 69);
        double thickness = 3;
        Point start, textOrigin;
        Rect original;
        Rect hovered = Rect.Empty;
        int edges;
        bool selecting, moving, drawing, finished;
        CaptureMark editing, textHold;
        Point textGrab, textStart;
        bool textDrag;
        internal Rect Selection { get { return Surface.Selection; } }

        internal CaptureWindow(Forms.Screen screen, BitmapSource picture = null)
        {
            scale = WindowsNative.MonitorScale(screen);
            Title = "区域截图 · 图绳";
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            Topmost = true; Background = Brushes.Black; Cursor = Cursors.Cross;
            Width = screen.Bounds.Width / scale; Height = screen.Bounds.Height / scale;
            Surface.Picture = picture ?? ReadScreen(screen); Surface.Scale = scale;
            windows = CaptureWindows.Snapshot(screen);
            RenderOptions.SetBitmapScalingMode(Surface, BitmapScalingMode.NearestNeighbor);
            var root = new Grid(); root.Children.Add(Surface); root.Children.Add(controls); Content = root;
            var rows = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = Math.Max(200, Width - 16) };
            var drawingTools = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string name in new[] { "选择", "矩形", "圆形", "箭头", "画笔", "文字", "马赛克" })
            {
                string current = name;
                var button = AddButton(name, delegate { CommitText(); tool = current; Surface.Selected = null; Cursor = Cursors.Cross; UpdateTools(); });
                drawingTools.Children.Add(button);
            }
            rows.Children.Add(drawingTools);
            var options = new StackPanel { Orientation = Orientation.Horizontal };
            options.Children.Add(Divider());
            var swatches = new List<Border>();
            string[] colorNames = { "红色", "蓝色", "绿色", "黄色", "白色", "黑色" };
            Color[] colors = { Color.FromRgb(232, 69, 69), Colors.DodgerBlue, Colors.ForestGreen, Colors.Gold, Colors.White, Colors.Black };
            for (int i = 0; i < colors.Length; i++)
            {
                Color current = colors[i];
                var ring = new Border { Width = 17, Height = 17, CornerRadius = new CornerRadius(9), BorderBrush = LightTheme.Brush("#2463AE"), BorderThickness = new Thickness(i == 0 ? 1.5 : 0),
                    Child = new Ellipse { Width = 11, Height = 11, Fill = new SolidColorBrush(current), Stroke = LightTheme.Brush("#C8CFD8"), StrokeThickness = 0.6 } };
                swatches.Add(ring);
                var swatch = LightTheme.Button("", delegate { color = current; text.Foreground = new SolidColorBrush(color); foreach (var item in swatches) item.BorderThickness = new Thickness(item == ring ? 1.5 : 0); }, "quiet");
                swatch.Content = ring; swatch.Width = 21; swatch.MinWidth = 0; swatch.Height = 32; swatch.Padding = new Thickness(0); swatch.Focusable = false;
                swatch.ToolTip = colorNames[i]; AutomationProperties.SetName(swatch, colorNames[i]); options.Children.Add(swatch);
            }
            var widths = new List<Button>();
            double[] sizes = { 2, 3, 5 }; string[] sizeNames = { "细线", "中线", "粗线" };
            for (int i = 0; i < sizes.Length; i++)
            {
                double current = sizes[i];
                Button button = null;
                button = LightTheme.Button("", delegate { thickness = current; foreach (var item in widths) item.Tag = item == button ? "primary" : "quiet"; }, i == 1 ? "primary" : "quiet");
                button.Width = 21; button.MinWidth = 0; button.Height = 32; button.Padding = new Thickness(0); button.Focusable = false;
                var dot = new Ellipse { Width = sizes[i] + 3, Height = sizes[i] + 3 };
                dot.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = button }); button.Content = dot;
                button.ToolTip = sizeNames[i]; AutomationProperties.SetName(button, sizeNames[i]); widths.Add(button); options.Children.Add(button);
            }
            rows.Children.Add(options);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Divider());
            actions.Children.Add(AddButton("撤销", Undo)); actions.Children.Add(AddButton("重做", Redo));
            actions.Children.Add(AddButton("另存", SaveAs)); actions.Children.Add(AddButton("取消", Close));
            var done = AddButton("完成", Finish); done.Tag = "primary"; actions.Children.Add(done);
            rows.Children.Add(actions);
            toolbar = new Border { Child = rows, Background = Brushes.White, CornerRadius = new CornerRadius(9), Padding = new Thickness(5), Visibility = Visibility.Collapsed,
                BorderBrush = LightTheme.Brush("#DCE2EA"), BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Color.FromRgb(25, 36, 50), BlurRadius = 16, ShadowDepth = 3, Opacity = 0.22 } };
            controls.Children.Add(toolbar);
            // 工具栏带投影，缓存成位图后拖动选区时不用每帧重算高斯模糊。
            toolbar.CacheMode = new BitmapCache { RenderAtScale = scale };
            badge = new Border { Child = dimensions, Background = LightTheme.Brush("#DD20242C"), CornerRadius = new CornerRadius(4), IsHitTestVisible = false };
            controls.Children.Add(badge); controls.Children.Add(text);
            dimensions.Text = "点击窗口或拖拽选区 · Esc 取消"; Canvas.SetLeft(badge, 20); Canvas.SetTop(badge, 20);
            Surface.MouseLeftButtonDown += Down; Surface.MouseMove += Move; Surface.MouseLeftButtonUp += Up;
            MouseRightButtonUp += delegate { Close(); };
            text.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { CommitText(); e.Handled = true; } };
            PreviewKeyDown += Keys;
            SourceInitialized += delegate
            {
                WindowsNative.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Width, screen.Bounds.Height, 0);
            };
            Loaded += delegate
            {
                Activate(); WindowsNative.ActivateEditor(new WindowInteropHelper(this).Handle); Focus(); UpdateTools();
                var cursor = WindowsNative.Cursor(); HoverAt(new Point(cursor.X - screen.Bounds.Left, cursor.Y - screen.Bounds.Top));
            };
            Closed += delegate { Surface.Picture = null; Surface.Marks.Clear(); Surface.Pending = null; Surface.Selected = null; editing = null; past.Clear(); future.Clear(); completion.TrySetResult(null); };
        }

        Button AddButton(string name, Action action)
        {
            var icons = new Dictionary<string, string> {
                { "选择", "M4,2 L4,19 L8,15 L11,21 L14,20 L11,14 L17,14 Z" },
                { "矩形", "M4,5 H20 V19 H4 Z" }, { "圆形", "M12,4 A8,8 0 1 0 12,20 A8,8 0 1 0 12,4" },
                { "箭头", "M4,20 L19,5 M12,5 H19 V12" }, { "画笔", "M5,19 L7,15 L17,5 Q19,3 20,5 Q21,6 19,8 L9,18 Z M5,19 L4,21 L8,20" },
                { "文字", "M4,5 H20 M12,5 V20 M9,20 H15" }, { "马赛克", "M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z" },
                { "撤销", "M9,8 L5,12 L9,16 M5,12 H15 Q20,12 20,17" }, { "重做", "M15,8 L19,12 L15,16 M19,12 H9 Q4,12 4,17" },
                { "另存", "M12,3 V15 M8,11 L12,15 L16,11 M4,16 V20 H20 V16" },
                { "取消", "M6,6 L18,18 M18,6 L6,18" }, { "完成", "M4,12 L9,17 L20,6" }
            };
            var button = LightTheme.Button("", action, "quiet"); button.MinWidth = 0; button.Width = 32; button.Height = 32; button.Padding = new Thickness(0);
            button.Margin = new Thickness(1); button.Focusable = false; button.ToolTip = name;
            var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(icons[name]), StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            path.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            button.Content = new Viewbox { Width = 17, Height = 17, Child = path };
            AutomationProperties.SetName(button, name); Tools.Add(name, button); return button;
        }

        static Border Divider() { return new Border { Width = 1, Height = 20, Background = LightTheme.Brush("#E4E9EF"), Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center }; }

        internal Task<BitmapSource> PickAsync() { Show(); return completion.Task; }

        internal static BitmapSource ReadScreen(Forms.Screen display)
        {
            var bounds = display.Bounds;
            using (var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
                var bits = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bounds.Width, bounds.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    byte[] pixels = new byte[bits.Stride * bounds.Height]; Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length);
                    for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
                    var image = BitmapSource.Create(bounds.Width, bounds.Height, 96, 96, PixelFormats.Bgra32, null, pixels, bits.Stride); image.Freeze(); return image;
                }
                finally { bitmap.UnlockBits(bits); }
            }
        }

        Point Pixel(MouseEventArgs e)
        {
            var point = e.GetPosition(Surface);
            return new Point(Math.Max(0, Math.Min(Surface.Picture.PixelWidth, Math.Round(point.X * scale))), Math.Max(0, Math.Min(Surface.Picture.PixelHeight, Math.Round(point.Y * scale))));
        }

        void Down(object sender, MouseButtonEventArgs e)
        {
            CommitText(); start = Pixel(e); original = Selection;
            hovered = original.IsEmpty || !original.Contains(start) ? CaptureWindows.At(windows, start) : Rect.Empty;
            if (tool == "文字" && !Selection.IsEmpty && Selection.Contains(start))
            {
                var hit = Surface.TextAt(start);
                if (hit != null)
                {
                    // 按住已有的文字：先当拖动处理，松开时没移动就进入编辑。
                    Surface.Selected = hit; textHold = hit; textGrab = start; textStart = hit.Start; textDrag = false;
                    Surface.InvalidateVisual(); Surface.CaptureMouse(); e.Handled = true; return;
                }
                Surface.Selected = null; editing = null;
                textOrigin = start; Canvas.SetLeft(text, start.X / scale); Canvas.SetTop(text, start.Y / scale);
                text.FontSize = CaptureSurface.TextSize(thickness * scale) / scale;
                text.Text = ""; text.CaretIndex = 0; text.Foreground = new SolidColorBrush(color);
                text.Visibility = Visibility.Visible; text.Focus(); Surface.InvalidateVisual(); return;
            }
            if (tool != "文字") Surface.Selected = null;
            if (tool == "选择" || Selection.IsEmpty)
            {
                double grip = 8 * scale;
                edges = Selection.IsEmpty ? 0 : (Math.Abs(start.X - Selection.Left) < grip ? 1 : Math.Abs(start.X - Selection.Right) < grip ? 2 : 0)
                    | (Math.Abs(start.Y - Selection.Top) < grip ? 4 : Math.Abs(start.Y - Selection.Bottom) < grip ? 8 : 0);
                if (!Selection.IsEmpty) { var grips = Selection; grips.Inflate(grip, grip); if (!grips.Contains(start)) edges = 0; }
                moving = !Selection.IsEmpty && edges == 0 && Selection.Contains(start);
                selecting = true; toolbar.Visibility = Visibility.Collapsed;
                if (!moving && edges == 0) Surface.Selection = new Rect(start, start);
            }
            else if (Selection.Contains(start))
            {
                drawing = true;
                Surface.Pending = new CaptureMark { Tool = tool, Start = start, End = start, Color = color, Size = thickness * scale };
                Surface.Pending.Points.Add(start);
            }
            Surface.CaptureMouse(); e.Handled = true;
        }

        void Move(object sender, MouseEventArgs e)
        {
            var point = Pixel(e);
            if (textHold != null)
            {
                var offset = point - textGrab;
                if (!textDrag && offset.Length > 3 * scale) { textDrag = true; Snapshot(); }
                if (textDrag)
                {
                    var bounds = CaptureSurface.TextBounds(textHold);
                    double left = Selection.Left, top = Selection.Top;
                    textHold.Start = new Point(
                        Math.Max(left, Math.Min(Math.Max(left, Selection.Right - bounds.Width), textStart.X + offset.X)),
                        Math.Max(top, Math.Min(Math.Max(top, Selection.Bottom - bounds.Height), textStart.Y + offset.Y)));
                    Surface.InvalidateVisual();
                }
                return;
            }
            if (!selecting && !drawing) { if (Selection.IsEmpty) HoverAt(point); else UpdateCursor(point); return; }
            if (selecting)
            {
                var bounds = new Rect(0, 0, Surface.Picture.PixelWidth, Surface.Picture.PixelHeight);
                if (moving)
                    Surface.Selection = new Rect(Math.Max(0, Math.Min(bounds.Width - original.Width, original.X + point.X - start.X)),
                        Math.Max(0, Math.Min(bounds.Height - original.Height, original.Y + point.Y - start.Y)), original.Width, original.Height);
                else if (edges != 0)
                    Surface.Selection = CaptureSurface.Region(new Point((edges & 1) != 0 ? point.X : original.Left, (edges & 4) != 0 ? point.Y : original.Top),
                        new Point((edges & 2) != 0 ? point.X : original.Right, (edges & 8) != 0 ? point.Y : original.Bottom), bounds);
                else Surface.Selection = CaptureSurface.Region(start, point, bounds);
            }
            if (drawing)
            {
                Surface.Pending.End = new Point(Math.Max(Selection.Left, Math.Min(Selection.Right, point.X)), Math.Max(Selection.Top, Math.Min(Selection.Bottom, point.Y)));
                Surface.Pending.Points.Add(Surface.Pending.End);
            }
            UpdateSelection(false);
        }

        void Up(object sender, MouseButtonEventArgs e)
        {
            if (textHold != null)
            {
                var hold = textHold; bool dragged = textDrag;
                textHold = null; textDrag = false;
                Surface.ReleaseMouseCapture(); Surface.Hover = Rect.Empty;
                if (!dragged) BeginEdit(hold, start);
                UpdateSelection(true); return;
            }
            if (!selecting && !drawing) return;
            Move(sender, e); selecting = moving = drawing = false; Surface.ReleaseMouseCapture();
            if (Surface.Pending != null) { Snapshot(); Surface.Marks.Add(Surface.Pending); Surface.Pending = null; }
            if (Selection.Width < 4 || Selection.Height < 4) Surface.Selection = hovered;
            Surface.Hover = Rect.Empty;
            UpdateSelection(true);
        }

        internal void HoverAt(Point point)
        {
            Rect candidate = CaptureWindows.At(windows, point);
            if (candidate == Surface.Hover) return;
            Surface.Hover = candidate; Surface.InvalidateVisual();
        }

        internal void Select(Rect region)
        {
            Surface.Hover = Rect.Empty;
            Surface.Selection = CaptureSurface.Region(region.TopLeft, region.BottomRight, new Rect(0, 0, Surface.Picture.PixelWidth, Surface.Picture.PixelHeight));
            UpdateSelection(true);
        }

        void UpdateSelection(bool show)
        {
            Surface.InvalidateVisual(); UpdateTools();
            if (Selection.IsEmpty) { toolbar.Visibility = Visibility.Collapsed; return; }
            dimensions.Text = (int)Selection.Width + " × " + (int)Selection.Height;
            Canvas.SetLeft(badge, Math.Max(6, Selection.Left / scale)); Canvas.SetTop(badge, Math.Max(6, Selection.Top / scale - 30));
            if (!show) return;
            toolbar.Visibility = Visibility.Visible;
            toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double width = toolbar.DesiredSize.Width, height = toolbar.DesiredSize.Height;
            Canvas.SetLeft(toolbar, Math.Max(4, Math.Min(Width - width - 4, Selection.Right / scale - width)));
            double top = Selection.Bottom / scale + 10;
            if (top + height > Height - 4) top = Math.Max(4, Selection.Top / scale - height - 10);
            Canvas.SetTop(toolbar, top);
        }

        static readonly string[] DrawingTools = { "选择", "矩形", "圆形", "箭头", "画笔", "文字", "马赛克" };
        string paintedTool;
        int paintedPast = -1, paintedFuture = -1;

        void UpdateTools()
        {
            // 拖动选区时每次都会调到这里，状态没变就别再动按钮，省掉一串布局和模板刷新。
            if (paintedTool == tool && paintedPast == past.Count && paintedFuture == future.Count) return;
            paintedTool = tool; paintedPast = past.Count; paintedFuture = future.Count;
            foreach (var name in DrawingTools)
            {
                Button item;
                if (Tools.TryGetValue(name, out item)) item.Tag = name == tool ? "primary" : "quiet";
            }
            Tools["撤销"].IsEnabled = past.Count > 0; Tools["重做"].IsEnabled = future.Count > 0;
        }

        void CommitText()
        {
            if (text.Visibility != Visibility.Visible) return;
            string value = text.Text;
            Snapshot();
            if (editing != null)
            {
                var mark = editing; editing = null;
                if (string.IsNullOrWhiteSpace(value)) { Surface.Marks.Remove(mark); Surface.Selected = null; }
                else { mark.Text = value; mark.Start = textOrigin; mark.Color = color; mark.Size = thickness * scale; Surface.Selected = mark; }
            }
            else if (!string.IsNullOrWhiteSpace(value))
            {
                var mark = new CaptureMark { Tool = "文字", Text = value, Start = textOrigin, End = textOrigin, Color = color, Size = thickness * scale };
                Surface.Marks.Add(mark); Surface.Selected = mark;
            }
            text.Clear(); text.Visibility = Visibility.Collapsed; Surface.InvalidateVisual(); UpdateTools();
        }

        void BeginEdit(CaptureMark mark, Point point)
        {
            editing = mark; textOrigin = mark.Start; color = mark.Color;
            text.FontSize = CaptureSurface.TextSize(mark) / scale;
            text.Text = mark.Text ?? ""; text.Foreground = new SolidColorBrush(mark.Color);
            Canvas.SetLeft(text, mark.Start.X / scale); Canvas.SetTop(text, mark.Start.Y / scale);
            text.Visibility = Visibility.Visible; text.Focus();
            text.CaretIndex = CaretAt(mark, point); text.SelectionLength = 0;
            Surface.InvalidateVisual();
        }

        static int CaretAt(CaptureMark mark, Point point)
        {
            string value = mark.Text ?? ""; double limit = point.X - mark.Start.X; int index = 0;
            for (int i = 1; i <= value.Length; i++)
            {
                if (CaptureSurface.Format(value.Substring(0, i), CaptureSurface.TextSize(mark), Brushes.Black).Width > limit) break;
                index = i;
            }
            return index;
        }

        void UpdateCursor(Point point)
        {
            Cursor wanted = tool != "文字" ? Cursors.Cross : Surface.TextAt(point) != null ? Cursors.SizeAll : Cursors.IBeam;
            if (Cursor != wanted) Cursor = wanted;
        }

        internal void Undo()
        {
            CommitText();
            if (past.Count == 0) { UpdateSelection(true); return; }
            future.Push(MarksCopy(Surface.Marks));
            Restore(past.Pop()); UpdateSelection(true);
        }

        internal void Redo()
        {
            if (future.Count == 0) { UpdateSelection(true); return; }
            past.Push(MarksCopy(Surface.Marks));
            Restore(future.Pop()); UpdateSelection(true);
        }

        void Snapshot()
        {
            past.Push(MarksCopy(Surface.Marks));
            future.Clear();
        }

        void Restore(List<CaptureMark> marks)
        {
            Surface.Marks.Clear(); Surface.Marks.AddRange(marks);
            if (Surface.Selected != null && !Surface.Marks.Contains(Surface.Selected)) Surface.Selected = null;
        }

        static List<CaptureMark> MarksCopy(List<CaptureMark> marks)
        {
            var copy = new List<CaptureMark>(marks.Count);
            foreach (var mark in marks)
            {
                var item = new CaptureMark { Tool = mark.Tool, Text = mark.Text, Start = mark.Start, End = mark.End, Color = mark.Color, Size = mark.Size };
                item.Points.AddRange(mark.Points); copy.Add(item);
            }
            return copy;
        }

        void SaveAs()
        {
            CommitText();
            var picker = new SaveFileDialog { Title = "保存截图", Filter = "PNG 图片|*.png", FileName = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png", AddExtension = true, DefaultExt = ".png" };
            if (picker.ShowDialog(this) != true) return;
            try { ImageEditFiles.Save(picker.FileName, ImageContent.EncodeClipboard(Surface.Export())); }
            catch (Exception error) { MessageBox.Show(this, "无法保存截图：" + error.Message, "图绳", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        void Finish()
        {
            if (finished || Selection.IsEmpty) return;
            CommitText(); var result = Surface.Export(); finished = true; completion.TrySetResult(result); Close();
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            else if (!text.IsKeyboardFocused && e.Key == Key.Enter) { e.Handled = true; Finish(); }
            else if (!text.IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z) { e.Handled = true; Undo(); }
            else if (!text.IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y) { e.Handled = true; Redo(); }
            else if (!text.IsKeyboardFocused && (e.Key == Key.Delete || e.Key == Key.Back) && Surface.Selected != null)
            {
                // 选中文字后按 Delete/Backspace 直接删掉。
                e.Handled = true; Snapshot(); Surface.Marks.Remove(Surface.Selected); Surface.Selected = null; UpdateSelection(true);
            }
        }
    }
}
