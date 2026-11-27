using System.IO;
using System.Text;

namespace easiautologin.Services;

/// <summary>
/// 读取希沃白板的本地配置文件 Configs.fkv。
/// </summary>
public static class EasiNoteConfig
{
    /// <summary>
    /// 希沃白板配置文件路径。
    /// </summary>
    public static string ConfigPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Seewo", "EasiNote5", "Data", "Configs.fkv");

    /// <summary>
    /// 读取当前已登录希沃白板账号的电话号码。未登录、没有该项或读取失败时返回 null。
    /// </summary>
    public static string? GetLoggedInPhone()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                return null;
            }

            var lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
            for (var i = 0; i < lines.Length - 1; i++)
            {
                if (!string.Equals(lines[i].Trim(), "Account.Phone", StringComparison.Ordinal))
                {
                    continue;
                }

                var value = lines[i + 1].Trim();
                return string.IsNullOrEmpty(value) || value == ">" ? null : value;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }
}
