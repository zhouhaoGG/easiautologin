namespace easiautologin.Models;

/// <summary>
/// 科目选项，用于在设置界面中展示 ClassIsland 档案中的科目。
/// </summary>
public sealed class SubjectOption(Guid id, string name)
{
    /// <summary>
    /// 科目在 ClassIsland 档案中的 ID。
    /// </summary>
    public Guid Id { get; } = id;

    /// <summary>
    /// 科目名称。
    /// </summary>
    public string Name { get; } = name;

    public override string ToString() => Name;
}
