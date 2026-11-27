using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace easiautologin.Models;

/// <summary>
/// 自动登录班级优化大师的设置。
/// </summary>
public class ClassOptimizerSettings : INotifyPropertyChanged
{
    private double _startupLoginDelayMinutes = -1;
    private double _startupWaitSeconds = 15;
    private string _phone = "";
    private string _password = "";

    /// <summary>
    /// ClassIsland 启动后多少分钟自动登录班级优化大师。为 -1 时不启用。
    /// </summary>
    public double StartupLoginDelayMinutes
    {
        get => _startupLoginDelayMinutes;
        set
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            if (value < -1) return;
            if (Math.Abs(value - _startupLoginDelayMinutes) < 0.001) return;
            _startupLoginDelayMinutes = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 班级优化大师从启动页到登录界面所需的时间（秒）。
    /// </summary>
    public double StartupWaitSeconds
    {
        get => _startupWaitSeconds;
        set
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            if (value < 0) return;
            if (Math.Abs(value - _startupWaitSeconds) < 0.001) return;
            _startupWaitSeconds = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 班级优化大师登录使用的电话号码。
    /// </summary>
    public string Phone
    {
        get => _phone;
        set
        {
            if (value == _phone) return;
            _phone = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 班级优化大师登录使用的密码。
    /// </summary>
    public string Password
    {
        get => _password;
        set
        {
            if (value == _password) return;
            _password = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
