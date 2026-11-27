using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace easiautologin.Services;

/// <summary>
/// 封装查找窗口、切前台、鼠标点击和剪贴板粘贴等 Windows 操作。
/// </summary>
public static class WindowAutomation
{
    private const uint SwRestore = 9;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;
    private const byte VkControl = 0x11;
    private const byte VkV = 0x56;
    private const byte VkA = 0x41;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint CfUnicodeText = 13;
    private const uint GMemMoveable = 0x0002;

    /// <summary>
    /// 查找标题包含指定关键字的可见窗口。
    /// </summary>
    public static IntPtr FindWindow(string titleKeyword)
    {
        var result = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
            {
                return true;
            }

            var length = GetWindowTextLength(hwnd);
            if (length <= 0)
            {
                return true;
            }

            var builder = new StringBuilder(length + 1);
            GetWindowText(hwnd, builder, builder.Capacity);
            if (!builder.ToString().Contains(titleKeyword, StringComparison.Ordinal))
            {
                return true;
            }

            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    /// <summary>
    /// 在指定时间内反复查找窗口。
    /// </summary>
    public static IntPtr WaitForWindow(string titleKeyword, TimeSpan timeout)
    {
        var deadline = DateTime.Now + timeout;
        while (DateTime.Now < deadline)
        {
            var hwnd = FindWindow(titleKeyword);
            if (hwnd != IntPtr.Zero)
            {
                return hwnd;
            }

            Thread.Sleep(500);
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// 尝试按顺序启动列表中的第一个存在的程序。
    /// </summary>
    /// <returns>成功启动时返回启动的程序路径，否则返回 null。</returns>
    public static string? TryStartApp(IReadOnlyList<string> paths)
    {
        foreach (var path in paths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path)
                {
                    UseShellExecute = true
                });
                return path;
            }
            catch
            {
                // 尝试下一个路径。
            }
        }

        return null;
    }

    /// <summary>
    /// 判断窗口所属进程的启动时间是否在指定秒数内。
    /// </summary>
    public static bool IsProcessStarting(IntPtr hwnd, double waitSeconds)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var processId);
            if (processId == 0)
            {
                return false;
            }

            using var process = Process.GetProcessById((int)processId);
            return DateTime.Now - process.StartTime < TimeSpan.FromSeconds(waitSeconds);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 将窗口切换到前台。
    /// </summary>
    public static bool EnsureForeground(IntPtr hwnd)
    {
        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SwRestore);
        }

        if (GetForegroundWindow() == hwnd)
        {
            return true;
        }

        var foregroundWindow = GetForegroundWindow();
        var foregroundThread = foregroundWindow == IntPtr.Zero
            ? 0
            : GetWindowThreadProcessId(foregroundWindow, out _);
        var targetThread = GetWindowThreadProcessId(hwnd, out _);
        var attached = false;

        // 调用方不在前台时，SetForegroundWindow 可能被系统拒绝。
        // 临时附加到前台线程可以绕过这个限制。
        if (foregroundThread != 0 && foregroundThread != targetThread)
        {
            attached = AttachThreadInput(foregroundThread, targetThread, true);
        }

        try
        {
            SetForegroundWindow(hwnd);
            BringWindowToTop(hwnd);
            SetActiveWindow(hwnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(foregroundThread, targetThread, false);
            }
        }

        Thread.Sleep(300);
        return GetForegroundWindow() == hwnd;
    }

    /// <summary>
    /// 判断窗口当前是否位于前台。
    /// </summary>
    public static bool IsForegroundWindow(IntPtr hwnd)
    {
        return hwnd != IntPtr.Zero && GetForegroundWindow() == hwnd;
    }

    /// <summary>
    /// 按相对于窗口的 UV 坐标点击。
    /// </summary>
    public static void Click(IntPtr hwnd, double uvX, double uvY)
    {
        if (!GetWindowRect(hwnd, out var rect))
        {
            return;
        }

        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var x = rect.Left + (int)(uvX * width);
        var y = rect.Top + (int)(uvY * height);

        SetCursorPos(x, y);
        mouse_event(MouseEventLeftDown, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(100);
        mouse_event(MouseEventLeftUp, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(200);
    }

    /// <summary>
    /// 模拟按下 Ctrl+A 全选当前输入框内容。
    /// </summary>
    public static void SelectAll()
    {
        keybd_event(VkControl, 0, 0, UIntPtr.Zero);
        keybd_event(VkA, 0, 0, UIntPtr.Zero);
        Thread.Sleep(50);
        keybd_event(VkA, 0, KeyEventKeyUp, UIntPtr.Zero);
        keybd_event(VkControl, 0, KeyEventKeyUp, UIntPtr.Zero);
        Thread.Sleep(100);
    }

    /// <summary>
    /// 将文本写入剪贴板并模拟按下 Ctrl+V。
    /// </summary>
    public static bool PasteText(string text)
    {
        if (!SetClipboardText(text))
        {
            return false;
        }

        Thread.Sleep(100);
        keybd_event(VkControl, 0, 0, UIntPtr.Zero);
        keybd_event(VkV, 0, 0, UIntPtr.Zero);
        Thread.Sleep(100);
        keybd_event(VkV, 0, KeyEventKeyUp, UIntPtr.Zero);
        keybd_event(VkControl, 0, KeyEventKeyUp, UIntPtr.Zero);
        Thread.Sleep(200);
        return true;
    }

    private static bool SetClipboardText(string text)
    {
        for (var i = 0; i < 10; i++)
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                Thread.Sleep(50);
                continue;
            }

            try
            {
                EmptyClipboard();
                var bytes = (text.Length + 1) * sizeof(char);
                var hMem = GlobalAlloc(GMemMoveable, (UIntPtr)bytes);
                if (hMem == IntPtr.Zero)
                {
                    return false;
                }

                var target = GlobalLock(hMem);
                if (target == IntPtr.Zero)
                {
                    GlobalFree(hMem);
                    return false;
                }

                try
                {
                    var buffer = Encoding.Unicode.GetBytes(text + '\0');
                    Marshal.Copy(buffer, 0, target, buffer.Length);
                }
                finally
                {
                    GlobalUnlock(hMem);
                }

                if (SetClipboardData(CfUnicodeText, hMem) == IntPtr.Zero)
                {
                    GlobalFree(hMem);
                    return false;
                }

                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, uint nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetActiveWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}
