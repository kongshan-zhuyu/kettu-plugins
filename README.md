# Kettu Pulse for Windows

写代码或看文档时，抬眼就能看到 Kettu 正在做哪一步。把鼠标停在屏幕边缘的灵动岛上，展开会话列表，看看哪个任务需要你处理。

[在 Kettu 市场查看](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) · [GitHub 下载 1.5.2](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.5.2) · [更新日志](CHANGELOG.md) · [English](#english)

<img src="pulse-guide.png" width="500" alt="制作周末旅行地图的任务已完成 5 步中的 3 步，展开后能看到当前正在标注观景点">

同一任务的收起和展开状态。本文配图均由 Windows 版 Pulse 用演示数据渲染。

## 安装后怎么确认它在运行？

需要 Windows 10 1703 或更新版本（含 Windows 11）、x64 和 .NET Framework 4.8。Kettu 从 [0.1.98 起支持原生程序](https://www.kettu.sh/docs/plugins/native-programs/)，建议使用新版桌面端。

> Pulse 会运行本机程序，默认显示会话标题和活动详情。EXE 未加 Windows 数字签名，可[核对构建来源](windows/kettu-pulse/README.md#发布包结构安装目录与本地调试)。只安装你信任的版本，启用前请查看[权限与隐私](plugins/kettu-pulse/README.md#设置与隐私)。从 1.4 升级请先[退出旧版托盘程序](#从-14-升级与回退)。

1. 从 [Kettu 市场](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) 安装，版本以页面显示为准。需要指定版本时，从 [GitHub Releases](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.5.2) 下载 `KettuPulse-1.5.2-windows-x64.zip`，解压到固定目录，在 Kettu 中导入含 `plugin.json` 的文件夹。请选插件 ZIP，避开 GitHub 自动生成的 Source code 压缩包。
2. 审阅权限并启用插件。Kettu 会下载、校验并启动配套的 Windows 程序，无需手动运行 EXE 或配对。
3. 在 Windows 系统托盘找到 Pulse，右键选择「演示通知（9 秒）」。看到灵动岛后，试着让 Kettu 执行一个任务。默认空闲时它会隐藏。

## 让灵动岛跟着哪块屏幕？

打开 Kettu 的 Pulse 插件设置，找到「显示器」。

| 使用习惯 | 选择 |
| --- | --- |
| 想让提示一直留在主屏 | 主显示器（默认） |
| 经常拿鼠标在两屏间查看内容 | 鼠标指针所在屏幕 |
| 用 Alt+Tab 切换工作窗口，希望提示跟着当前窗口 | 前台窗口所在屏幕 |

**1.5.2 修复了不同缩放比例下的跨屏定位。** 例如主屏设为 125%、副屏为 100% 时，切换后会按目标屏幕重新计算位置和大小。两块屏幕上的像素尺寸可以不同。想避开顶部工具栏，可开启「靠屏幕底部显示」。

## 功能交互与托盘用途

**默认悬停查看。** 鼠标停在胶囊上片刻就会展开，移开后自动收起。收起时点击会穿透到下方窗口。展开后，点击会话行可以回到 Kettu，点击组头可折叠任务。

**想用点击固定展开？** 关闭「鼠标悬停时展开」，单击普通胶囊，查看完点击「收起」。极简光带不接收这种点击。也可以直接在托盘选择「固定展开」或「临时避让（10 秒）」。

<img src="windows/kettu-pulse/preview.png" width="500" alt="旅行编辑 Bot 下有两个任务，其中检查旅行指南链接等待审批，另有独立的地图任务正在运行">

同一个 Bot 的任务排在一起。展开「最近结束」可以找回刚才的会话。

## 命令审批与限制

要在灵动岛审批本机命令，请开启「显示会话标题与活动详情」，在 Kettu 里把权限通知发往「Windows Pulse · 本机命令审批」频道。

- 「去审批」打开已确认属于该会话的命令审批卡。先检查会话、完整命令和涉及的路径，再选择「拒绝」或「允许一次」。
- 「去处理」表示需要你介入。没有匹配的审批卡时，Pulse 会尝试打开对应会话。请回 Kettu 查看具体请求。

<img src="windows/kettu-pulse/title-preview.png" width="500" alt="检查旅行指南链接的审批卡，显示完整命令 npm run check-links、拒绝和允许一次按钮">

示例中，打开上一张图的「去审批」后即可核对命令。Pulse 不会自动批准请求。

## 隐私与权限

投屏前，在**插件设置**中关闭「显示会话标题与活动详情」。这也会清除 Pulse 中待处理的审批卡。仅关闭**托盘**的「允许显示标题和预览」时，审批卡仍会显示命令和路径。回复预览默认关闭，开启后过滤仍可能遗漏敏感内容。[查看七项权限的用途](plugins/kettu-pulse/README.md#设置与隐私)

## 常见问题

**有托盘图标，却没有灵动岛？** 先试演示通知。检查「空闲时隐藏」「仅在待处理或结束时显示」「应用全屏时隐藏」以及显示器设置。有最近会话时，可在原位置的工作区边缘停留约 0.2 秒唤醒，需要开启「空闲时悬停唤醒」和多会话列表，并关闭仅提醒模式。

**点了「停止灵动岛」怎么恢复？** 在 Kettu 搜索「启动 Kettu Pulse 灵动岛」并执行。要完全停用，请关闭插件总开关。

**配对电脑的任务没更新？** 先开启「显示配对电脑的活跃会话」。Kettu 0.1.112 在 Windows 上可能停止写入远端快照。[上游已合并修复](https://github.com/KettuAI/Kettu/pull/13556)，请使用包含该修复的 Kettu 版本。Pulse 1.5.2 修复的是显示器切换。[远端会话的显示范围](plugins/kettu-pulse/README.md#配对电脑的活跃会话)

## 从 1.4 升级与回退

先在 Kettu 处理未决审批，退出 1.4 托盘程序，备份旧插件目录和独立 EXE，再停用旧插件并安装新版。两个版本不能同时运行。

如需回退，先停用 1.5.2，确认托管程序已经退出，再恢复备份的 1.4 插件及配套 EXE。

## 源码与许可

[插件说明](plugins/kettu-pulse/README.md) · [Windows 构建与校验](windows/kettu-pulse/README.md) · [构建工作流](.github/workflows/pulse-build.yml) · [反馈问题](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)

Kettu Pulse 是独立社区项目。自有代码、文档、图标及演示图采用 [MIT 许可](LICENSE)。本仓库不分发 Kettu 官方实现或素材，MIT 许可不涵盖上游 AGPL-3.0 作品。产品名称与商标归各自权利人所有。

## English

Kettu Pulse shows session progress and pending requests at the edge of your Windows desktop. Version 1.5.2 fixes sizing and placement when moving between displays with different scale settings.

Install from the [Kettu Marketplace](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) or extract the plugin ZIP from [GitHub Releases](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.5.2) and import the folder containing `plugin.json`. Review the permissions before enabling Pulse. Kettu downloads and starts the Windows companion. Use the tray’s nine-second demo to check it works.

Hover to expand by default. Clicks pass through the compact capsule. To pin it with a click, turn off hover expansion or use the tray menu. [English setup, privacy, approvals and rollback](plugins/kettu-pulse/README.md#english)
