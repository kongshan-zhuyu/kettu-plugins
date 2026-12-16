# Kettu Pulse 1.1.3 · Windows 伴随程序

在 Windows 灵动岛查看 Kettu 多会话进度和审批提醒。点击浮条返回 Kettu，再进入原会话手动处理。市场插件只提供 19 项设置，不含 EXE。

**已有用户请同时更新插件和 EXE。** 从托盘退出旧程序，备份后沿原来源更新插件，校验并手动启动 [KettuPulse.exe 1.1.3](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse.exe)。社区版要求两端版本匹配。仅更新一端会暂停显示。原绑定仍与条目和发布者相符时无需重复绑定。

支持 Windows 10（1703 及以上）或 Windows 11 x64，需 .NET Framework 4.8。按 Kettu 0.1.73、0.1.74 的内部 v1 状态格式适配，其他宿主版本需重新验证。EXE 以普通用户权限运行，使用 WPF，不需要管理员权限。

![模拟预览，从上到下是贴顶简条、运行详情、含其他会话的授权请求和本轮结束提醒](preview.png)

## 问题反馈与建议

右键灵动岛或托盘图标，选择「问题反馈与建议」，即可在 GitHub 上提交 Bug、功能建议或使用体验。如果程序无法启动，可直接打开[反馈页面](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)。

## 如何区分多个 Codex 会话

悬停展开后，即使多个会话使用相同的模型，也能通过 `Codex #1`、`Codex #2` 等编号区分。等待审批的会话移到首位时保留原编号。编号只在本次运行中跟随活动会话，重启或会话结束后可能重新分配。

**标题默认隐藏。** 右键托盘狐狸图标，勾选「展开时显示本机会话标题」。这是独立的本机偏好，已保存的选择会沿用。展开时，标题出现在编号后，智能体名称移到下一行。远程、无标题或无法匹配的会话仍显示智能体名称。列表只列活动会话，未读数单独统计。下图为三个虚构会话。

![模拟预览，三个 Codex 会话分别显示编号、标题、模型和计划进度](title-preview.png)

开启后，浮条展开时（包括自动展开提醒）按本机会话 ID 从 `%APPDATA%\Kettu\state\sessions.json`（v1，上限 4 MiB）匹配标题。收起、关闭选项或停用插件后清除标题缓存。仅将开关值记在 `%LOCALAPPDATA%\KettuPulse\show-titles.txt`，不保存或上传标题。程序会过滤部分链接、路径和敏感格式，标题仍可能含有工作内容。投屏前请取消勾选。如提示保存失败，本次运行会隐藏标题，重启后请再次核对开关。

## 首次安装

