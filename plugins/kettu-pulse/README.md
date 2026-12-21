# Kettu Pulse 1.4.0

在 Windows 桌面查看 Kettu 多会话进度、待处理请求和结束提醒。悬停展开，点击「Kettu ↗」返回主窗口。

**请分别安装插件和 Windows 程序。** 市场插件包含设置与脚本，不含 EXE。社区版必须两端同版。若市场仍显示 1.1.3 或新版尚在审核，请保留原配套版本。GitHub 发布不代表社区已上线。

**[下载 KettuPulse.exe · Windows x64](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse.exe)** · [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse-1.4.0-windows-x64.zip) · [下载 SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/SHA256SUMS.txt) · [1.4.0 发布页与社区绑定信息](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.4.0) · [仓库](https://github.com/kongshan-zhuyu/kettu-plugins) · [English setup](#english-setup)

## 选择使用方式

- **只看进度**。保留本机连接地址为空，使用只读快照。审批请回原会话处理。安装 1.4.0 仍需审阅脚本权限。
- **开启增强功能**。首次需从托盘复制地址并在插件设置中保存。连接后可查看本机会话结束原因，按需开启回复预览和命令审批。已有手动配对请保留原地址和密钥。

![模拟会话和命令审批，全部为虚构数据](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.4.0/pulse-guide.png)

## 区分多个会话

多个活动会话用稳定编号区分。编号随活动会话保留，方便在列表换序后找到同一项。标题默认隐藏。右键托盘图标，勾选「展开时显示本机会话标题」，再将鼠标停在灵动岛上查看。该开关独立于市场设置。远程、无标题或无法匹配的会话显示智能体名称。标题可能包含工作内容，投屏前建议取消勾选。

| 运行、待处理与结束提醒 | 展开后显示本机会话标题 |
| --- | --- |
| ![模拟进度和审批请求](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.4.0/windows/kettu-pulse/preview.png) | ![模拟的会话编号和虚构标题](https://raw.githubusercontent.com/kongshan-zhuyu/kettu-plugins/kettu-pulse-v1.4.0/windows/kettu-pulse/title-preview.png) |

## 首次安装

> 安装失败时，可直接打开 **[问题反馈与建议](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)**，无需启动 Kettu Pulse。

需要 Windows 10（1703 及以上）或 Windows 11 的 x64 系统、.NET Framework 4.8 和 Kettu 桌面端。适配依据是 Kettu 0.1.73、0.1.74 的内部 v1 状态格式。宿主更新可能改变安装标识或快照格式，其他版本尚未确认兼容。

### 1. 选择一个插件来源

- **社区市场**（条目 seipiiwuhs，发布者与插件 @kongshan-zhuyu/kettu-pulse）。先打开上方作者的 1.4.0 发布页，找到以 `kettu:` 开头、以 `/kettu-pulse` 结尾的绑定行。核对发布者与条目标识，在 Kettu 市场安装并启用对应的 Kettu Pulse 1.4.0。若仍在审核、缺少绑定行或信息不符，请等待或选择下方 GitHub 方式。不要仅凭名称或图标安装。
- **GitHub**。在 Kettu 市场通过 GitHub 导入[作者的插件目录](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse)，核对版本后启用。只导入该目录。使用此来源可以跳过第 3 步。

### 2. 校验并手动启动

下载上方的 EXE 或便携 ZIP，再将 `SHA256SUMS.txt` 放到同一目录。若选择 ZIP，请先运行 `Get-FileHash -Algorithm SHA256 -LiteralPath .\KettuPulse-1.4.0-windows-x64.zip`，与校验文件中 ZIP 对应的值核对。相符后再解压，将校验文件放到解压出的 EXE 旁。确认发布仓库为 `kongshan-zhuyu/kettu-plugins`，标签为 `kettu-pulse-v1.4.0`。在下载目录打开 PowerShell，运行以下只读命令。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\KettuPulse.exe | Select-Object -ExpandProperty Hash
Get-Content -LiteralPath .\SHA256SUMS.txt
Get-AuthenticodeSignature -FilePath .\KettuPulse.exe | Select-Object -ExpandProperty Status
```

第一行输出的 64 位十六进制值应与校验文件中 `KettuPulse.exe` 对应的 SHA256 完全相同，大小写不影响结果。**本项目构建的 EXE 未加 Windows 数字签名**（`NotSigned`），系统可能提示发布者未知。校验值只能验证文件一致性，不能证明发布者身份。来源存疑、校验不符或系统阻止运行时请停止，勿关闭安全防护。也可[审阅源码并自行编译](https://github.com/kongshan-zhuyu/kettu-plugins/tree/kettu-pulse-v1.4.0/windows/kettu-pulse)。

将校验通过的文件放入固定目录，例如在资源管理器地址栏输入 `%LOCALAPPDATA%\Programs`，新建 `KettuPulse` 文件夹并把 EXE 放进去。双击启动，无需管理员权限。在任务栏通知区域找到 Kettu Pulse，必要时展开隐藏图标。

### 3. 绑定社区来源

首次使用社区版需要这一步。升级后原绑定仍有效时，核对无误即可跳过。**只从上方作者的 1.4.0 发布页复制完整绑定行**，保留条目标识与发布者之间的空格。不要使用评论里的内容、示例值或其他同名插件提供的信息。

1. 右键托盘图标，选择「绑定社区来源…」。
2. 粘贴整行，点击「核对来源」。
3. 将确认框中的条目和发布者与发布页逐字核对。完全一致时选择「是」保存。

程序在本机核对社区条目标识、安装记录、发布者、插件名、启用状态和版本。社区插件和 EXE 必须同为 1.4.0，版本不匹配时暂停显示。需要换来源时，先在托盘选择「解绑社区来源」，再移除旧来源。不要编辑 Kettu 状态文件。

### 4. 验证悬浮条

保持 Kettu 运行，右键托盘选择「演示通知（9 秒）」。在「市场 → 已安装 → Kettu Pulse」更改尺寸，再次演示，核对效果。空闲时悬浮条默认隐藏，真实待处理请求优先显示。

| 看到的现象 | 建议检查 |
| --- | --- |
| 只有托盘图标，演示不可用 | 检查插件是否启用、两端版本是否匹配、社区来源是否已绑定。若有多个来源，记下设置后移除多余条目，仅停用副本可能仍有冲突。 |
| 演示正常，平时不显示 | 确认 Kettu 正在运行且有活动会话，检查「空闲时隐藏」「仅在待处理或结束时显示」及全屏隐藏设置。 |
| 提示本轮结束，但任务未成功 | 在线主机的活动列表不再包含该会话就可能触发提醒，取消、报错或归档也可能触发。回到原会话核实结果。 |

## 外观和提醒

收起时鼠标可穿过胶囊，快速划过不会挡住下方标签页。开启悬停展开后，停留约 180 毫秒可查看详情，未固定时移出约 400 毫秒收起。单击会话只选中该行，双击或按 Enter 打开 Kettu。可在托盘菜单勾选「固定展开」，再次点击、按 Esc 或点击面板外部可解除。需要临时避让时，可在托盘选择「临时避让（10 秒）」。

桌面端使用固定透明画布承载展开与收起动画，消除分层窗口改尺寸时的闪烁。单会话使用两行详情卡，标准尺寸为 408 × 78 DIP；多会话固定 408 DIP 宽，按行数切换双行或紧凑单行。内置 15 家主流 AI 供应商图标（未知品牌以首字母兜底）、统一暖橙 8 相位状态点阵与收起态单会话绿色进度环。极简光带收起后距可用屏幕上沿或下沿约 2 个物理像素，流光光带左右内缩 10%。开启计划显示后，光带使用当前优先展示会话的完成数和总数，等待中的会话优先；无有效计划时只显示状态流光，其他会话的进度不会计入。

在「市场 → 已安装 → Kettu Pulse → 设置」的「尺寸」下方切换经典黑、流光、极简光带，并调整动效、亮度和速度。默认经典黑、开启动效、亮度 100%、速度 1×。单击普通行只选中会话，点击「Kettu ↗」或更多入口返回主窗口。

旧本地开发安装沿用原目录 `%LOCALAPPDATA%\Programs\KettuPulse\plugin`。升级前先处理待审批请求，备份该目录和 EXE。在原目录更新插件内容后，从已安装列表重新加载原插件，确认出现新选项。保留原来源及配对，不要另装第二份。仅更新 EXE 时，旧清单继续使用托盘外观偏好。

在市场设置中选择药丸或贴顶刘海，调整尺寸、透明度、位置和显示器。靠底部时始终显示药丸。关闭悬停展开后可从托盘选择「展开当前会话」。声音默认关闭，启用全屏隐藏后全屏时隐藏并静音。估算时长可能包含等待时间。

## 首次连接与旧配对

社区来源绑定用于核对安装来源。本机连接用于增强功能，两者分开设置。增强功能按 Kettu 0.1.83 的 API 1 设计，宿主升级后可能需要重新验证。

新装首次启动会显示「设置向导」，可直接跳过。已有配对的用户可右键托盘手动打开。向导只检查当前状态，关闭后不影响进度显示。首次显示记录保存在 `%LOCALAPPDATA%\KettuPulse\setup-seen`。

1. 需要增强功能时，打开托盘「设置向导」，点击「复制本机连接地址」，进入「Kettu 市场 → 已安装 → Kettu Pulse → 设置」。在插件设置中粘贴完整地址并保存，旧版密钥留空。地址以 http://127.0.0.1:49371/p/ 开头，末尾带本机公钥指纹。请勿套用别人的地址。
2. 会话事件或频道通知会唤醒脚本。查看托盘菜单的连接状态。首次保存后由双方在后台认证和重连。未连通时仍可看快照。
3. 已手动配对的用户继续使用原来的 http://127.0.0.1:49371 和原密钥。旧配对优先，验证失败不会自动切换模式。不要混用带指纹的地址和旧密钥。选择「移除本机配对…」后需主动重新启用，停用增强功能时也请清空插件连接设置。

## 预览、通知与命令审批

- 在托盘开启「展开时显示本机会话标题」，再按需开启插件的脱敏回复预览。展开时仅匹配可见本机会话和最近 20 个摘要，最多显示 64 个 UTF-16 单元。过滤可能遗漏敏感信息，自动展开也会显示内容。投屏前关闭标题。
- 完成、额度预警和错误通知分别显示 2、4、6 秒，悬停暂停。额度预警需要将 planLimits 通知路由到 Windows Pulse。
- 审批需要开启标题、授予 requests.answer，并在 Kettu 将权限通知发往 Windows Pulse 频道。仅接收宿主发到该频道、提供一次允许及拒绝选项的普通 execute 请求，每条从插件首次收到时起最多有效 5 分钟。冷启动等待认证或断线时，插件在本次运行的内存中最多保留 64 张卡。通过认证且开启标题后，每批最多传送 8 张，处理后后续卡片补位。新卡自动展开，右键菜单也可查看。
- 队列满后最多另存 256 条重投摘要。腾出位置后需宿主再次发送原通知，仍沿用首次到期时间。修改尺寸、不透明度、计划显示等常规设置保留原卡。更换地址或密钥、关闭标题共享、重载插件可能清空待处理卡。未显示的请求请回 Kettu 处理。
- **通知没有会话 ID，不能按附近的会话行判断来源。** 请核对请求编号、工具、路径和完整命令。命令可能包含隐私。只有用鼠标在同一请求按钮上按下并松开才会转达「允许一次」或「拒绝」。换卡后有 300 毫秒防误触，Enter 和空格不能批准。
- 相同通知重复到达不会延长有效期。标题含多余空格或敏感信息、同一编号内容冲突、缺失、疑似截断、多行或超限的请求请回原会话处理。Kettu 0.1.83 的 Bot 工作会话走独立授权通道。只有等待状态时可点击「去 Kettu 处理 ↗」回主窗口查找对应会话。断连、过期或关闭标题会清除详情。宿主最终决定能否受理，结果不明时回 Kettu 核实，不自动补发。演示通知不会验证真实审批。

## 权限与隐私

| 脚本权限 | 用途 |
| --- | --- |
| sessions.summary | 匹配本机会话与事件 |
| sessions.content | 读取可选回复预览。即使关闭预览，宿主仍可能向脚本提供通知正文和工具标题 |
| network.custom | 向本机固定回环端口发送 HTTP 请求 |
| requests.answer | 转达本人对符合条件的命令请求作出的决定 |

自动认证使用 X25519 双向认证和 HMAC-SHA256。桌面私钥由 Windows DPAPI 按当前用户保护，临时会话密钥仅存内存。回环 HTTP 内容未加密，无法防范本机高权限监听或同用户进程篡改。反馈问题时请勿附带密钥、状态文件或真实审批截图。

EXE 以当前用户权限运行，检查本机 Kettu 进程、窗口及显示器信息，以只读方式访问 Kettu 状态目录。

| 文件 | 用途 |
| --- | --- |
| `kettu-plugins.json` | 定期检查来源、启用状态和设置。停用、卸载、配置无效或来源冲突时清空显示、停止读取任务快照，托盘仍检查插件开关。 |
| `island-snapshot.json` | 插件有效且 Kettu 运行时读取会话状态、计数、计划进度等。只显示可识别的模型名称，不显示原始活动文本、项目名、主机名或会话 ID。 |
| `sessions.json` | 仅在开启标题并展开时按本机会话匹配标题。收起、关闭选项或停用插件时清除标题缓存。 |

伴随程序不保存或上传任务快照与标题。标题偏好文件 `show-titles.txt` 仅保存开关状态。社区绑定保存在 `%LOCALAPPDATA%\KettuPulse\market-binding.json`。登录自启默认关闭，主动勾选托盘的「登录时启动（当前用户）」后才会在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 写入 `KettuPulse` 启动项。

## 更新与回退

社区版从 1.1.3 升级时，先审阅新增的本机连接脚本和上文列出的四项权限。已经在使用 1.2.0 的用户可保留原连接和配对。

1. 在 Kettu 处理完未决请求，记下设置。若要移动程序，先取消登录自启。在托盘选择「退出 Kettu Pulse」，备份旧 EXE 和校验信息。
2. 沿用原来源将插件更新到 1.4.0。若社区版仍显示旧版本，请等待 1.4.0 上架，先保留原配套版本。已有 GitHub 用户保留原条目，旧本地安装沿用 `%LOCALAPPDATA%\Programs\KettuPulse\plugin`。1.0.0 的底部显示和仅提醒选项仍可用，未设置的选项采用默认值。
3. 从 1.4.0 发布页下载同版本 EXE，按上方步骤校验，替换原文件并启动。社区用户按新版发布说明核对绑定。演示正常后再按需开启自启。
4. 如需回退，先退出程序并停用插件。仅在原来源能恢复匹配的插件版本时，还原该版本与校验过的 EXE 备份，再启用并演示。1.1.0 及更早的 EXE 不支持社区绑定，无法配对时请保持停用。

## 退出与卸载

临时暂停可在市场停用插件。完全退出请右键托盘选择「退出 Kettu Pulse」。如需卸载，先取消登录自启并解除已有的社区绑定，再退出程序，在市场卸载插件，最后删除 EXE 和自己创建的快捷方式。无需删除 Kettu 的状态目录。

## English setup

Install the plugin and Windows companion separately. Review the new script permissions. Leave the endpoint blank for snapshots or save the complete tray URL once for automatic authentication. Keep existing manual credentials unchanged. Only explicitly routed, supported commands can be answered by mouse. Verify uncertain results in Kettu.

**Upgrading from an earlier version?** Quit Pulse from the tray, back up your EXE and keep the original plugin source. Update both the plugin and the EXE to 1.4.0. A community version mismatch pauses the display. If the update is still under review, keep the previous matching pair.

1. Install and enable **one** copy. Match the community listing and publisher against the [1.4.0 release](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.4.0) or import the [GitHub plugin directory](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse). Avoid installing both.
2. Download [KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse.exe) and [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/SHA256SUMS.txt). Use the PowerShell commands above to compare the SHA-256 hash with the entry for that exact file. For the [portable ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse-1.4.0-windows-x64.zip), verify the ZIP before extracting it, then check the EXE. The EXE is unsigned. Stop if the source is uncertain, a hash differs or Windows blocks execution. Run the verified EXE manually.
3. For a first community install, copy the full line starting with `kettu:` from the release body. Right-click the tray icon, select “绑定社区来源…”, paste the line and click “核对来源”. Confirm only if the listing and publisher match. GitHub installs need no binding. Keep a valid existing binding.
4. With Kettu running, select “演示通知（9 秒）” in the tray to test the display. Hover for details, use the pin to keep them open and select Kettu ↗ to return. Open the original session to respond to approval requests manually.

Right-click the island or tray icon and select “问题反馈与建议” to [report a bug, suggest a feature or share feedback](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose).

## 许可

[MIT 许可证](https://github.com/kongshan-zhuyu/kettu-plugins/blob/kettu-pulse-v1.4.0/plugins/kettu-pulse/LICENSE)适用于本项目的自有内容。Kettu Pulse 是独立社区项目，未捆绑 Kettu 官方 macOS 程序、代码或素材。
