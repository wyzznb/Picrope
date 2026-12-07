using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// 触发图绳显示/收起：向程序注册的内部消息窗口投递 ShowMessage，和托盘「显示图绳」走同一条路径。
internal static class ShelfToggle
{
    const int ShowMessage = 0x8001;
    static readonly IntPtr MessageParent = new IntPtr(-3);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr child, string className, string windowName);

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr window, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr window, StringBuilder text, int max);

    static IntPtr Find()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            IntPtr target = FindWindowEx(MessageParent, IntPtr.Zero, null, "ScreenLine.Windows.Messages");
            if (target != IntPtr.Zero) return target;
            Thread.Sleep(200);
        }
        return IntPtr.Zero;
    }

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length > 0 && args[0] == "list")
        {
            IntPtr child = IntPtr.Zero;
            int count = 0;
            while ((child = FindWindowEx(MessageParent, child, null, null)) != IntPtr.Zero)
            {
                var title = new StringBuilder(256); GetWindowText(child, title, 256);
                var cls = new StringBuilder(256); GetClassName(child, cls, 256);
                Console.WriteLine("hwnd=" + child + " title=[" + title + "] class=[" + cls + "]");
                count++;
            }
            Console.WriteLine("共 " + count + " 个消息窗口");
            return;
        }
        int times = args.Length > 0 ? int.Parse(args[0]) : 1;
        int gap = args.Length > 1 ? int.Parse(args[1]) : 2500;
        IntPtr target = Find();
        if (target == IntPtr.Zero) { Console.WriteLine("找不到图绳的消息窗口"); return; }
        for (int i = 0; i < times; i++)
        {
            PostMessage(target, ShowMessage, IntPtr.Zero, IntPtr.Zero);
            if (i + 1 < times) Thread.Sleep(gap);
        }
        Console.WriteLine("已投递 " + times + " 次");
    }
}
