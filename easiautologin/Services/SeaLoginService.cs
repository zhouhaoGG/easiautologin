using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace easiautologin.Services;

/// <summary>
/// 希沃白板自动登录的结果。
/// </summary>
/// <param name="Success">是否成功执行了登录操作。</param>
/// <param name="Message">结果说明，用于在界面上显示。</param>
public sealed record SeaLoginResult(bool Success, string Message);

/// <summary>
/// 通过窗口点击和模拟粘贴自动登录希沃白板。
/// </summary>
public class SeaLoginService
{
    private const string WindowTitleKeyword = "希沃白板";

    private static readonly string[] InstallPaths =
    [
        @"D:\Program Files (x86)\Seewo\EasiNote5\swenlauncher\swenlauncher.exe",
        @"C:\Program Files (x86)\Seewo\EasiNote5\swenlauncher\swenlauncher.exe"
    ];

    private readonly SettingsService _settingsService;
    private readonly ILogger<SeaLoginService> _logger;
    private readonly SemaphoreSlim _loginGate = new(1, 1);

    public SeaLoginService(SettingsService settingsService, ILogger<SeaLoginService> logger)
    {
        _settingsService = settingsService;
        _logger = logger;
    }

    /// <summary>
    /// 使用指定账号登录希沃白板。如果程序尚未运行，会先尝试启动它。
    /// </summary>
    public async Task<SeaLoginResult> LoginAsync(string phone, string password)
    {
        if (!_loginGate.Wait(0))
        {
            return new SeaLoginResult(false, "正在登录希沃白板，请稍候。");
        }

        try
        {
            if (string.IsNullOrWhiteSpace(phone))
            {
                return new SeaLoginResult(false, "请先填写希沃白板的电话号码。");
            }

            if (string.IsNullOrEmpty(password))
            {
                return new SeaLoginResult(false, "请先填写希沃白板的密码。");
            }

            var startupWaitSeconds = _settingsService.Settings.SeaStartupWaitSeconds;
            return await Task.Run(() => LoginCore(phone, password, startupWaitSeconds));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "登录希沃白板时发生错误");
            return new SeaLoginResult(false, $"登录希沃白板时发生错误：{ex.Message}");
        }
        finally
        {
            _loginGate.Release();
        }
    }

    private SeaLoginResult LoginCore(string phone, string password, double startupWaitSeconds)
    {
        var hwnd = WindowAutomation.FindWindow(WindowTitleKeyword);
        var startedByUs = false;
        var seaRunning = IsSeaProcessRunning();

        // 希沃白板在后台（或只剩后台进程）时，重启它可以清除上节课登录的账号残留。
        if (seaRunning && !WindowAutomation.IsForegroundWindow(hwnd))
        {
            _logger.LogInformation("希沃白板在后台运行，正在重启以清除残留账号");
            if (!KillSeaProcesses())
            {
                return new SeaLoginResult(false, "无法关闭后台运行的希沃白板，已取消登录操作。");
            }

            hwnd = IntPtr.Zero;
        }

        if (hwnd == IntPtr.Zero)
        {
            _logger.LogInformation("未找到希沃白板窗口，尝试启动程序");

            // 关闭自动登录，避免希沃白板直接用上一个账号进入主界面。
            if (!TryDisableAutoLogin(out var autoLoginError))
            {
                return new SeaLoginResult(false, autoLoginError!);
            }

            var startedPath = WindowAutomation.TryStartApp(InstallPaths);
            if (startedPath == null)
            {
                return new SeaLoginResult(false, "未找到希沃白板的安装路径，请先手动安装或启动希沃白板。");
            }

            _logger.LogInformation("已启动希沃白板：{Path}", startedPath);
            hwnd = WindowAutomation.WaitForWindow(WindowTitleKeyword, TimeSpan.FromSeconds(30));
            startedByUs = hwnd != IntPtr.Zero;
        }

        if (hwnd == IntPtr.Zero)
        {
            return new SeaLoginResult(false, "启动后未检测到希沃白板窗口。");
        }

        hwnd = WaitForStartupPage(hwnd, startupWaitSeconds, startedByUs);
        if (hwnd == IntPtr.Zero)
        {
            return new SeaLoginResult(false, "等待启动后未检测到希沃白板窗口。");
        }

        if (!WindowAutomation.EnsureForeground(hwnd))
        {
            return new SeaLoginResult(false, "无法将希沃白板窗口切换到前台，已取消登录操作。");
        }

        Thread.Sleep(500);

        // 以下坐标与原有 Python 脚本保持一致（相对于窗口的 UV 坐标）。
        WindowAutomation.Click(hwnd, 0.678595, 0.202503);
        WindowAutomation.Click(hwnd, 0.803844, 0.316268);
        WindowAutomation.Click(hwnd, 0.631544, 0.313993);
        // 先全选，防止输入框里已经自动填充了上一个账号。
        WindowAutomation.SelectAll();
        if (!WindowAutomation.PasteText(phone))
        {
            return new SeaLoginResult(false, "无法写入剪贴板，登录操作已取消。");
        }

        WindowAutomation.Click(hwnd, 0.632207, 0.417520);
        if (!WindowAutomation.PasteText(password))
        {
            return new SeaLoginResult(false, "无法写入剪贴板，登录操作已取消。");
        }

        WindowAutomation.Click(hwnd, 0.616302, 0.806598);
        WindowAutomation.Click(hwnd, 0.742213, 0.521047);

        return new SeaLoginResult(true, "已执行希沃白板登录操作。");
    }

    private bool TryDisableAutoLogin(out string? error)
    {
        var configPath = EasiNoteConfig.ConfigPath;

        if (!File.Exists(configPath))
        {
            _logger.LogInformation("未找到希沃白板配置文件 {Path}，跳过关闭自动登录", configPath);
            error = null;
            return true;
        }

        try
        {
            var bytes = File.ReadAllBytes(configPath);
            var hasBom = bytes.Length >= 3 &&
                         bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            var text = File.ReadAllText(configPath, Encoding.UTF8);
            var updated = Regex.Replace(
                text,
                @"Account\.CanTryAutoLogin(\r?\n)True(\r?\n)",
                "Account.CanTryAutoLogin${1}False${2}");

            if (updated != text)
            {
                File.WriteAllText(configPath, updated, new UTF8Encoding(hasBom));
                _logger.LogInformation("已关闭希沃白板的自动登录，避免沿用上一个账号");
            }
            else
            {
                _logger.LogInformation("希沃白板自动登录已处于关闭状态或未找到对应配置");
            }

            error = null;
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "修改希沃白板配置文件失败：{Path}", configPath);
            error = $"无法修改希沃白板登录配置，已取消登录操作：{ex.Message}";
            return false;
        }
    }

    private bool KillSeaProcesses()
    {
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (!process.ProcessName.StartsWith("EasiNote", StringComparison.OrdinalIgnoreCase) &&
                    !process.ProcessName.Equals("swenlauncher", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                _logger.LogInformation("终止希沃白板进程 {Name} ({Id})", process.ProcessName, process.Id);
                process.Kill(true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "终止希沃白板进程 {Name} 失败", process.ProcessName);
            }
            finally
            {
                process.Dispose();
            }
        }

        var deadline = DateTime.Now.AddSeconds(10);
        while (DateTime.Now < deadline && IsSeaProcessRunning())
        {
            Thread.Sleep(200);
        }

        return !IsSeaProcessRunning();
    }

    private static bool IsSeaProcessRunning()
    {
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.ProcessName.StartsWith("EasiNote", StringComparison.OrdinalIgnoreCase) ||
                    process.ProcessName.Equals("swenlauncher", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                // 忽略无法读取的进程。
            }
            finally
            {
                process.Dispose();
            }
        }

        return false;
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
        _logger.LogInformation("等待希沃白板启动页结束：{Seconds} 秒", startupWaitSeconds);
        Thread.Sleep(TimeSpan.FromSeconds(startupWaitSeconds));

        var refreshedWindow = WindowAutomation.WaitForWindow(WindowTitleKeyword, TimeSpan.FromSeconds(30));
        return refreshedWindow != IntPtr.Zero ? refreshedWindow : hwnd;
    }
}
