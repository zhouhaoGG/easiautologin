# easiautologin

ClassIsland 2 插件：根据课表在课前自动登录希沃白板，并支持自动登录班级优化大师。

插件市场名称：**希沃 & 班优自动登录**

## 功能特性

### 希沃白板

- 读取 ClassIsland 课表，在每节课开始前指定分钟数自动登录对应任课老师的账号。
- 科目列表直接来自 ClassIsland 档案（`IProfileService.Profile.Subjects`），不需要手动输入。
- 每个科目配置一个账号（电话号码 + 密码），支持添加、删除和立即登录。
- 上节课与本节课科目相同时跳过登录。
- 读取希沃白板本地配置 `Configs.fkv`，如果当前登录的号码已经是目标账号，则跳过登录。
- 如果希沃白板在后台运行，登录前结束相关进程并重新启动，避免沿用上一个账号。
- 启动前修改 `Configs.fkv` 中的 `Account.CanTryAutoLogin`，关闭希沃白板的自动登录。
- 可配置“等待启动时间”，适配较慢的启动页面。

### 班级优化大师

- 可配置 ClassIsland 启动后多少分钟自动登录班级优化大师，`-1` 表示不启用。
- 可配置启动等待时间。
- 支持立即登录。

### 设置界面

- 所有设置修改后自动保存到插件配置目录的 `Settings.json`。
- 使用 Avalonia + FluentAvalonia 控件，风格与 ClassIsland 2 保持一致。

## 技术栈

- .NET 8（`net8.0-windows`）
- Avalonia 11 / FluentAvalonia
- ClassIsland 2 Plugin SDK
- Win32 P/Invoke（`user32.dll`、`kernel32.dll`）实现窗口查找、前台切换、模拟点击、模拟按键和剪贴板写入

## 目录结构

```text
.
├─ easiautologin.sln
└─ easiautologin/
   ├─ Plugin.cs                         # 插件入口，注册服务与设置页
   ├─ Models/
   │  ├─ AutoLoginSettings.cs           # 插件设置根对象
   │  ├─ SubjectAccount.cs              # 希沃白板科目账号
   │  ├─ SubjectOption.cs               # 科目下拉选项
   │  └─ ClassOptimizerSettings.cs      # 班级优化大师设置
   ├─ Services/
   │  ├─ SettingsService.cs             # 设置读写与自动保存
   │  ├─ WindowAutomation.cs            # Win32 窗口/鼠标/键盘/剪贴板封装
   │  ├─ SeaLoginService.cs             # 希沃白板登录流程
   │  ├─ SeaLoginScheduler.cs           # 课前自动登录调度
   │  ├─ ClassOptimizerLoginService.cs  # 班级优化大师登录流程
   │  └─ EasiNoteConfig.cs              # Configs.fkv 读取
   ├─ Views/SettingsPages/
   │  └─ SeaLoginSettingsPage.axaml     # 设置页面
   ├─ manifest.yml
   ├─ icon.png
   └─ README.md                         # 插件市场说明
```

## 工作原理

### 希沃白板自动登录

`SeaLoginScheduler` 使用 `DispatcherTimer` 每秒检查一次 `ILessonsService`：

1. 课表已启用并加载，且存在下一节课。
2. `OnClassLeftTime` 小于等于“提前登录时间”且大于 0。
3. 通过 `NextClassTimeLayoutItem` 在 `CurrentClassPlan.Classes` 中定位下一节课的 `SubjectId`。
4. 上节课（向前查找最近的启用课程）科目与本节课不同。
5. 账号列表中能找到该科目且电话、密码完整。
6. `%APPDATA%\Seewo\EasiNote5\Data\Configs.fkv` 中的 `Account.Phone` 不等于目标号码。

条件全部满足后调用 `SeaLoginService`：

- 查找标题包含“希沃白板”的可见窗口；没有则从 C 盘或 D 盘的 `EasiNote5\swenlauncher\swenlauncher.exe` 启动。
- 如果希沃白板进程存在但窗口不在前台，结束所有 `EasiNote*` 和 `swenlauncher` 进程。
- 修改 `Configs.fkv`，将 `Account.CanTryAutoLogin` 的 `True` 改为 `False`。
- 重新启动希沃白板，等待配置的启动时间。
- 将窗口切到前台，按 UV 坐标依次点击、Ctrl+A 全选、粘贴账号、粘贴密码并点击登录。

### 班级优化大师自动登录

`Plugin` 在 `AppBase.AppStarted` 事件中读取“开机登录时间”：

- 小于 0 时不启用。
- 电话号码或密码为空时不执行。
- 否则延迟指定分钟数后调用 `ClassOptimizerLoginService`。

登录流程与希沃白板类似，但使用班级优化大师自己的窗口标题、启动路径和 UV 坐标。

### 设置持久化

`SettingsService` 使用 `ConfigureFileHelper` 读写插件配置目录下的 `Settings.json`，并监听设置对象及账号列表的变化，修改后立即保存。

## 构建

### 环境要求

- Windows 10 1803 及以上
- .NET 8 SDK
- PowerShell 7（`pwsh`）
- 访问 NuGet 以还原 `ClassIsland.PluginSdk`

### 编译并打包 cipx

```powershell
dotnet publish easiautologin.sln -p:CreateCipx=true
```

产物位于：

```text
easiautologin/cipx/easiautologin.cipx
```

只编译不打包：

```powershell
dotnet build easiautologin.sln
```

## 调试

可以使用 ClassIsland 的“外部插件路径”参数加载构建输出，无需安装到插件目录：

```powershell
ClassIsland.exe -epp "<仓库路径>\easiautologin\bin\Debug\net8.0-windows" `
  --uri "classisland://app/settings/easiautologin.seaLoginSettings"
```

## 配置与数据

- 插件设置：ClassIsland 插件配置目录下的 `Settings.json`（账号密码以明文保存）。
- 希沃白板配置：`%APPDATA%\Seewo\EasiNote5\Data\Configs.fkv`。
- 插件会修改 `Configs.fkv` 中的 `Account.CanTryAutoLogin`，将其设为 `False`；不会修改账号密码等其他配置。

## 已知限制

- 登录依赖模拟点击和固定的 UV 坐标。希沃白板或班级优化大师更新界面后，点击位置可能失效。
- 同一个科目只能配置一个账号，无法区分同一科目由不同老师任教的情况。
- 连续两节课科目相同时会跳过登录；如果实际老师不同，需要手动点击“立即登录”。
- 只能执行界面操作，无法判断账号密码是否正确，也无法处理验证码、扫码等额外验证。
- 仅支持安装于 C 盘或 D 盘默认 `Program Files (x86)\Seewo` 目录的程序。
- 登录时会抢占前台窗口并覆盖剪贴板内容。
- 自动登录失败时只写入 ClassIsland 日志，不会弹出窗口提示。
- 账号密码以明文保存于本机，请勿在公用电脑上使用。

## 许可证

本项目基于 [MIT License](LICENSE) 开源。

## 相关链接

- [ClassIsland](https://classisland.tech/)
- [ClassIsland 插件开发文档](https://docs.classisland.tech/)
- [问题反馈](https://github.com/zhouhaoGG/easiautologin/issues)
