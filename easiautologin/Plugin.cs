using System.Diagnostics;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Shared;
using easiautologin.Services;
using easiautologin.Views.SettingsPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace easiautologin;

[PluginEntrance]
public class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        var settingsService = new SettingsService(PluginConfigFolder);
        services.AddSingleton(settingsService);
        services.AddSingleton<ClassOptimizerLoginService>();
        services.AddSingleton<SeaLoginService>();
        services.AddSingleton<SeaLoginScheduler>();
        services.AddSettingsPage<SeaLoginSettingsPage>();

        AppBase.Current.AppStarted += async (_, _) =>
        {
            try
            {
                IAppHost.TryGetService<SeaLoginScheduler>()?.Start();
                await RunStartupLoginAsync(settingsService);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"插件启动后初始化失败：{ex}");
            }
        };
    }

    private static async Task RunStartupLoginAsync(SettingsService settingsService)
    {
        var settings = settingsService.Settings.ClassOptimizer;
        if (settings.StartupLoginDelayMinutes < 0)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(settings.Phone) || string.IsNullOrEmpty(settings.Password))
        {
            return;
        }

        var delay = TimeSpan.FromMinutes(settings.StartupLoginDelayMinutes);
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay);
        }

        // 等待期间用户可能关闭了此功能，登录前再检查一次。
        if (settingsService.Settings.ClassOptimizer.StartupLoginDelayMinutes < 0)
        {
            return;
        }

        var loginService = IAppHost.TryGetService<ClassOptimizerLoginService>();
        if (loginService == null)
        {
            return;
        }

        await loginService.LoginAsync();
    }
}