1. 打开作者的 [1.1.3 发布页](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3)，核对[仓库](https://github.com/kongshan-zhuyu/kettu-plugins)和标签 `kettu-pulse-v1.1.3`。选择社区安装时，核对发布页的条目 ID、发布者和插件标识。若仍在审核或缺少绑定行，请等待上架。
2. 在 Kettu 市场安装并启用 1.1.3 社区插件，或导入并启用 [GitHub 插件目录](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse)。只安装一个来源，即便其他副本已停用也可能导致冲突。
3. 下载 [KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse.exe) 或 [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse-1.1.3-windows-x64.zip)，同时下载 [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/SHA256SUMS.txt)。在下载目录打开 PowerShell 核对文件。使用 ZIP 时，先将第一行的文件名换成 ZIP 文件名，核对后解压，再在解压目录核对 EXE。

```powershell
Get-FileHash -LiteralPath .\KettuPulse.exe -Algorithm SHA256 | Select-Object -ExpandProperty Hash
Get-Content -LiteralPath .\SHA256SUMS.txt
Get-AuthenticodeSignature -LiteralPath .\KettuPulse.exe | Select-Object -ExpandProperty Status
```

**此版本未加 Windows 数字签名**（`NotSigned`）。SHA256 应与校验文件中对应的 64 位十六进制值一致。校验值不能证明发布者身份。若来源存疑、校验失败或系统阻止运行，请停止安装，勿关闭安全防护。

将通过校验的 EXE 放到固定目录，例如 `%LOCALAPPDATA%\Programs\KettuPulse\`，双击启动。同一 Windows 会话内多余实例会退出。市场不会自动安装或更新这个程序。

### 社区用户首次绑定

1. 只从上述作者发布页正文复制整行 `kettu:<条目ID> @<发布者>/kettu-pulse`。此处尖括号内是占位说明。请勿使用评论或同名插件提供的信息。
2. 右键通知区域的狐狸图标，选择「绑定社区来源…」，粘贴后点击「核对来源」。对照发布页再次确认 ID 和发布者，选择「是」。
3. 保持 Kettu 运行，右键托盘选择「演示通知（9 秒）」。更改尺寸后再次演示。停用插件后约一秒内应清屏并暂停，启用后可以再次演示。空闲时默认隐藏。

**GitHub 和旧本地安装无需绑定**，从第 3 步验证即可。若演示不可用，请检查市场是否只有一个安装、版本和启用状态是否正确。绑定文件损坏时可以「解绑社区来源」后重新绑定。切勿编辑 Kettu 状态文件。

## 设置和交互

- 默认在主屏顶部居中显示标准药丸。市场可选贴顶刘海、大小、不透明度和水平位置。底部始终显示药丸。定位以屏幕工作区为准，避开任务栏。可跟随指针或前台窗口所在屏幕。屏幕不可用时回到主屏，位置随工作区和缩放自动重算。
- 默认空闲隐藏，关闭后可在 Kettu 在线且快照有效时显示空闲简条。「仅在待处理或结束时显示」会隐藏运行和空闲状态。启用全屏隐藏后，当前台应用覆盖浮条所在整块屏幕时隐藏浮条并静音。全屏按窗口边界判断。
- 绿色表示运行。悬停展开，或右键托盘选择「展开当前会话」。即使关闭悬停和多会话列表，仍可从托盘查看单卡详情。待处理提醒开启时，手动展开也会优先显示请求。开启多会话列表时，其他会话每页最多四条，点击左右箭头翻页。可分别隐藏模型、估算时长、计划计数、本机或远程来源以及多会话列表。时长来自快照开始时间，可能包含等待时间。
- 琥珀色表示需要处理。待处理提醒默认优先展开 6 秒，也可选择 3 或 10 秒，收起后保留简条。部分工作流请求只有待处理总数，没有对应会话行，此时只提示前往 Kettu 查看。关掉待处理提醒后，普通视图仍反映真实等待状态，不再自动展开或响铃。点击浮条或双击托盘图标回到正在运行的 Kettu，在原会话中手动处理。
- 蓝色表示活动项从在线主机的快照里消失。取消、出错或归档也可能触发，具体结果请查看原会话。主机离线不会触发结束提示。声音默认关闭，打开后新提醒使用 Windows 系统提示音。
- 托盘可临时切换仅提醒、顶部或底部、水平位置，直到对应市场值变化、插件重新启用或程序重启。9 秒演示使用模拟会话，真实待处理优先。
- 「登录时启动（当前用户）」默认关闭。主动勾选后，在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 写入名为 `KettuPulse` 的带引号 EXE 路径。再次点击可删除匹配的启动项，其他路径占用同名项时不会覆盖。更换安装路径或移除程序前请先取消勾选。市场停用不会改变用户的登录启动选择。

## 数据和限制

程序检查当前 Windows 会话中的 Kettu 进程、窗口及显示器信息。点击浮条时会尝试唤起正在运行的 Kettu。仅在用户确认后，程序将社区绑定行以 JSON 字符串保存到 `%LOCALAPPDATA%\KettuPulse\market-binding.json`。解绑删除该文件，保留市场设置。程序离线核对来源，信任依据是你核对过的发布页和本机文件，不能防范本机同权限进程篡改。

| 来源 | 识别条件 |
| --- | --- |
| 社区 | 已绑定的 10 位小写 Base32 条目 ID、`@发布者/kettu-pulse`、非开发安装、条目修订号和插件版本均为 1.1.3。安装键与记录 ID 必须同为 `p` 加 `kettu:<条目ID>` 的 UTF-8 SHA256 前 12 位小写十六进制。 |
| GitHub | 作者仓库 `main` 分支的 `plugins/kettu-pulse` 目录 URL 和对应安装 ID。 |
| 旧本地安装 | 仅 `%LOCALAPPDATA%\Programs\KettuPulse\plugin` 与对应安装 ID。 |

程序以只读方式访问 `%APPDATA%\Kettu\state\` 下的 v1 文件。对 `kettu-plugins.json`（上限 4 MiB）核对来源、安装 ID 和插件名，兼容 1.0.0 的固定本机目录及旧设置。未保存的设置使用清单默认值。显式空值、错误类型或未知选项会暂停显示，可在市场重新选择有效值。插件停用、卸载、多来源并存或配置读取失败时清屏并停止读取任务，保留托盘和开关轮询。恢复唯一有效安装并启用后自动重新读取。

启用且检测到 Kettu 运行时才读取 `island-snapshot.json`（上限 2 MiB）。检查每台主机与全局的运行、待处理、未读计数，缺失或不一致的快照不会触发结束提示或提示音。主卡和列表仅显示可识别的模型基础名称、常见变体和符合格式的日期，省略未知后缀和私人别名。浮条不单独展示项目名、主机名、会话 ID 或原始活动文本。自定义标题可能含有这些信息，投屏前请关闭标题。程序不记录快照或上传数据。文件结构和安装 ID 算法属于内部实现，Kettu 升级后需要复查。

v1 缺少可靠的工具调用开始时间和结果，不能用任务时长或文件时间判断卡住或成败。当前接口也不支持通知接管、配对管理、更新和额度预警、步骤正文、子智能体明细、定位或新建会话、直接审批。

## 更新、回滚与移除

- **更新**。记下设置。如需换路径，先取消登录自启。右键托盘选择「退出 Kettu Pulse」，确认进程退出，备份旧 EXE 及校验信息。沿原来源更新插件，校验同版 EXE 后替换并启动，按发布说明核对绑定和演示。
- **回滚**。先退出程序并停用插件，恢复原来源的配套插件和校验过的 EXE，再启用并测试。1.1.0 及更早的 EXE 不支持社区绑定，1.0.0 只读取仅提醒和底部显示。无法恢复匹配的版本时请保持停用。
- **卸载**。先取消登录自启，选择「解绑社区来源」，然后退出托盘程序。在市场卸载插件，再删除 EXE 和自己创建的快捷方式。无需删除 Kettu 的状态目录。

## 编译与检查

在仓库根目录运行以下命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\windows\kettu-pulse\build.ps1
```

脚本使用系统自带的 64 位 C# 编译器，嵌入逐显示器 DPI 声明并检查 AMD64 架构、程序集、文件与 Win32 清单版本，再把仓库内的市场清单传给测试，逐项核对版本、默认值和可选值。输出位于 `windows\kettu-pulse\out\`，包含 EXE、应用清单、`checks.txt` 和模拟渲染图 `preview.png`、`list-preview.png`、`title-preview.png`。

单独复测时在输出目录执行 `.\KettuPulse.exe --test ..\..\..\plugins\kettu-pulse\plugin.json`。省略清单路径可只测桌面端。报告和模拟预览图会覆盖当前工作目录下的同名文件。

检查使用临时插件记录、标题索引、偏好文件和合成快照，覆盖社区绑定、版本升级、解绑、错绑与冒名、多来源冲突、禁用、卸载、损坏数据、旧设置、模型名称与隐私、暂停与恢复、并发会话、待处理优先级、提醒时长、全屏判断、屏幕回退和缩放。测试点击托盘菜单项，逐像素比对关闭标题后的画面与默认隐藏画面，并验证写入失败时的隐藏行为。测试会在当前桌面的各个显示器间移动完全透明且不激活的窗口，核对实际 DPI、窗口和绘制区域。无需联网或启动 Kettu，不读真实任务，不显示托盘，不播放声音，不更改登录启动项。

## 许可

本项目的自有代码和模拟预览采用 [MIT 许可证](../../LICENSE)。Kettu Pulse 是独立社区项目，未捆绑官方 macOS 实现。
