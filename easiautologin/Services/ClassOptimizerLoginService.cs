using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace easiautologin.Services;

/// <summary>
/// 班级优化大师自动登录的结果。
/// </summary>
/// <param name="Success">是否成功执行了登录操作。</param>
/// <param name="Message">结果说明，用于在界面上显示。</param>
public sealed record ClassOptimizerLoginResult(bool Success, string Message);

/// <summary>
/// 通过窗口点击和模拟粘贴自动登录班级优化大师。
/// </summary>
public class ClassOptimizerLoginService
{
    private const string WindowTitleKeyword = "班级优化大师";

    private static readonly string[] InstallPaths =
    [
        @"D:\Program Files (x86)\Seewo\EasiCare\EasiCare\EasiCare.exe",
        @"C:\Program Files (x86)\Seewo\EasiCare\EasiCare\EasiCare.exe"
    ];

    private readonly SettingsService _settingsService;
    private readonly ILogger<ClassOptimizerLoginService> _logger;
    private readonly SemaphoreSlim _loginGate = new(1, 1);

    public ClassOptimizerLoginService(SettingsService settingsService, ILogger<ClassOptimizerLoginService> logger)
    {
        _settingsService = settingsService;
        _logger = logger;
    }

    /// <summary>
    /// 使用设置中的账号登录班级优化大师。如果程序尚未运行，会先尝试启动它。
    /// </summary>
    public async Task<ClassOptimizerLoginResult> LoginAsync()
    {
        if (!_loginGate.Wait(0))
        {
            return new ClassOptimizerLoginResult(false, "正在登录班级优化大师，请稍候。");
        }

        try
        {
            var settings = _settingsService.Settings.ClassOptimizer;
            if (string.IsNullOrWhiteSpace(settings.Phone))
            {
                return new ClassOptimizerLoginResult(false, "请先在设置中填写班级优化大师的电话号码。");
            }

            if (string.IsNullOrEmpty(settings.Password))
            {
                return new ClassOptimizerLoginResult(false, "请先在设置中填写班级优化大师的密码。");
            }

            var phone = settings.Phone;
            var password = settings.Password;
            var startupWaitSeconds = settings.StartupWaitSeconds;
            return await Task.Run(() => LoginCore(phone, password, startupWaitSeconds));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "登录班级优化大师时发生错误");
            return new ClassOptimizerLoginResult(false, $"登录班级优化大师时发生错误：{ex.Message}");
        }
        finally
        {
            _loginGate.Release();
        }
    }

    private ClassOptimizerLoginResult LoginCore(string phone, string password, double startupWaitSeconds)
    {
        var hwnd = WindowAutomation.FindWindow(WindowTitleKeyword);
        var startedByUs = false;
        if (hwnd == IntPtr.Zero)
        {
            _logger.LogInformation("未找到班级优化大师窗口，尝试启动程序");
            var startedPath = WindowAutomation.TryStartApp(InstallPaths);
            if (startedPath == null)
            {
                return new ClassOptimizerLoginResult(false, "未找到班级优化大师的安装路径，请先手动安装或启动班级优化大师。");
            }

            _logger.LogInformation("已启动班级优化大师：{Path}", startedPath);
            hwnd = WindowAutomation.WaitForWindow(WindowTitleKeyword, TimeSpan.FromSeconds(30));
            startedByUs = hwnd != IntPtr.Zero;
        }

        if (hwnd == IntPtr.Zero)
        {
            return new ClassOptimizerLoginResult(false, "启动后未检测到班级优化大师窗口。");
        }

        hwnd = WaitForStartupPage(hwnd, startupWaitSeconds, startedByUs);
        if (hwnd == IntPtr.Zero)
        {
            return new ClassOptimizerLoginResult(false, "等待启动后未检测到班级优化大师窗口。");
        }

        if (!WindowAutomation.EnsureForeground(hwnd))
        {
            return new ClassOptimizerLoginResult(false, "无法将班级优化大师窗口切换到前台，已取消登录操作。");
        }

        Thread.Sleep(500);

        // 以下坐标与原有 Python 脚本保持一致（相对于窗口的 UV 坐标）。
        WindowAutomation.Click(hwnd, 0.809249, 0.231293);
        WindowAutomation.Click(hwnd, 0.626846, 0.491740);
        if (!WindowAutomation.PasteText(phone))
        {
            return new ClassOptimizerLoginResult(false, "无法写入剪贴板，登录操作已取消。");
        }

        WindowAutomation.Click(hwnd, 0.626846, 0.574344);
        if (!WindowAutomation.PasteText(password))
        {
            return new ClassOptimizerLoginResult(false, "无法写入剪贴板，登录操作已取消。");
        }

        WindowAutomation.Click(hwnd, 0.569685, 0.820214);
        WindowAutomation.Click(hwnd, 0.719332, 0.691934);

        return new ClassOptimizerLoginResult(true, "已执行班级优化大师登录操作。");
    }

    private IntPtr WaitForStartupPage(IntPtr hwnd, double startupWaitSeconds, bool startedByUs)
    {
        if (startupWaitSeconds <= 0)
        {
            return hwnd;
        }

        var shouldWait = startedByUs || WindowAutomation.IsProcessStarting(hwnd, startupWaitSeconds);
        if (!shouldWait)
        {
            return hwnd;
        }

        // 窗口出现时可能还停留在启动页，等待指定的时间后再开始操作。
        _logger.LogInformation("等待班级优化大师启动页结束：{Seconds} 秒", startupWaitSeconds);
        Thread.Sleep(TimeSpan.FromSeconds(startupWaitSeconds));

        var refreshedWindow = WindowAutomation.WaitForWindow(WindowTitleKeyword, TimeSpan.FromSeconds(30));
        return refreshedWindow != IntPtr.Zero ? refreshedWindow : hwnd;
    }
}
