using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Helpers.UI;
using easiautologin.Models;
using easiautologin.Services;

namespace easiautologin.Views.SettingsPages;

[SettingsPageInfo("easiautologin.seaLoginSettings", "希沃自动登录")]
public partial class SeaLoginSettingsPage : SettingsPageBase
{
    private readonly SettingsService _settingsService;
    private readonly ClassOptimizerLoginService _classOptimizerLoginService;
    private readonly SeaLoginService _seaLoginService;

    public SeaLoginSettingsPage(SettingsService settingsService, IProfileService profileService,
        ClassOptimizerLoginService classOptimizerLoginService, SeaLoginService seaLoginService)
    {
        _settingsService = settingsService;
        _classOptimizerLoginService = classOptimizerLoginService;
        _seaLoginService = seaLoginService;

        // 科目列表直接读取自 ClassIsland 档案，避免手动输入。
        Subjects = new ObservableCollection<SubjectOption>(
            profileService.Profile.Subjects
                .Select(x => new SubjectOption(x.Key, x.Value.Name))
                .OrderBy(x => x.Name, StringComparer.CurrentCulture));

        foreach (var account in Settings.Accounts)
        {
            account.AvailableSubjects = Subjects;
            account.SyncSelectedSubject();
        }

        DataContext = this;
        InitializeComponent();
    }

    /// <summary>
    /// 插件设置。
    /// </summary>
    public AutoLoginSettings Settings => _settingsService.Settings;

    /// <summary>
    /// 可选的科目列表，来源于 ClassIsland 当前档案。
    /// </summary>
    public ObservableCollection<SubjectOption> Subjects { get; }

    private void AddAccountButton_OnClick(object? sender, RoutedEventArgs e)
    {
        Settings.Accounts.Add(new SubjectAccount
        {
            AvailableSubjects = Subjects
        });
    }

    private void RemoveAccountButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: SubjectAccount account })
        {
            Settings.Accounts.Remove(account);
        }
    }

    private void SeaLoginNowButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _ = LoginSeaNowAsync(sender);
    }

    private async Task LoginSeaNowAsync(object? sender)
    {
        if (sender is not Button { DataContext: SubjectAccount account } button)
        {
            return;
        }

        button.IsEnabled = false;
        try
        {
            var result = await _seaLoginService.LoginAsync(account.Phone, account.Password);
            if (result.Success)
            {
                ToastsHelper.ShowSuccessToast(this, result.Message);
            }
            else
            {
                ToastsHelper.ShowWarningToast(this, result.Message);
            }
        }
        catch (Exception ex)
        {
            ToastsHelper.ShowErrorToast(this, "登录希沃白板失败", ex);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private void ClassOptimizerLoginNowButton_OnClick(object? sender, RoutedEventArgs e)
    {
        _ = LoginClassOptimizerNowAsync(sender);
    }

    private async Task LoginClassOptimizerNowAsync(object? sender)
    {
        if (sender is Button button)
        {
            button.IsEnabled = false;
        }

        try
        {
            var result = await _classOptimizerLoginService.LoginAsync();
            if (result.Success)
            {
                ToastsHelper.ShowSuccessToast(this, result.Message);
            }
            else
            {
                ToastsHelper.ShowWarningToast(this, result.Message);
            }
        }
        catch (Exception ex)
        {
            ToastsHelper.ShowErrorToast(this, "登录班级优化大师失败", ex);
        }
        finally
        {
            if (sender is Button loginButton)
            {
                loginButton.IsEnabled = true;
            }
        }
    }
}
