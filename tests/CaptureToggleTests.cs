using System;
using System.IO;
using System.Windows;

namespace ScreenLine.Tests
{
    // 快捷键截图开关：状态持久化 + 热键注册/注销。
    internal static class CaptureToggleTests
    {
        static int checks;

        static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("验证失败：" + name);
            checks++;
            Console.WriteLine("  通过 " + name);
        }

        [STAThread]
        static void Main()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += delegate
            {
                try { Run(); Console.WriteLine("快捷键截图开关：{0} 项验证通过", checks); }
                catch (Exception error) { Console.WriteLine("开关验证失败：" + error.Message); Environment.ExitCode = 1; }
                finally { app.Shutdown(Environment.ExitCode); }
            };
            app.Run();
        }

        static void Run()
        {
            Check(new SavedState().CaptureShortcutEnabled, "快捷键截图默认开启");
            string root = Path.Combine(Path.GetTempPath(), "picrope-toggle-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                var store = new StateStore(root);
                store.State.CaptureShortcutEnabled = false;
                store.Save();
                Check(!new StateStore(root).State.CaptureShortcutEnabled, "关闭状态保存后重启仍保留");
                using (var events = new WindowsEvents())
                {
                    Check(events.RegisterCapture(6, 0x7B), "开启时注册组合键成功");
                    events.UnregisterCapture();
                    Check(!events.CaptureShortcutAvailable, "关闭开关后热键已注销");
                    events.UnregisterCapture();
                    Check(!events.CaptureShortcutAvailable, "重复关闭不报错");
                    Check(events.RegisterCapture(6, 0x7B), "重新打开开关可以再注册");
                }
            }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        }
    }
}
