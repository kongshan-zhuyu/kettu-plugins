# Kettu Pulse 1.5.0 · Windows 原生程序

Kettu 通过 `native.programs` 启动并托管 `KettuPulse.exe`。会话、审批、通知和外观设置由插件通过重定向管道推送。用户无需单独启动或配对。若 1.4 仍在运行，先从旧版托盘退出。两个版本共用 `Local\KettuPulse.Desktop.v1` 互斥体。

## 构建与离屏检查

在仓库根目录执行以下命令。编译使用系统 .NET Framework 4.8 的 x64 C# 编译器，警告按错误处理。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\windows\kettu-pulse\build.ps1
```

产物位于 `windows/kettu-pulse/out/`。脚本核对 x64 架构、程序集、文件和 Win32 清单版本，随后运行 `--test`。自检通过内存流和 WPF 离屏排版、位图验证协议与展示，结果写入 `checks.txt`。测试跳过实例互斥、托盘显示、窗口显示和真实输入。真实桌面命中与 Kettu 启动集成需要另行验证。

联调时可在 `out/` 中运行 `KettuPulse.exe --test <plugin.json 路径>`，附加校验 1.5 插件名称、版本、`native.programs` 与设置键。默认构建独立于插件工作树。

## 数据与 UI 入口

- `NativeStdio.cs` 实现 `kettu-pulse-stdio-v1`。UTF-8 无 BOM，LF 分帧，每行最多 1 MiB。启动发送 `ready`，运行中每 15 秒发送 `ping`。遇到 `shutdown` 或输入结束后通知 WPF 退出。输出仅含协议帧。
- `PulseState.cs` 定义 `PulseSync` 和各记录类型。`Monitor.cs` 的 `Pulse.StartNative` 把同步和回执派发到 UI 线程。`Pulse.ApplySync` 接收全量状态，`MonitorState.Current` 保存最近一帧。
- `MonitorState.Groups.Bots` 按 Bot 组织主会话和子项。`BotGroup.Visible(true)` 折叠普通子项并保留待处理项。`Groups.Independent` 和 `Current.recentDone` 分别提供独立会话及最近结束记录。当前胶囊仍按待处理、运行、结束排列。
- `Pulse.Present` 准备展示数据，`Pulse.cs` 的 `Capsule` 执行绘制，`Appearance.cs` 控制外观。运行时保持固定透明画布，悬停过渡在画布内完成。
- `PulseActions.cs` 处理审批。仅当 `verifiedSession` 为真且会话 ID 唯一时，卡片才可归属到会话。换卡或内容改变后等待 300 毫秒，仅接受同一按钮的鼠标左键按下和松开。决定通过 `approval_decision` 发送，按 ID 与令牌匹配 `approval_result`。
- 设置来自 `sync.settings`。标题默认关闭，插件允许且托盘本地开关允许时才可显示。托盘沿用 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`，关闭后隐藏标题、计划正文、预览和通知正文。审批仍展示用于核对的命令和路径。
