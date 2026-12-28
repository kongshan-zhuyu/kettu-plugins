# Kettu Pulse 1.5.0 · Windows x64

Kettu Pulse 在 Windows 灵动岛显示会话状态、Bot 分组、计划进度、待处理请求和最近结束的任务。面向 Kettu 0.1.109，使用 Kettu 管理的本机程序。启用插件并授权后，Kettu 会自动启动配套程序。请使用同一协议的 1.5.0 程序，旧版独立程序无法接收这些消息。

## 配对电脑的活跃会话

在插件设置中打开「显示配对电脑的活跃会话」（默认关闭）。需要支持 [多机快照](https://github.com/KettuAI/Kettu/issues/5329) 的 Kettu 桌面端和包含此功能的 Windows 伴随程序。无需在远端安装 Pulse。

启用后，伴随程序每秒只读检查 Kettu #5329 的本机状态快照，不读取配对凭据。快照位于 `%APPDATA%\Kettu\state\island-snapshot.json`，仅补充已配对且在线的远程主机上的活跃会话。显示阶段、计划计数和等待状态，不显示快照中的活动文本，不转发远程审批。运行中和最近会话按远程主机分组。开启来源显示时，组名为「远程 · 主机名」，自动省略末尾的 .local。点击组头可折叠，待处理会话仍可见。子项优先显示项目名，同名时追加序号。关闭标题后，组名为「远程主机」，子项仅用智能体名称和序号标识，隐藏项目名和模型名。快照缺失或不可用时仍显示插件提供的会话。

「结束提醒」开启时，如果主机仍在线而会话从活跃列表消失，Pulse 会提示结束。快照不提供结束原因，无法区分成功、失败和取消，因此「最近」只标为灰色「已结束」。即使关闭结束提醒，Pulse 仍在内存中保留最多 10 条远程记录，可点击跳转。主机离线、会话重新活跃或关闭「显示配对电脑的活跃会话」时会移除对应记录。两次检查之间的短任务或断线可能无法被观察到。

## 设置与隐私

在 Kettu 的插件设置中调整胶囊外观、尺寸、位置、动效、提醒和展开内容。

- 本机灵动岛默认显示会话标题与活动详情，展开时默认显示多会话列表。回复预览默认关闭。可在插件设置或 Windows 托盘关闭标题显示。在插件设置中关闭后，插件会隐藏标题、计划步骤文字、活动标题和参数、回复预览、最近结束的任务标题及通知正文。状态、计划计数、项目名、Bot、智能体、模型和主机名称仍会发送给本机程序。展示偏好只控制界面显示。
- 同时开启「显示模型名称」和标题显示时，本机会话、Bot 主会话和提供模型字段的远程会话会在空间允许时显示模型。Pulse 过滤路径、网址、邮箱、疑似凭据和非法字符，去掉提供商前缀，保留最后一个斜杠后的原始模型名，包括大小写、日期和所有版本后缀。自定义模型名称仍可能包含内部信息，分享屏幕时可关闭模型显示。
- 「显示会话标题与活动详情」会一并允许显示审批卡。只有同时开启「展开时预览脱敏回复」时，插件才在同步时读取每个列出会话的最近一轮，过滤敏感内容后最多保留 64 个 UTF-16 代码单元。标题、活动详情、命令和路径可能包含工作内容，过滤也可能遗漏隐私，投屏前请关闭标题。
- 要转达命令审批，请在 Kettu 中将权限通知发往「Windows Pulse · 本机命令审批」频道。Kettu 0.1.101 仅对普通会话中可直接允许一次的短单步请求在 `channel.notice` 下发 `request`（多步/超长命令、非命令授权、问答/计划卡、`bot_work`/工作流/定时任务等待均不下发可答复 `request`）。Pulse 仅接受宿主转发的完整单步 `execute` 请求（最多 20 条路径，单路径上限 512 字符；标题含多余空格、路径、链接或敏感词时仅清理/置空展示标题而不误丢合规请求），直接提供「拒绝」「允许一次」及打开 Kettu 入口，不提供始终允许、不自动批准。请求身份（`request.id` + 一次性令牌）与会话归属分离：未携带经核验会话标识时按通知自带「会话标题」展示，不谎称已验证会话，也不凭标题或活跃状态猜测归属；无涉及路径时隐藏整个路径区块。点击行内待处理按钮时，仅在存在与该行唯一核验匹配的卡片时打开对应审批卡，否则在胶囊内给出可见说明并优先尝试定位该会话（子会话不可独立打开时尝试定位准确父会话），后续到达的本行核验卡保持可达且不会抢开无关卡片；有效无归属通知仍可从顶部「待审批」全局入口或托盘菜单打开。
- 每条请求从首次收到起最多有效 5 分钟，只能允许一次或拒绝。插件在内存保留 64 张卡，每批最多显示 8 张。队列满时另存最多 256 条摘要，需宿主重投原通知才能补入。在插件设置中关闭标题会清除待处理卡。仅在托盘关闭时，审批卡仍显示命令和路径。冲突、过期、重复、疑似截断或含敏感字段的请求请回 Kettu 核实。答复失败不会自动重试。

The local Windows capsule shows session titles and activity details by default. The expanded session list is on by default. Reply previews are off. Hide titles in plugin settings or the Windows system tray. Turning titles off in plugin settings also clears pending approval cards. The tray switch alone leaves commands and paths visible on approval cards.

| 权限 | 用途 |
| --- | --- |
| `sessions.summary` | 列出最多 50 个会话，接收状态、计划及结束事件 |
| `sessions.content` | 允许宿主提供活动详情与通知内容，按设置读取回复 |
| `workspace.read` | 读取 Bot 摘要，按主会话和父链归组 |
| `bots.manage` | 仅调用只读 `read_bot_work` 获取本机活跃及最近结束工作与复用项目会话的关联 ID 与轮次时间，用于将任务归入对应 Bot 分组；不修改 Bot，不保存或转发提示词、回复摘要与正文 |
| `remote.hosts` | 读取已配对主机的名称、平台和在线状态 |
| `requests.answer` | 向 Kettu 转达一次允许或拒绝 |
| `native` | 自动启动本机程序，通过标准输入输出收发消息 |

## 开发与发版

1. 手动运行 `pulse-build.yml` 可单独验证构建。推送 `kettu-pulse-v*` 标签时，工作流自动运行插件测试、Windows x64 构建与真实清单自检，并为 EXE 生成 GitHub 构建证明（attestation）。`gh attestation verify` 验证通过后才上传构建产物。
2. 标签构建的独立发布任务下载同一产物，复核 SHA-256 和字节数，创建 Release 或覆盖同名 EXE。重新运行同一标签前请确认是否允许覆盖已发布资产。
3. 从发布任务摘要复制 `url`、`sha256`、`size` 到 `native.programs[0]`，核对 `version` 与 `homepage` 对应同一标签，再运行 `node --test plugins/kettu-pulse/main.test.js`。本地构建的哈希不能替代 CI 资产哈希。

正式发布的插件包（ZIP 根目录直接为 `plugin.json`，**不含 `bin/` 目录**）不内嵌可执行文件；`native.programs[0]` 声明同仓库 `kettu-pulse-v1.5.0` Release 独立资产 `KettuPulse.exe` 的 `url`、64 位小写十六进制 `sha256` 和字节数 `size`（保留 `platform: "win32"`、`arch: "x64"`，不带 `path`），由 Kettu 安装并启用插件时自动下载、校验并托管运行（GitHub 发布不代表 Kettu 社区市场已上线）。

从源码本地开发调试时，可先编译 Windows 伴随程序并放到本目录 `./bin/KettuPulse.exe`，再在本地临时将 `native.programs[0]` 改为 `{ "platform": "win32", "arch": "x64", "path": "./bin/KettuPulse.exe" }` 供本地目录加载与重载。含 `path` 的清单仅用于本地开发，不要用于 GitHub 安装或发布。

托盘菜单支持打开 Kettu、查看命令审批、展开当前会话、固定展开、临时避让（10 秒）、本机标题隐私开关（保存在 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`）、演示通知（9 秒）、问题反馈与「停止灵动岛」。托盘里的「停止灵动岛」仅停止原生伴随进程。在 Kettu 搜索框执行「启动 Kettu Pulse 灵动岛」即可重新启动。要彻底停用，请在 Kettu 插件页关闭 Kettu Pulse 总开关。

从 1.4 升级前请先处理未决请求并退出旧版托盘（共用 `Local\KettuPulse.Desktop.v1` 互斥体）；回退时先在 Kettu 停用/卸载 1.5.0 再恢复备份的 1.4.0。

`kettu-pulse-stdio-v1` 使用无 BOM 的 UTF-8，每行一个 JSON 值，单条最多 1 MB。由宿主负责序列化和分行。程序发出协议版本 1 的 `ready` 后，插件立即发送完整 `sync`。会话和工作区事件在 80 毫秒窗口内合并，设置变更立即同步。最近 12 条结束记录仅保存在内存。托盘退出会发送 `close`，由插件调用 `native.stop`。同步帧超过 900,000 字节时，依次清空预览、减少较早的结束记录、缩短描述，保留审批原文。进程退出后等待新的 `ready`。协议不匹配时发送 `shutdown`。程序提交 `approval_decision` 后通过 `approval_result` 确认结果。

在本目录运行 `node --test` 即可使用模拟宿主和虚拟时钟验证脚本，无需启动桌面程序。

## English

Kettu 0.1.109 starts the Windows x64 companion automatically. Pulse sends session progress, Bot groups, host summaries and recent outcomes to that local process over standard input and output. Session titles, activity details and forwarded approval cards are shown by default (`showTitles: true`) and can be hidden in plugin settings or the Windows system tray (`%LOCALAPPDATA%\KettuPulse\show-titles.txt`; turning titles off in plugin settings also clears pending approval cards, while the tray switch alone leaves commands and paths visible on approval cards). Reply previews are off by default (`preview: false`) and require both title sharing and previews. Filtering can miss sensitive content. Turn title sharing off before presenting. `bots.manage` is used strictly for read-only `read_bot_work` lookups so active and recently finished local sessions reused by a Bot group under that Bot; prompts, summaries and titles from work requests are never stored or forwarded.

Route permission notifications to the Pulse channel to review eligible single-step `execute` commands. Pulse validates each forwarded request by ID and one-time token and offers **Allow once**, **Deny**, and an entry to open Kettu—never "always allow" or auto-approval. Request identity is kept separate from session attribution: without a verified session ID from the host, Pulse displays the notice title as the session title without claiming verified session ownership, and hides the path block when empty. Inline wait buttons open a verified card only on an exact unique local match; otherwise they show an in-capsule explanation and attempt to locate the session (or its parent session when a sub-session cannot open directly).

The release plugin ZIP contains `plugin.json` at its root with no embedded `bin/` folder. Instead, `native.programs` declares the standalone `KettuPulse.exe` asset from the `kettu-pulse-v1.5.0` GitHub Release of this repository (`url`, lowercase 64-hex `sha256`, and `size` in bytes, without `path`), which Kettu downloads, verifies, and manages automatically. GitHub releases do not imply Kettu Marketplace availability. For local folder debugging from source, temporarily replace `url`/`sha256`/`size` with `"path": "./bin/KettuPulse.exe"` (never publish a manifest with `path`). When upgrading from 1.4, exit the old tray app first (`Local\KettuPulse.Desktop.v1` mutex) and disable/remove the 1.4 plugin; to roll back, disable/uninstall 1.5.0 first and restore your 1.4.0 backup. Run `node --test` here for sandbox tests without a desktop process.
