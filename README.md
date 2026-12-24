# Kettu Pulse 1.5.0

在 Windows 桌面灵动岛查看 Kettu 会话进度、Bot 分组、计划进度、最近结束历史与本机命令审批。面向 **Kettu 0.1.98 及以上**（已在 Kettu 0.1.101 实测），采用 Kettu 原生托管模式自动运行配套 Windows x64 程序。

> **发布状态说明**：GitHub Release 分发供本地或 GitHub 导入验证，**不代表 Kettu 社区市场已上线 1.5.0**。若之前使用 1.4.0 社区版或独立程序，请先阅读下方升级与回退说明。

**[1.5.0 发布页](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.5.0)** · [独立资产 KettuPulse.exe · Windows x64](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.0/KettuPulse.exe) · [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.0/SHA256SUMS.txt) · [更新日志](CHANGELOG.md) · [插件详细说明](plugins/kettu-pulse/README.md) · [Windows 编译与验证](windows/kettu-pulse/README.md) · [English](plugins/kettu-pulse/README.md#english)

## 1.5.0 托管模式（与 1.4 独立版不同）

- **自动下载、校验并托管运行**：1.5.0 使用 Kettu 的 `native.programs` 机制与 `kettu-pulse-stdio-v1` 标准输入输出管道（UTF-8 无 BOM、LF 分帧）。安装插件并授权后，Kettu 会按 `plugin.json` 中声明的同仓库 `kettu-pulse-v1.5.0/KettuPulse.exe` 下载地址、SHA-256 与字节大小自动拉取、校验并托管启动 `KettuPulse.exe`（每次启动前都会重新核对文件一致性）。
- **无需手动运行或配对**：不再需要单独双击常驻 EXE，也不再需要复制本机连接地址或手动配对。直接手动双击 1.5.0 的 `KettuPulse.exe` 只会提示由 Kettu 自动托管并退出。
- **与旧版协议不互通**：1.4.x 独立程序无法接收 1.5.0 插件消息，且两个版本共用 `Local\KettuPulse.Desktop.v1` 单实例互斥体，升级前请先退出旧版托盘。

## 发布包结构、安装目录与本地调试

需要 Windows 10（1703 及以上）或 Windows 11 的 x64 系统、.NET Framework 4.8 和 Kettu 0.1.98+。

- **正式插件包与独立 EXE 资产**：
  - 正式插件 ZIP 的**根目录直接为 `plugin.json`**（包含 `main.js`、`README.md`、`LICENSE`、`assets/` 等，**不含内嵌 `bin/` 目录**）。
  - Windows 伴随程序 `KettuPulse.exe` 作为同仓库 `kettu-pulse-v1.5.0` Release 的独立资产发布（由 GitHub Actions `windows-2022` 构建并附带构建来源证明），由 Kettu 按清单自动下载与校验。本项目构建的 EXE 未加 Windows 数字签名（`NotSigned`），可通过 `SHA256SUMS.txt` 或 `gh attestation verify KettuPulse.exe --repo kongshan-zhuyu/kettu-plugins` 核实来源与一致性。
- **安装方式与目录**：
  - 可将正式插件 ZIP 解压到固定目录（不要留在临时下载目录），例如 `%LOCALAPPDATA%\Programs\KettuPulse\plugin`（确认 `plugin.json` 直接位于该目录根下），再在 Kettu 中从该本地目录导入插件；或在 Kettu 中通过 GitHub 导入本仓库的 `plugins/kettu-pulse` 目录。审阅并授予所需权限后启用，Kettu 会自动从同仓库 Release 下载校验 `KettuPulse.exe` 并启动灵动岛。
  - 请勿向 Kettu 管理的程序目录内写入额外文件；托盘标题隐私偏好独立保存在 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`。
- **开发者本地 `path` 调试**：
  - 从源码本地开发调试时，可先运行 `windows/kettu-pulse/build.ps1` 编译并将产物复制到 `plugins/kettu-pulse/bin/KettuPulse.exe`，然后**仅在本地工作区**将 `plugins/kettu-pulse/plugin.json` 的 `native.programs[0]` 临时替换为 `{ "platform": "win32", "arch": "x64", "path": "./bin/KettuPulse.exe" }`，在 Kettu 中添加本地插件目录并按需重载。含 `path` 的清单仅用于本地开发，不可用于 GitHub 安装或社区市场发布。

## 从 1.4 升级与回退

- **从 1.4 升级到 1.5.0**：
  1. 先在 Kettu 主窗口处理完所有未决审批请求。
  2. 右键退出正在运行的 1.4 Windows 托盘程序（避免与 1.5 共用的 `Local\KettuPulse.Desktop.v1` 互斥体冲突）。
  3. 备份原有插件目录及旧版 `KettuPulse.exe`，在 Kettu 中停用或移除 1.4 旧版插件。
  4. 按上方说明导入 1.5.0 插件并审阅新增权限（`workspace.read`、`bots.manage`、`remote.hosts`、`native`），确认 Kettu 自动下载校验并启动 1.5.0 托盘与灵动岛。
- **回退到 1.4.0**：
  1. 在 Kettu 中停用或卸载 1.5.0 插件，确认托管的 `KettuPulse.exe` 进程已退出。
  2. 恢复先前备份的 1.4.0 插件与 1.4.0 独立 `KettuPulse.exe`（`%LOCALAPPDATA%\KettuPulse\` 下的旧配置与偏好文件不受影响）。

## 功能交互与托盘用途

- **胶囊与贴顶刘海**：提供悬浮药丸与贴顶刘海样式，支持经典黑、流光和极简光带外观，采用固定透明画布承载无闪烁展开/收起过渡；贴顶刘海保留顶部唯一一对凹弧外撇圆肩与 96 DPI 纯模糊柔和投影。
- **悬停、滚动与空闲唤醒**：收起态默认鼠标穿透；悬停约 180ms 展开、移出约 400ms 收起，空闲隐藏后在边缘停留约 0.2 秒可唤醒查看最近会话；多会话列表支持画布内滚轮滚动。
- **Bot 分组与历史三区**：支持 Bot 主会话、子任务及本机复用项目会话树形归组与独立折叠；最近 3 条、查看更早和运行中「最近结束」区均延续 Bot 树形结构与准确跳转，并支持「返回最近」。
- **系统托盘菜单**：提供状态摘要、「打开 Kettu」、「查看命令审批（N 待处理）」、「展开当前会话」、「固定展开」、「临时避让（10 秒）」、「允许显示标题和预览」（写入 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`）、「演示通知（9 秒）」、「问题反馈与建议」及「退出 Kettu Pulse」；双击托盘图标可唤起 Kettu 主窗口。

## 隐私与权限

- **默认可见性**：本机灵动岛**默认显示会话标题与活动详情**（`showTitles: true`，并一并允许显示转发的命令审批卡），**默认展开多会话列表**（`showSessions: true`），**默认关闭回复预览**（`preview: false`）。
- **两层关闭开关**：
  - 在 **Kettu 插件设置**中关闭「显示会话标题与活动详情」：隐藏标题、计划步骤、活动标题与参数、回复预览、最近结束标题和通知正文，并**立即清除待处理审批卡**。
  - 仅在 **Windows 托盘**关闭「允许显示标题和预览」：隐藏标题、步骤、预览与通知正文，但**审批卡仍保留命令与路径**以便核对。
- **回复预览与隐私提醒**：仅在同时开启标题与回复预览时，插件才按需读取列出会话最近一轮回复并过滤敏感字段、截断至最多 64 个 UTF-16 代码单元。过滤可能遗漏敏感内容，**投屏或录屏前建议关闭标题显示**。
- **权限说明**：`sessions.summary`（会话列表与状态/计划/结束事件）、`sessions.content`（活动详情、通知内容与可选回复预览）、`workspace.read`（Bot 摘要）、`bots.manage`（仅只读调用 `read_bot_work` 获取本机活跃/最近结束任务与复用项目会话的关联 ID 和轮次时间，不修改 Bot，不保存或转发提示词、摘要与正文）、`remote.hosts`（配对主机名称与在线状态）、`requests.answer`（转达单次允许或拒绝）、`native`（自动下载校验并托管运行本机程序，经 stdio 通信）。

## 命令审批与限制

- **频道配置**：要接收命令审批卡，需在 Kettu 中将权限通知路由至「Windows Pulse · 本机命令审批」频道。
- **宿主下发边界**：Kettu 0.1.101 仅对普通会话中可直接允许一次的短单步请求在 `channel.notice` 下发可答复 `request`；多步或超长命令、非命令授权、问答/计划卡、`bot_work`/工作流/定时任务等待均不下发可答复 `request`。
- **支持范围与防误触**：Pulse 仅接受宿主转发的完整单步 `execute` 请求（最多 20 条路径、单路径上限 512 字符），提供「拒绝」「允许一次」及打开 Kettu 入口，**绝不提供始终允许，绝不自动批准**；换卡或内容变化后强制 300ms 武装、要求同一非聚焦按钮左键按下并松开、拦截键盘 `Enter`/`Space`，答复失败不会自动重试。
- **请求身份与会话归属分离**：每条请求按 `request.id` + 一次性 48 位十六进制令牌校验，自首次收到起最多有效 **5 分钟**（内存最多 64 张卡，每批显示 8 张，溢出保留最多 256 条指纹）。未携带宿主核验 `sessionId` 时仅展示通知自带标题，绝不凭同名或活跃状态猜归属，空路径时隐藏路径区块。
- **行内分流与无卡反馈**：等待中的子会话、独立会话与 Bot 主会话均带琥珀高亮和行内「去处理 / 去审批」按钮。点击时仅在存在与该行唯一核验匹配的本机卡片时打开该精确审批卡；否则绝不错开他卡，而是在胶囊内打开无允许/拒绝按钮的说明抽屉（抽屉变矮后不因静止光标被动关闭，支持返回/`Esc`/外部点击关闭）并优先尝试定位该会话（子会话不可独立打开时尝试定位准确父会话），后续迟到的本行核验卡保持可达且不抢错卡；有效无归属通知仍可从顶部「待审批」全局入口或托盘菜单打开。冲突、过期、疑似截断或含敏感字段的请求请回 Kettu 主窗口核实。

![模拟数据展示多会话、通知和独立审批卡](pulse-guide.png)

## 源码与许可

- [插件目录](plugins/kettu-pulse/)包含 `plugin.json`、`main.js`、`main.test.js`、说明文档、图标和许可（不含提交到仓库的 EXE，运行 `node --test` 可在模拟宿主下验证）。
- [Windows 目录](windows/kettu-pulse/)包含 WPF 伴随程序源码、`build.ps1` 与离线验证套件（运行 `build.ps1` 编译并执行全量 `--test` 离屏检查）。
- [构建工作流](.github/workflows/pulse-build.yml)在 `windows-2022` 运行 JS 测试、`build.ps1` 离屏验证，并为 `KettuPulse.exe` 生成 GitHub 构建来源证明（attestation）。
- 仓库通过 `.gitignore` 逐项放行受控源码与模拟预览图，不提交本机状态、日志或构建产物。

本仓库自有代码、文档、脉冲图标与模拟图采用 [MIT 许可证](LICENSE)。问题与建议请前往 [Issues](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)。

Kettu Pulse 是独立社区项目。Kettu 及其 macOS 官方实现的代码和素材未随本项目分发，官方项目的 AGPL-3.0 许可不在本仓库的 MIT 授权范围内。Windows、.NET Framework 和 WPF 由运行环境提供。文中产品名、商标归各自权利人所有。
