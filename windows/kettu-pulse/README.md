# Kettu Pulse 1.5.1 · Windows 原生程序

Kettu 通过 `native.programs` 按清单中的同仓库 Release `url`、`sha256`、`size` 自动下载、校验并托管启动独立资产 `KettuPulse.exe`（本地从源码调试时可在清单临时使用 `./bin/KettuPulse.exe`，正式插件 ZIP 根为 `plugin.json` 且不含 `bin/`；GitHub 发布不代表社区市场已上线）。会话、审批、通知和外观设置由插件通过重定向管道推送，用户无需单独启动或配对。若 1.4 仍在运行，请先从旧版托盘退出；两个版本共用 `Local\KettuPulse.Desktop.v1` 互斥体。回退至 1.4 时请先在 Kettu 停用或卸载 1.5.1。

## 构建与离屏检查

在仓库根目录执行以下命令。编译使用系统 .NET Framework 4.8 的 x64 C# 编译器，警告按错误处理。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\windows\kettu-pulse\build.ps1
```

产物位于 `windows/kettu-pulse/out/`。脚本核对 x64 架构、程序集、文件和 Win32 清单版本，随后运行 `--test`。自检通过内存流和 WPF 离屏排版、位图验证协议与展示，结果写入 `checks.txt`。测试跳过实例互斥、托盘显示、窗口显示和真实输入。真实桌面命中与 Kettu 启动集成需要另行验证。

联调时可在 `out/` 中运行 `KettuPulse.exe --test <plugin.json 路径>`，附加校验 1.5 插件名称、版本、`native.programs` 与设置键。构建脚本会传入仓库中的插件清单。运行 `KettuPulse.exe --check` 可单独执行离线自检。

## 数据与 UI 入口

- `NativeStdio.cs` 实现 `kettu-pulse-stdio-v1`。UTF-8 无 BOM，LF 分帧，每行最多 1 MiB。启动发送 `ready`，运行中每 15 秒发送 `ping`。遇到 `shutdown` 或输入结束后通知 WPF 退出。输出仅含协议帧。
- `PulseState.cs` 定义 `PulseSync` 和各记录类型。`Monitor.cs` 的 `Pulse.StartNative` 把同步和回执派发到 UI 线程。`Pulse.ApplySync` 接收全量状态，`MonitorState.Current` 保存最近一帧。
- `MonitorState.Groups.Bots` 按 Bot 组织主会话和子项。`BotGroup.Visible(true)` 折叠普通子项并保留待处理项。`Groups.Independent` 和 `Current.recentDone` 分别提供独立会话及最近结束记录。当前胶囊仍按待处理、运行、结束排列。
- `Pulse.Present` 准备展示数据，`Pulse.cs` 的 `Capsule` 执行绘制，`Appearance.cs` 控制外观。运行时保持固定透明画布，悬停过渡在画布内完成；顶边贴顶刘海保留顶部唯一一对 13 DIP 凹弧外撇圆肩，阴影采用 96 DPI 纯 `BlurEffect` 无耳缓存，避免缩放或过渡期间露出实体阴影源。
- `PulseActions.cs` 与 `Monitor.cs` 处理审批与行内待处理分流。对宿主转发的有效完整单步 `execute` 请求直接提供「拒绝」「允许一次」及打开 Kettu 入口，不提供始终允许或自动批准。请求身份与会话归属分离：仅当 `verifiedSession` 为真且会话 ID 唯一命中当前快照的本机会话时，才归属到会话并展示真实会话、项目与 Bot，行内按钮标记为「去审批」并打开该行唯一对应的审批卡；其余等待行（含 Bot 主会话自身等待）均带高亮与行内「去处理」入口，绝不错开其他会话或未核验卡片，点击后在胶囊内给出明确反馈并优先尝试定位该行会话（子会话不可独立打开时尝试定位准确父会话），不因抽屉变矮被动关闭且不伪造允许/拒绝按钮，后续到达的本行核验卡保持可达。有效无归属通知仍可通过顶部「待审批」全局入口或托盘菜单打开。无涉及路径时隐藏整个路径区块。换卡或内容改变后等待 300 毫秒，仅接受同一按钮的鼠标左键按下和松开，阻止键盘 `Enter`/`Space` 误触。决定通过 `approval_decision` 发送，按 ID 与令牌匹配 `approval_result`。
- 设置来自 `sync.settings`。本机灵动岛默认显示会话标题与活动详情，展开时默认显示多会话列表。回复预览默认关闭。可在插件设置或 Windows 托盘关闭标题显示。在插件设置中关闭标题会清除待处理的审批卡。托盘提供打开 Kettu、查看命令审批、展开当前会话、固定展开、临时避让（10 秒）、标题隐私开关（沿用 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`，关闭后隐藏标题、计划正文、预览和通知正文；仅在托盘关闭时审批卡仍显示用于核对的命令和路径）、演示通知（9 秒）、问题反馈与退出。
- The local Windows capsule shows session titles and activity details by default. The expanded session list is on by default. Reply previews are off. Hide titles in plugin settings or the Windows system tray. Turning titles off in plugin settings also clears pending approval cards. The tray switch alone leaves commands and paths visible on approval cards.
