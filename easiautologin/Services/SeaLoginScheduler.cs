using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Models.Profile;
using Microsoft.Extensions.Logging;

namespace easiautologin.Services;

/// <summary>
/// 根据 ClassIsland 课表，在上课前自动登录对应科目的希沃白板账号。
/// </summary>
public class SeaLoginScheduler
{
    private readonly SettingsService _settingsService;
    private readonly SeaLoginService _seaLoginService;
    private readonly ILessonsService _lessonsService;
    private readonly IProfileService _profileService;
    private readonly ILogger<SeaLoginScheduler> _logger;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private string? _lastTriggeredClassKey;
    private bool _started;

    public SeaLoginScheduler(SettingsService settingsService, SeaLoginService seaLoginService,
        ILessonsService lessonsService, IProfileService profileService, ILogger<SeaLoginScheduler> logger)
    {
        _settingsService = settingsService;
        _seaLoginService = seaLoginService;
        _lessonsService = lessonsService;
        _profileService = profileService;
        _logger = logger;
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _timer.Tick += OnTimerTick;
        _timer.Start();
        _logger.LogInformation("希沃白板自动登录调度器已启动");
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        try
        {
            await CheckAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "检查希沃白板自动登录时发生错误");
        }
    }

    private async Task CheckAsync()
    {
        var settings = _settingsService.Settings;
        var advanceMinutes = settings.AdvanceMinutes;
        if (advanceMinutes <= 0)
        {
            return;
        }

        if (!_lessonsService.IsClassPlanEnabled || !_lessonsService.IsClassPlanLoaded)
        {
            return;
        }

        var nextClassTime = _lessonsService.NextClassTimeLayoutItem;
        if (nextClassTime == TimeLayoutItem.Empty)
        {
            return;
        }

        var left = _lessonsService.OnClassLeftTime;
        if (left <= TimeSpan.Zero || left > TimeSpan.FromMinutes(advanceMinutes))
        {
            return;
        }

        var subjects = ResolveNextClassSubjects(nextClassTime);
        if (subjects == null || subjects.Value.SubjectId == Guid.Empty)
        {
            return;
        }

        var subjectId = subjects.Value.SubjectId;
        var previousSubjectId = subjects.Value.PreviousSubjectId;
        if (previousSubjectId != Guid.Empty && previousSubjectId == subjectId)
        {
            // 上节课和本节课是同一科目，账号没有变化，无需重新登录。
            _logger.LogDebug("上节课与本节课科目相同，跳过希沃白板登录");
            return;
        }

        var account = settings.Accounts.FirstOrDefault(x =>
            x.SubjectId == subjectId &&
            !string.IsNullOrWhiteSpace(x.Phone) &&
            !string.IsNullOrEmpty(x.Password));
        if (account == null)
        {
            return;
        }

        var loggedInPhone = EasiNoteConfig.GetLoggedInPhone();
        if (!string.IsNullOrWhiteSpace(loggedInPhone) &&
            string.Equals(loggedInPhone.Trim(), account.Phone.Trim(), StringComparison.Ordinal))
        {
            // 当前登录的就是该老师，不用重复登录。
            _logger.LogDebug("希沃白板已登录目标账号，跳过自动登录（科目 {SubjectId}）", subjectId);
            return;
        }

        var classStartTime = DateTime.Today.Add(nextClassTime.StartTime);
        var classKey = $"{classStartTime:yyyyMMddHHmm}|{subjectId}";
        if (classKey == _lastTriggeredClassKey)
        {
            return;
        }

        // 先记录，避免登录过程较慢时重复触发。
        _lastTriggeredClassKey = classKey;
        _logger.LogInformation("距离上课还有 {Left}，开始登录希沃白板（科目 {SubjectId}）", left, subjectId);

        var result = await _seaLoginService.LoginAsync(account.Phone, account.Password);
        if (!result.Success)
        {
            _logger.LogWarning("希沃白板自动登录失败：{Message}", result.Message);
        }
    }

    private (Guid SubjectId, Guid PreviousSubjectId)? ResolveNextClassSubjects(TimeLayoutItem nextClassTime)
    {
        var classPlan = _lessonsService.CurrentClassPlan;
        if (classPlan != null)
        {
            var classInfo = classPlan.Classes.FirstOrDefault(x =>
                                ReferenceEquals(x.CurrentTimeLayoutItem, nextClassTime))
                            ?? classPlan.Classes.FirstOrDefault(x =>
                                x.CurrentTimeLayoutItem.StartTime == nextClassTime.StartTime &&
                                x.CurrentTimeLayoutItem.EndTime == nextClassTime.EndTime);
            if (classInfo != null && classInfo.SubjectId != Guid.Empty)
            {
                var classIndex = classPlan.Classes.IndexOf(classInfo);
                var previousSubjectId = Guid.Empty;
                for (var i = classIndex - 1; i >= 0; i--)
                {
                    var previousClass = classPlan.Classes[i];
                    if (!previousClass.IsEnabled || previousClass.SubjectId == Guid.Empty)
                    {
                        continue;
                    }

                    previousSubjectId = previousClass.SubjectId;
                    break;
                }

                return (classInfo.SubjectId, previousSubjectId);
            }
        }

        // 兜底：通过科目对象反查档案中的科目 ID。此时无法可靠判断上节课，按需要登录处理。
        var nextSubject = _lessonsService.NextClassSubject;
        foreach (var pair in _profileService.Profile.Subjects)
        {
            if (ReferenceEquals(pair.Value, nextSubject))
            {
                return (pair.Key, Guid.Empty);
            }
        }

        return null;
    }
}
