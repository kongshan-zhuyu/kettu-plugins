# Kettu Pulse 1.5.0 · Windows x64

Kettu Pulse 在 Windows 灵动岛显示会话状态、Bot 分组、计划进度、待处理请求和最近结束的任务。面向 Kettu 0.1.98，使用 Kettu 管理的本机程序。启用插件并授权后，Kettu 会自动启动配套程序。请使用同一协议的 1.5.0 程序，旧版独立程序无法接收这些消息。

## 设置与隐私

在 Kettu 的插件设置中调整胶囊外观、尺寸、位置、动效、提醒和展开内容。

- 本机灵动岛默认显示会话标题与活动详情，展开时默认显示多会话列表。回复预览默认关闭。可在插件设置或 Windows 托盘关闭标题显示。在插件设置中关闭后，插件会隐藏标题、计划步骤文字、活动标题和参数、回复预览、最近结束的任务标题及通知正文。状态、计划计数、项目名、Bot、智能体、模型和主机名称仍会发送给本机程序。展示偏好只控制界面显示。
- 「显示会话标题与活动详情」会一并允许显示审批卡。只有同时开启「展开时预览脱敏回复」时，插件才在同步时读取每个列出会话的最近一轮，过滤敏感内容后最多保留 64 个 UTF-16 代码单元。标题、活动详情、命令和路径可能包含工作内容，过滤也可能遗漏隐私，投屏前请关闭标题。
- 要转达命令审批，请在 Kettu 中将权限通知发往「Windows Pulse · 本机命令审批」频道。只接受宿主提供的完整单步执行请求。频道没有经过验证的会话标识，无法通过同名标题确认来源。请核对命令和路径，有疑问时回到 Kettu 处理。
- 每条请求从首次收到起最多有效 5 分钟，只能允许一次或拒绝。插件在内存保留 64 张卡，每批最多显示 8 张。队列满时另存最多 256 条摘要，需宿主重投原通知才能补入。在插件设置中关闭标题会清除待处理卡。仅在托盘关闭时，审批卡仍显示命令和路径。冲突、过期、重复、疑似截断或含敏感字段的请求请回 Kettu 核实。答复失败不会自动重试。

The local Windows capsule shows session titles and activity details by default. The expanded session list is on by default. Reply previews are off. Hide titles in plugin settings or the Windows system tray. Turning titles off in plugin settings also clears pending approval cards. The tray switch alone leaves commands and paths visible on approval cards.

| 权限 | 用途 |
| --- | --- |
| `sessions.summary` | 列出最多 50 个会话，接收状态、计划及结束事件 |
| `sessions.content` | 允许宿主提供活动详情与通知内容，按设置读取回复 |
| `workspace.read` | 读取 Bot 摘要，按主会话和父链归组 |
| `remote.hosts` | 读取已配对主机的名称、平台和在线状态 |
| `requests.answer` | 向 Kettu 转达一次允许或拒绝 |
| `native` | 自动启动本机程序，通过标准输入输出收发消息 |

## 开发与发版

开发清单使用插件包内的 `./bin/KettuPulse.exe`。本目录只提供插件源码，运行实窗需要另行准备匹配的 Windows x64 二进制。**发版前**将 `native.programs[0].path` 替换为同一源码仓库 GitHub Release 的 `url`、文件的 64 位小写十六进制 `sha256` 和字节数 `size`，保留 `platform`、`arch`。不要发布含本地路径的清单。

`kettu-pulse-stdio-v1` 使用无 BOM 的 UTF-8，每行一个 JSON 值，单条最多 1 MB。由宿主负责序列化和分行。程序发出协议版本 1 的 `ready` 后，插件立即发送完整 `sync`。会话和工作区事件在 80 毫秒窗口内合并，设置变更立即同步。最近 12 条结束记录仅保存在内存。进程退出后等待新的 `ready`。协议不匹配时发送 `shutdown`。程序提交 `approval_decision` 后通过 `approval_result` 确认结果。

在本目录运行 `node --test` 即可使用模拟宿主和虚拟时钟验证脚本，无需启动桌面程序。

## English

Kettu 0.1.98 starts the Windows x64 companion automatically. Pulse sends session progress, Bot groups, host summaries and recent outcomes to that local process over standard input and output. Titles, activity details and approval cards are hidden by default. Reply previews require both title sharing and previews. Filtering can miss sensitive content. Turn title sharing off before presenting.

Route permission notifications to the Pulse channel to review eligible commands. Check each command and its paths carefully. A title does not verify the originating session. Choose **Allow once** or **Deny** within five minutes, or handle the request in Kettu.

The development manifest expects a matching binary at `./bin/KettuPulse.exe`. For publication replace `path` with the GitHub Release asset’s `url`, `sha256` and `size` in bytes. Run `node --test` here for sandbox tests without a desktop process.
