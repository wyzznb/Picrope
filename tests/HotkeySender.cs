using System;
using System.Runtime.InteropServices;
using System.Threading;

// 模拟按键组合：默认 Ctrl+Alt+T（图绳显示/收起）；参数 "win+printscreen" 模拟 Win+PrtScn 截图。
internal static class HotkeySender
{
    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, int flags, int extra);
    const int KEYUP = 2;
    const byte VK_LWIN = 0x5B, VK_SNAPSHOT = 0x2C, VK_CTRL = 0x11, VK_ALT = 0x12, VK_T = 0x54;

    public static void Main(string[] args)
    {
        bool winPrint = args.Length > 0 && args[0] == "win+printscreen";
        if (!winPrint)
        {
            keybd_event(VK_CTRL, 0, 0, 0);
            keybd_event(VK_ALT, 0, 0, 0);
            keybd_event(VK_T, 0, 0, 0);
            keybd_event(VK_T, 0, KEYUP, 0);
            keybd_event(VK_ALT, 0, KEYUP, 0);
            keybd_event(VK_CTRL, 0, KEYUP, 0);
            return;
        }
        // Win+PrtScn：系统截全屏存入 图片\屏幕截图，图绳的文件夹监听会捕获它。
        keybd_event(VK_LWIN, 0, 0, 0);
        Thread.Sleep(60);
        keybd_event(VK_SNAPSHOT, 0, 0, 0);
        Thread.Sleep(60);
        keybd_event(VK_SNAPSHOT, 0, KEYUP, 0);
        Thread.Sleep(60);
        keybd_event(VK_LWIN, 0, KEYUP, 0);
    }
}
