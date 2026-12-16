# Kettu Pulse 1.1.3

在 Windows 灵动岛查看 Kettu 正在做什么、计划走到哪一步、是否需要你确认。将鼠标停在悬浮条上可展开多个会话。点击悬浮条返回 Kettu，审批仍由你在原会话中完成。

**[下载 KettuPulse.exe · Windows x64](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse.exe)** · [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse-1.1.3-windows-x64.zip) · [下载 SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/SHA256SUMS.txt) · [1.1.3 发布页与社区绑定信息](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3) · [仓库](https://github.com/kongshan-zhuyu/kettu-plugins) · [English setup](#english-setup)

> Kettu 市场只提供 19 项设置，不能分发、启动、更新或移除 EXE。请手动下载并运行同版本的 Windows 伴随程序。**已有用户请沿用原来源，将插件和 EXE 都更新到 1.1.3**，详见[更新与回退](#更新与回退)。不要重复安装。

**1.1.3 新增反馈入口。** 右键灵动岛或托盘图标，选择「[问题反馈与建议](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)」，即可在 GitHub 上提交 Bug、功能建议或使用体验。

<details>
<summary>查看安装示意图（以 1.1.2 为例）</summary>

![社区安装示意图。先启用设置插件，再校验和启动程序，最后绑定社区来源。图中会话均为模拟数据。](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.1.3/pulse-guide.png)

</details>

## 区分多个会话

多个活动会话用稳定编号区分。编号随活动会话保留，方便在列表换序后找到同一项。标题默认隐藏。右键托盘图标，勾选「展开时显示本机会话标题」，再将鼠标停在灵动岛上查看。该开关独立于市场设置。远程、无标题或无法匹配的会话显示智能体名称。标题可能包含工作内容，投屏前建议取消勾选。

| 运行、待处理与结束提醒 | 展开后显示本机会话标题 |
| --- | --- |
| ![模拟进度和审批请求](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.1.3/windows/kettu-pulse/preview.png) | ![模拟的会话编号和虚构标题](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.1.3/windows/kettu-pulse/title-preview.png) |

## 首次安装

> 安装失败时，可直接打开 **[问题反馈与建议](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)**，无需启动 Kettu Pulse。

需要 Windows 10（1703 及以上）或 Windows 11 的 x64 系统、.NET Framework 4.8 和 Kettu 桌面端。适配依据是 Kettu 0.1.73、0.1.74 的内部 v1 状态格式。宿主更新可能改变安装标识或快照格式，其他版本尚未确认兼容。

### 1. 选择一个插件来源

- **社区市场**。先打开上方作者的 1.1.3 发布页，找到以 `kettu:` 开头、以 `/kettu-pulse` 结尾的绑定行。核对发布者与条目标识，在 Kettu 市场安装并启用对应的 Kettu Pulse 1.1.3。若仍在审核、缺少绑定行或信息不符，请等待或选择下方 GitHub 方式。不要仅凭名称或图标安装。
- **GitHub**。在 Kettu 市场通过 GitHub 导入[作者的插件目录](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse)，核对版本后启用。只导入该目录。使用此来源可以跳过第 3 步。

### 2. 校验并手动启动

下载上方的 EXE 或便携 ZIP，再将 `SHA256SUMS.txt` 放到同一目录。若选择 ZIP，请先运行 `Get-FileHash -Algorithm SHA256 -LiteralPath .\KettuPulse-1.1.3-windows-x64.zip`，与校验文件中 ZIP 对应的值核对。相符后再解压，将校验文件放到解压出的 EXE 旁。确认发布仓库为 `kongshan-zhuyu/kettu-plugins`，标签为 `kettu-pulse-v1.1.3`。在下载目录打开 PowerShell，运行以下只读命令。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\KettuPulse.exe | Select-Object -ExpandProperty Hash
Get-Content -LiteralPath .\SHA256SUMS.txt
Get-AuthenticodeSignature -FilePath .\KettuPulse.exe | Select-Object -ExpandProperty Status
```

第一行输出的 64 位十六进制值应与校验文件中 `KettuPulse.exe` 对应的 SHA256 完全相同，大小写不影响结果。**本项目构建的 EXE 未加 Windows 数字签名**（`NotSigned`），系统可能提示发布者未知。校验值只能验证文件一致性，不能证明发布者身份。来源存疑、校验不符或系统阻止运行时请停止，勿关闭安全防护。也可[审阅源码并自行编译](https://github.com/kongshan-zhuyu/kettu-plugins/tree/kettu-pulse-v1.1.3/windows/kettu-pulse)。

将校验通过的文件放入固定目录，例如在资源管理器地址栏输入 `%LOCALAPPDATA%\Programs`，新建 `KettuPulse` 文件夹并把 EXE 放进去。双击启动，无需管理员权限。在任务栏通知区域找到 Kettu Pulse，必要时展开隐藏图标。

### 3. 绑定社区来源

首次使用社区版需要这一步。升级后原绑定仍有效时，核对无误即可跳过。**只从上方作者的 1.1.3 发布页复制完整绑定行**，保留条目标识与发布者之间的空格。不要使用评论里的内容、示例值或其他同名插件提供的信息。

1. 右键托盘图标，选择「绑定社区来源…」。
2. 粘贴整行，点击「核对来源」。
3. 将确认框中的条目和发布者与发布页逐字核对。完全一致时选择「是」保存。

程序在本机核对社区条目标识、安装记录、发布者、插件名、启用状态和版本。社区插件和 EXE 必须同为 1.1.3，版本不匹配时暂停显示。需要换来源时，先在托盘选择「解绑社区来源」，再移除旧来源。不要编辑 Kettu 状态文件。

### 4. 验证悬浮条

保持 Kettu 运行，右键托盘选择「演示通知（9 秒）」。在「市场 → 已安装 → Kettu Pulse」更改尺寸，再次演示，核对效果。空闲时悬浮条默认隐藏，真实待处理请求优先显示。

| 看到的现象 | 建议检查 |
| --- | --- |
| 只有托盘图标，演示不可用 | 检查插件是否启用、两端版本是否匹配、社区来源是否已绑定。若有多个来源，记下设置后移除多余条目，仅停用副本可能仍有冲突。 |
| 演示正常，平时不显示 | 确认 Kettu 正在运行且有活动会话，检查「空闲时隐藏」「仅在待处理或结束时显示」及全屏隐藏设置。 |
| 提示本轮结束，但任务未成功 | 在线主机的活动列表不再包含该会话就可能触发提醒，取消、报错或归档也可能触发。回到原会话核实结果。 |

## 让悬浮条适合你的桌面

- **外观与位置**。默认在主屏顶部居中显示标准药丸。可选贴顶刘海、三种尺寸、100% / 85% / 70% 不透明度，靠左、居中或靠右，也可跟随指针或前台窗口所在屏幕。底部始终显示药丸。
- **展开与隐藏**。默认悬停展开，自动收起时间可选 3、6（默认）或 10 秒。关闭悬停后仍能从托盘选择「展开当前会话」。启用全屏隐藏后，覆盖所在屏幕的全屏窗口会让悬浮条隐藏并静音。
- **提醒**。待处理与本轮结束提醒默认开启，声音默认关闭。待处理请求优先展开，收起后仍有简短提示。部分工作流只提供待处理总数。点击可返回 Kettu，不能自动定位会话或代为批准。
- **会话信息**。模型、估算时长、计划计数、本机或远程来源、多会话列表均可单独关闭。时长可能包含等待时间，无法据此判断工具是否卡住。投屏前建议按需隐藏这些信息。

## 权限与隐私

市场包没有脚本、服务或额外权限。EXE 以当前用户权限运行，检查本机 Kettu 进程、窗口及显示器信息，以只读方式访问 Kettu 状态目录。

| 文件 | 用途 |
| --- | --- |
| `kettu-plugins.json` | 定期检查来源、启用状态和设置。停用、卸载、配置无效或来源冲突时清空显示、停止读取任务快照，托盘仍检查插件开关。 |
| `island-snapshot.json` | 插件有效且 Kettu 运行时读取会话状态、计数、计划进度等。只显示可识别的模型名称，不显示原始活动文本、项目名、主机名或会话 ID。 |
| `sessions.json` | 仅在开启标题并展开时按本机会话匹配标题。收起、关闭选项或停用插件时清除标题缓存。 |

伴随程序不保存或上传任务快照与标题。标题偏好文件 `show-titles.txt` 仅保存开关状态。社区绑定保存在 `%LOCALAPPDATA%\KettuPulse\market-binding.json`。登录自启默认关闭，主动勾选托盘的「登录时启动（当前用户）」后才会在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 写入 `KettuPulse` 启动项。

## 更新与回退

1. 记下设置。若要移动程序，先取消登录自启。在托盘选择「退出 Kettu Pulse」，备份旧 EXE 和校验信息。
2. 沿用原来源将插件更新到 1.1.3。若社区版仍显示旧版本，请等待 1.1.3 上架，先保留原配套版本。已有 GitHub 用户保留原条目，旧本地安装沿用 `%LOCALAPPDATA%\Programs\KettuPulse\plugin`。1.0.0 的底部显示和仅提醒选项仍可用，未设置的选项采用默认值。
3. 从 1.1.3 发布页下载同版本 EXE，按上方步骤校验，替换原文件并启动。社区用户按新版发布说明核对绑定。演示正常后再按需开启自启。
4. 如需回退，先退出程序并停用插件。仅在原来源能恢复匹配的插件版本时，还原该版本与校验过的 EXE 备份，再启用并演示。1.1.0 及更早的 EXE 不支持社区绑定，无法配对时请保持停用。

## 退出与卸载

临时暂停可在市场停用插件。完全退出请右键托盘选择「退出 Kettu Pulse」。如需卸载，先取消登录自启并解除已有的社区绑定，再退出程序，在市场卸载插件，最后删除 EXE 和自己创建的快捷方式。无需删除 Kettu 的状态目录。

## English setup

Kettu Pulse runs on Windows 10 (1703+) or Windows 11, x64, with .NET Framework 4.8 and Kettu. The Marketplace supplies 19 settings. Download the Windows app separately.

**Upgrading from an earlier version?** Quit Pulse from the tray, back up your EXE and keep the original plugin source. Update both the plugin and the EXE to 1.1.3. A community version mismatch pauses the display. If the update is still under review, keep the previous matching pair.

1. Install and enable **one** copy. Match the community listing and publisher against the [1.1.3 release](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3) or import the [GitHub plugin directory](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse). Avoid installing both.
2. Download [KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse.exe) and [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/SHA256SUMS.txt). Use the PowerShell commands above to compare the SHA-256 hash with the entry for that exact file. For the [portable ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse-1.1.3-windows-x64.zip), verify the ZIP before extracting it, then check the EXE. The EXE is unsigned. Stop if the source is uncertain, a hash differs or Windows blocks execution. Run the verified EXE manually.
3. For a first community install, copy the full line starting with `kettu:` from the release body. Right-click the tray icon, select “绑定社区来源…”, paste the line and click “核对来源”. Confirm only if the listing and publisher match. GitHub installs need no binding. Keep a valid existing binding.
4. With Kettu running, select “演示通知（9 秒）” in the tray to test the display. Hover for plan progress and click to return to Kettu. Open the original session to respond to approval requests manually.

Right-click the island or tray icon and select “问题反馈与建议” to [report a bug, suggest a feature or share feedback](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose).

Stable numbers distinguish active sessions. To show titles when expanded, enable “展开时显示本机会话标题” in the tray. The default is off. Remote sessions and missing titles fall back to agent names. Pulse reads titles locally, clears the cache on collapse or disable, and never saves or uploads titles. Turn this option off before sharing your screen. The previews above use fictional data.

## 许可

[MIT 许可证](https://github.com/kongshan-zhuyu/kettu-plugins/blob/kettu-pulse-v1.1.3/plugins/kettu-pulse/LICENSE)适用于本项目的自有内容。Kettu Pulse 是独立社区项目，未捆绑 Kettu 官方 macOS 程序、代码或素材。
