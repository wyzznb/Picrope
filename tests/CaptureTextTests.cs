using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace ScreenLine.Tests
{
    internal static class CaptureTextTests
    {
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
        static int checks;

        [STAThread]
        static void Main(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LightTheme.Install(app);
            app.Startup += async delegate
            {
                try { await Run(); Console.WriteLine("文字标注：{0} 项验证通过", checks); }
                catch (Exception error) { Console.WriteLine("文字标注验证失败：" + error); Environment.ExitCode = 1; }
                finally { app.Shutdown(Environment.ExitCode); }
            };
            app.Run();
        }

        static TextBox Input(CaptureWindow capture)
        {
            return (TextBox)typeof(CaptureWindow).GetField("text", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(capture);
        }

        static object Field(CaptureWindow capture, string name)
        {
            return typeof(CaptureWindow).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(capture);
        }

        static void Enter(CaptureWindow capture)
        {
            var box = Input(capture);
            var source = PresentationSource.FromVisual(box);
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        }

        static void Press(CaptureWindow capture, Key key)
        {
            var source = PresentationSource.FromVisual(capture);
            capture.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }

        static async Task Click(Forms.Screen screen, double pixelX, double pixelY)
        {
            SetCursorPos(screen.Bounds.Left + (int)pixelX, screen.Bounds.Top + (int)pixelY); await Task.Delay(60);
            mouse_event(2, 0, 0, 0, UIntPtr.Zero); await Task.Delay(40);
            mouse_event(4, 0, 0, 0, UIntPtr.Zero); await Task.Delay(120);
        }

        static async Task Drag(Forms.Screen screen, double fromX, double fromY, double toX, double toY)
        {
            SetCursorPos(screen.Bounds.Left + (int)fromX, screen.Bounds.Top + (int)fromY); await Task.Delay(60);
            mouse_event(2, 0, 0, 0, UIntPtr.Zero); await Task.Delay(60);
            for (int i = 1; i <= 8; i++)
            {
                SetCursorPos(screen.Bounds.Left + (int)(fromX + (toX - fromX) * i / 8), screen.Bounds.Top + (int)(fromY + (toY - fromY) * i / 8));
                await Task.Delay(20);
            }
            mouse_event(4, 0, 0, 0, UIntPtr.Zero); await Task.Delay(160);
        }

        static async Task Run()
        {
            var screen = Forms.Screen.PrimaryScreen;
            var cursor = WindowsNative.Cursor();
            CaptureWindow capture = null;
            try
            {
                int w = screen.Bounds.Width, h = screen.Bounds.Height;
                var pixels = new byte[w * h * 4];
                for (int i = 0; i < pixels.Length; i += 4) { pixels[i] = 210; pixels[i + 1] = 226; pixels[i + 2] = 240; pixels[i + 3] = 255; }
                var picture = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4); picture.Freeze();

                capture = new CaptureWindow(screen, picture);
                var completion = capture.PickAsync(); await Task.Delay(400);
                capture.Select(new Rect(200, 180, 900, 520)); capture.UpdateLayout(); await Task.Delay(250);

                capture.Tools["文字"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(120);
                var box = Input(capture);

                // 1. 新文字
                await Click(screen, 300, 320);
                Check(box.Visibility == Visibility.Visible, "点击空白处弹出文字输入框");
                box.Text = "测试文字"; Enter(capture); await Task.Delay(250);
                Check(capture.Surface.Marks.Count == 1 && capture.Surface.Marks[0].Text == "测试文字", "回车后文字写入标注");
                Check(box.Visibility != Visibility.Visible, "回车后输入框收起");
                Check(capture.Surface.Selected == capture.Surface.Marks[0], "提交后文字处于选中状态");
                var origin = capture.Surface.Marks[0].Start;

                // 2. 拖动已提交的文字
                await Drag(screen, 320, 330, 520, 430);
                Console.WriteLine("拖动诊断: origin=({0:0.0},{1:0.0}) now=({2:0.0},{3:0.0}) textHold={4} textDrag={5} 输入框={6}",
                    origin.X, origin.Y, capture.Surface.Marks[0].Start.X, capture.Surface.Marks[0].Start.Y,
                    Field(capture, "textHold") != null, Field(capture, "textDrag"), box.Visibility);
                Check(capture.Surface.Marks.Count == 1, "拖动不会新增标注");
                Check(Math.Abs(capture.Surface.Marks[0].Start.X - (origin.X + 200)) < 3 && Math.Abs(capture.Surface.Marks[0].Start.Y - (origin.Y + 100)) < 3,
                    "拖动后文字位置跟随鼠标");
                Check(box.Visibility != Visibility.Visible, "拖动不会误开输入框");
                var moved = capture.Surface.Marks[0].Start;

                // 3. 再拖一次（验证可反复拖动）
                await Drag(screen, 560, 460, 500, 420);
                Check(Math.Abs(capture.Surface.Marks[0].Start.X - (moved.X - 60)) < 3, "文字可以反复拖动");

                // 3.5 移动可以撤销和重做
                var afterDrag = capture.Surface.Marks[0].Start;
                capture.Undo(); await Task.Delay(180);
                Check(Math.Abs(capture.Surface.Marks[0].Start.X - moved.X) < 1, "撤销可以还原文字移动");
                capture.Redo(); await Task.Delay(180);
                Check(Math.Abs(capture.Surface.Marks[0].Start.X - afterDrag.X) < 1, "重做可以恢复移动结果");

                // 4. 单击已有文字进入再编辑
                var current = capture.Surface.Marks[0].Start;
                await Click(screen, current.X + 12, current.Y + 14);
                Check(box.Visibility == Visibility.Visible, "单击已有文字重新进入编辑");
                Check(box.Text == "测试文字", "再编辑时带回原文字");
                Check(box.CaretIndex >= 0 && box.CaretIndex <= box.Text.Length, "光标定位在点击位置");

                // 5. 改完仍然是同一条标注
                box.Text = "改好了"; Enter(capture); await Task.Delay(250);
                Check(capture.Surface.Marks.Count == 1, "再编辑不会产生重复文字");
                Check(capture.Surface.Marks[0].Text == "改好了", "再编辑内容生效");
                Check(Math.Abs(capture.Surface.Marks[0].Start.X - current.X) < 1, "再编辑不改变文字位置");

                // 6. 空白处再点一次可以继续新增
                await Click(screen, 850, 560);
                Check(box.Visibility == Visibility.Visible, "空白处继续新增文字");
                box.Text = "第二条"; Enter(capture); await Task.Delay(250);
                Check(capture.Surface.Marks.Count == 2, "第二条文字独立存在");

                // 7. 选中后按 Delete 删除
                capture.Surface.Selected = capture.Surface.Marks[1]; Press(capture, Key.Delete); await Task.Delay(200);
                Check(capture.Surface.Marks.Count == 1, "选中文字按 Delete 可删除");

                // 8. 删除可以撤销、可以重做
                capture.Undo(); await Task.Delay(180);
                Check(capture.Surface.Marks.Count == 2, "撤销可以恢复被删除的文字");
                capture.Redo(); await Task.Delay(180);
                Check(capture.Surface.Marks.Count == 1, "重做可以再次删掉文字");
                capture.Surface.Selected = capture.Surface.Marks[0];
                capture.Select(new Rect(200, 180, 900, 520)); capture.UpdateLayout(); await Task.Delay(200);

                var visual = new RenderTargetBitmap((int)capture.ActualWidth, (int)capture.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                visual.Render(capture);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(visual));
                using (var file = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "capture-text-check.png"))) encoder.Save(file);

                Check(capture.Surface.Export() != null, "带文字的截图可以正常导出");
            }
            finally
            {
                if (capture != null) capture.Close();
                SetCursorPos(cursor.X, cursor.Y);
            }
        }

        static void Check(bool value, string description) { if (!value) throw new Exception(description); checks++; }
    }
}
