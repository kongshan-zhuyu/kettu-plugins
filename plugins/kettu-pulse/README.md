# Kettu Pulse 1.5.2 · Windows x64

让会话进度留在屏幕边缘。收起时看进度，悬停看当前步骤，遇到需要确认的任务再回到会话。

[Kettu 市场](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) · [GitHub 发布页](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.5.2) · [使用指南](https://github.com/kongshan-zhuyu/kettu-plugins#readme) · [English](#english)

![同一张旅行地图任务收起时显示 3/5，展开后显示当前步骤和计划进度](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.5.2/pulse-guide.png)

图中任务均为演示数据，由 Windows 版 Pulse 渲染。

## 安装和验证

支持 Windows 10 1703 及以上版本和 Windows 11，需 x64、.NET Framework 4.8。Kettu 的[原生程序支持](https://www.kettu.sh/docs/plugins/native-programs/)始于 0.1.98，建议使用新版桌面端。市场和 GitHub 的版本可能不同。

1. 从 [Kettu 市场](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) 安装。也可以下载 [1.5.2 插件 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.2/KettuPulse-1.5.2-windows-x64.zip)，解压到固定位置，再在 Kettu 导入含 `plugin.json` 的目录。不要导入标签源码包。
2. 阅读下方权限说明，信任这个本机程序后再授权启用。Kettu 会下载、校验并自动运行 `KettuPulse.exe`，无需单独启动。更新程序时可能需要重新授权。
3. 在 Windows 托盘右键选择「演示通知（9 秒）」。如果演示正常而平时看不到胶囊，请检查「空闲时隐藏」「仅在待处理或结束时显示」和「显示器」。

**从 1.4 升级**前请处理未决审批，退出 1.4 托盘程序，备份插件目录和独立 EXE，停用旧插件。要回退，先停用 1.5.2 并等待托管程序退出，再恢复旧插件和对应 EXE。两个版本不能同时运行。

## 显示器和操作方式

「显示器」默认选「主显示器」。选「鼠标指针所在屏幕」时移动指针就能换屏。选「前台窗口所在屏幕」时，激活另一块屏幕的窗口才会跟随。1.5.2 修复了跨屏后位置或尺寸异常的问题，包括 125% 与 100% 缩放的组合。

- 默认开启「鼠标悬停时展开」。收起时点击会落在下面的窗口上。移入后稍停即可展开，移出后自动收起。
- 关闭悬停展开后，单击普通胶囊可固定展开。极简光带不接收点击，可从托盘「固定展开」。点「收起」恢复。
- 展开后点击会话行跳转，点组头折叠或展开。列表较长时用滚轮查看。查看完「最近结束」可返回正在运行的会话。
- 托盘「停止灵动岛」只停止本机程序。在 Kettu 搜索「启动 Kettu Pulse 灵动岛」可重新启动。要停用插件，请关闭插件总开关。

![旅行编辑 Bot 的会话列表中，一项工作等待审批，两项任务正在运行](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.5.2/windows/kettu-pulse/preview.png)

示例里「检查旅行指南链接」等你审批，另外两项任务仍在运行。

## 本机命令审批

在 Kettu 中将权限通知发往「Windows Pulse · 本机命令审批」频道，并开启「显示会话标题与活动详情」。Pulse 只接受 Kettu 转发的完整、可答复的单步 `execute` 请求。

- 「去审批」打开唯一匹配该本机会话的卡片。缺少核验信息时，Pulse 不会按标题猜测归属。可从顶部「待审批」或托盘「查看命令审批」查看未归组的有效卡片。
- 「去处理」会显示说明并尝试定位会话。问题、计划、多步命令和无法核验的请求请回到 Kettu 处理。
- 先核对完整命令和涉及的路径，再点击「拒绝」或「允许一次」。没有「始终允许」，也不会自动批准。请求最长保留 5 分钟，过期或答复失败请回 Kettu 确认。

![本机命令审批卡显示示例项目、完整命令和两个决定按钮](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.5.2/windows/kettu-pulse/title-preview.png)

这张示例卡对应上图的「去审批」。没有涉及路径时，卡片会省略路径区。

## 设置与隐私

**共享屏幕前请在插件设置中关闭「显示会话标题与活动详情」。** 默认会显示标题和活动详情，回复预览默认关闭。两个位置的开关作用不同。

| 操作 | 效果 |
| --- | --- |
| 在插件设置关闭标题 | 隐藏标题、活动文字、计划步骤、回复预览和通知正文，清除 Pulse 中待处理的审批卡。状态、计划计数、项目名、Bot、智能体、模型和主机名仍可能传给本机程序 |
| 只在托盘关闭「允许显示标题和预览」 | 在本机隐藏标题和预览，审批卡仍显示命令和路径。偏好保存在 `%LOCALAPPDATA%\KettuPulse\show-titles.txt` |
| 开启回复预览 | 同时开启标题时才按需读取所列本机会话的最近一轮。过滤后最多保留 64 个 UTF-16 代码单元，仍可能含敏感信息 |

[权限的完整范围](https://www.kettu.sh/docs/api/permissions/)可能大于 Pulse 实际使用的功能，尤其是会话内容、Bot 管理和本机程序。

| 清单权限 | Pulse 的用途 |
| --- | --- |
| `sessions.summary` | 列出最多 50 个会话，读取状态、计划和结束事件 |
| `sessions.content` | 接收活动详情与通知内容，在开启预览时读取回复 |
| `workspace.read` | 读取 Bot 摘要，识别主会话和子任务 |
| `bots.manage` | 只读调用 `read_bot_work`，按关联 ID 和时间将复用会话归入 Bot，不修改 Bot |
| `remote.hosts` | 读取配对设备名称、平台和在线状态，区分本机和远端 |
| `requests.answer` | 将你的单次允许或拒绝转达给 Kettu |
| `native` | 让 Kettu 启动 Windows 程序并通过标准输入输出通信。程序以你的系统账户运行，权限不受脚本沙箱限制 |

## 配对电脑的活跃会话

「显示配对电脑的活跃会话」默认关闭。开启后，Pulse 每秒只读检查本机 Kettu 生成的 `%APPDATA%\Kettu\state\island-snapshot.json`。无需在另一端安装 Pulse。远端快照只补充已配对且在线的设备，显示活动阶段、计划计数和等待状态，不转发远端审批。

**Kettu 0.1.112 在 Windows 上可能停止写入快照**，导致远端列表不更新。见[上游问题 #13301](https://github.com/KettuAI/Kettu/issues/13301) 和[已合并的修复 #13556](https://github.com/KettuAI/Kettu/pull/13556)。请使用包含修复的桌面端。Pulse 的显示器修复不改变快照生成方式。

远端会话从在线主机的活跃列表消失时，只标为「已结束」，无法判断成功、失败或取消。两次检查间的短任务可能漏掉。内存中最多保留 10 条远端最近记录，主机离线、任务重新活跃或关闭远端显示时会移除对应记录。

## 开发与发版

[源码、构建和校验步骤](https://github.com/kongshan-zhuyu/kettu-plugins/blob/main/windows/kettu-pulse/README.md) · [报告问题](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose) · [MIT 许可](https://github.com/kongshan-zhuyu/kettu-plugins/blob/main/LICENSE)

插件 ZIP 中没有 EXE。请使用发布页的插件 ZIP，标签对应源码里的校验值可能尚未回填。请勿往 Kettu 托管的程序目录添加文件。

## English

**Install and check.** Use Windows 10 version 1703 or later, including Windows 11, on x64 with .NET Framework 4.8. Kettu introduced native programs in 0.1.98. Use a recent desktop build. Install from the [Marketplace](https://www.kettu.sh/zh-CN/marketplace/@kongshan/kettu-pulse) or extract the [1.5.2 plugin ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.2/KettuPulse-1.5.2-windows-x64.zip) and import the folder containing `plugin.json`. The source archive can contain a preliminary checksum. Review the permissions first. Kettu downloads, checks and starts the companion. Try the nine-second demo in the Windows tray.

**Displays and controls.** Pulse defaults to the primary display. It can follow the pointer or the foreground window. Version 1.5.2 corrects the window bounds when moving between displays with different scaling. Hover to expand. Clicks pass through the compact capsule by default. Disable hover expansion to pin a regular capsule with a click, or use the tray menu. Click a session row to return to Kettu.

**Privacy.** Session titles and activity details are shown by default (`showTitles: true`). Reply previews are off by default (`preview: false`). Before sharing your screen, turn off titles in plugin settings to clear pending Pulse approval cards as well. The tray switch alone leaves commands and paths visible. Project, model, Bot and host metadata may still reach the companion. Preview filtering can miss sensitive content.

**Permissions.** Pulse reads session summaries, activity details, Bot summaries and paired host status. With both titles and previews enabled, it can read recent local replies. Pulse uses `bots.manage` for read-only `read_bot_work` lookups. It can relay your approval decisions. The native executable runs under your Windows account outside the plugin script sandbox.

**Approvals.** Route permission notices to the Pulse channel to review eligible local single-step commands. Check the command and paths before choosing **Allow once** or **Deny**. Pulse never approves automatically. If the request cannot be matched or has expired, check it in Kettu.

**Paired computers.** Remote sessions are off by default. They depend on the local Kettu snapshot, which can stop updating on Windows in [Kettu 0.1.112](https://github.com/KettuAI/Kettu/issues/13301). Use a build with the [upstream fix](https://github.com/KettuAI/Kettu/pull/13556). A remote task marked as ended may have succeeded, failed or been cancelled.

**Upgrading from 1.4.** Resolve pending requests, exit the old tray app, back up its plugin and executable, then disable the old plugin. To roll back, disable 1.5.2, wait for its companion to exit and restore both 1.4 files from backup.
