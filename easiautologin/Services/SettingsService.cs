using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using ClassIsland.Shared.Helpers;
using easiautologin.Models;

namespace easiautologin.Services;

/// <summary>
/// 负责读取、保存插件设置，并在设置发生更改时自动保存。
/// </summary>
public class SettingsService
{
    private readonly string _settingsPath;

    public SettingsService(string configFolder)
    {
        _settingsPath = Path.Combine(configFolder, "Settings.json");
        var settings = ConfigureFileHelper.LoadConfig<AutoLoginSettings>(_settingsPath);
        settings.Accounts ??= new ObservableCollection<SubjectAccount>();
        settings.ClassOptimizer ??= new ClassOptimizerSettings();
        Settings = settings;

        Settings.PropertyChanged += OnSettingsPropertyChanged;
        Settings.ClassOptimizer.PropertyChanged += OnClassOptimizerPropertyChanged;
        Settings.Accounts.CollectionChanged += OnAccountsCollectionChanged;
        foreach (var account in Settings.Accounts)
        {
            account.PropertyChanged += OnAccountPropertyChanged;
        }
    }

    /// <summary>
    /// 当前插件设置。
    /// </summary>
    public AutoLoginSettings Settings { get; }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Save();
    }

    private void OnAccountPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Save();
    }

    private void OnClassOptimizerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Save();
    }

    private void OnAccountsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems != null)
        {
            foreach (var item in e.OldItems.OfType<SubjectAccount>())
            {
                item.PropertyChanged -= OnAccountPropertyChanged;
            }
        }

        if (e.NewItems != null)
        {
            foreach (var item in e.NewItems.OfType<SubjectAccount>())
            {
                item.PropertyChanged += OnAccountPropertyChanged;
            }
        }

        Save();
    }

    /// <summary>
    /// 将当前设置保存到插件配置目录中。
    /// </summary>
    public void Save()
    {
        try
        {
            ConfigureFileHelper.SaveConfig(_settingsPath, Settings);
        }
        catch (Exception e)
        {
            // 保存失败不应影响设置界面的正常使用。
            System.Diagnostics.Debug.WriteLine($"保存设置失败：{e}");
        }
    }
}
