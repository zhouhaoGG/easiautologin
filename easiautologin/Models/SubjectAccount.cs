using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace easiautologin.Models;

/// <summary>
/// 一个科目的希沃白板登录账号。
/// </summary>
public class SubjectAccount : INotifyPropertyChanged
{
    private Guid _subjectId = Guid.Empty;
    private string _phone = "";
    private string _password = "";
    private SubjectOption? _selectedSubject;

    /// <summary>
    /// 科目在 ClassIsland 档案中的 ID。
    /// </summary>
    public Guid SubjectId
    {
        get => _subjectId;
        set
        {
            if (value == _subjectId) return;
            _subjectId = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 希沃白板登录使用的电话号码。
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
    /// 希沃白板登录使用的密码。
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

    /// <summary>
    /// 可供选择的科目列表。不参与配置文件的序列化。
    /// </summary>
    [JsonIgnore]
    public ObservableCollection<SubjectOption> AvailableSubjects { get; set; } = new();

    /// <summary>
    /// 当前选中的科目。不参与配置文件的序列化，实际存储的是 <see cref="SubjectId"/>。
    /// </summary>
    [JsonIgnore]
    public SubjectOption? SelectedSubject
    {
        get => _selectedSubject;
        set
        {
            if (ReferenceEquals(value, _selectedSubject)) return;
            _selectedSubject = value;
            // 下拉框在切换数据源时可能暂时写入 null，此时保留原有的科目 ID。
            if (value != null)
            {
                SubjectId = value.Id;
            }
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 根据 <see cref="SubjectId"/> 在 <see cref="AvailableSubjects"/> 中重新查找选中的科目。
    /// </summary>
    public void SyncSelectedSubject()
    {
        _selectedSubject = AvailableSubjects.FirstOrDefault(x => x.Id == SubjectId);
        OnPropertyChanged(nameof(SelectedSubject));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
