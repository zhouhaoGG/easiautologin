using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace easiautologin.Models;

/// <summary>
/// 自动登录希沃白板和班级优化大师的插件设置。
/// </summary>
public class AutoLoginSettings : INotifyPropertyChanged
{
    private double _advanceMinutes = 4;
    private double _seaStartupWaitSeconds = 8;
    private ClassOptimizerSettings _classOptimizer = new();

    /// <summary>
    /// 在上课前多少分钟开始登录。
    /// </summary>
    public double AdvanceMinutes
    {
        get => _advanceMinutes;
        set
        {
            // NumberBox 在内容为空时可能会写入 NaN，这里忽略无效值，避免配置文件序列化失败。
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            if (value < 0) return;
            if (Math.Abs(value - _advanceMinutes) < 0.001) return;
            _advanceMinutes = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 希沃白板从启动页到登录界面所需的时间（秒）。
    /// </summary>
    public double SeaStartupWaitSeconds
    {
        get => _seaStartupWaitSeconds;
        set
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            if (value < 0) return;
            if (Math.Abs(value - _seaStartupWaitSeconds) < 0.001) return;
            _seaStartupWaitSeconds = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 各科目的登录账号列表。
    /// </summary>
    public ObservableCollection<SubjectAccount> Accounts { get; set; } = new();

    /// <summary>
    /// 自动登录班级优化大师的设置。
    /// </summary>
    public ClassOptimizerSettings ClassOptimizer
    {
        get => _classOptimizer;
        set
        {
            if (ReferenceEquals(value, _classOptimizer)) return;
            _classOptimizer = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
