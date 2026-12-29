# Kettu Pulse 1.5.2 · Windows 原生程序

[安装、升级与回退](../../README.md) · [权限与隐私](../../plugins/kettu-pulse/README.md#设置与隐私) · [English](#english)

Kettu 从 0.1.98 起支持[原生程序](https://www.kettu.sh/docs/plugins/native-programs/)。启用 Pulse 后，Kettu 按 `native.programs` 的下载地址、SHA-256 和文件大小校验并启动 Windows x64 程序。插件通过标准输入输出传送会话、审批、通知和设置。手动双击 EXE 无法建立这条连接。1.4 独立版和托管版共用 `Local\KettuPulse.Desktop.v1` 互斥体，升级前请先退出旧版。

## 构建与离屏检查

在 Windows x64 上安装 .NET Framework 4.8 和 Node.js 22，从仓库根目录执行以下命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\windows\kettu-pulse\build.ps1
node --test plugins/kettu-pulse/main.test.js
git diff --check
```

脚本使用系统 x64 C# 编译器，警告按错误处理。它核对 PE 架构、程序集版本、文件版本和 Win32 清单版本，再运行 `--test` 并传入插件清单。产物和自检记录位于 `windows/kettu-pulse/out/`，查看 `checks.txt` 可定位失败项。单独运行 `KettuPulse.exe --check` 可跳过插件清单校验。

离线自检使用内存流和 WPF 离屏渲染，跳过实例互斥、托盘、窗口显示和真实输入。它检查 DPI 变更事件和定位缓存失效。跨屏定位、桌面点击和 Kettu 启动仍需实机验证。

## 验证不同缩放比例下的定位

程序通过 Win32 清单启用 PerMonitorV2。`Monitor.cs` 中的 `EnsureCanvasPlaced` 每帧按目标屏幕的工作区和 DPI 计算物理矩形。即使布局缓存未变，`Desktop.Place` 也会读取实际窗口矩形。两者一致时不移动窗口。跨屏期间若 WPF 同步调整了窗口尺寸，单次调用最多执行两次 `SetWindowPos`。`OnDpiChanged` 保留基类处理，清空定位 DPI 并请求重绘，避免在回调里再次定位。

实机验证时，可用 125% 和 100% 两块屏幕，分别选「鼠标指针所在屏幕」和「前台窗口所在屏幕」。在收起、展开两种状态下，来回移动指针或切换前台窗口。检查灵动岛与工作区边缘的对齐和内容是否完整。用探针验证时，记录 `GetDpiForWindow`，在切屏后立即、消息处理完毕和下一帧比较 `GetWindowRect` 与目标物理矩形。稳定帧不应反复移动。

## 发布包结构、安装目录与本地调试

仅在本地调试副本中，可把构建产物放入插件的 `bin/` 目录，将 `native.programs[0]` 临时改为 `{ "platform": "win32", "arch": "x64", "path": "./bin/KettuPulse.exe" }`。不要修改 Kettu 托管目录。正式清单使用同仓库 Release 下载地址。

1. 先同步版本、清单和测试断言。[构建工作流](../../.github/workflows/pulse-build.yml) 在版本标签推送后构建、验证来源并上传独立的 `KettuPulse.exe`。此时标签源码中的本地校验值仅供构建准备。
2. 下载并核对 CI 资产的来源、SHA-256 和字节数。将确认后的 `sha256` 和 `size` 同步回主分支的插件清单和测试断言，重跑检查。保留原标签。
3. 从回填后的文件打包。ZIP 根目录只收录 `plugin.json`、`main.js`、`README.md`、`LICENSE` 和 `assets/icon.png`。发布 ZIP 及 `SHA256SUMS.txt`，校验清单依次列出 EXE 和 ZIP。市场版本以市场页面为准。

EXE 未加 Windows 数字签名。可在下载目录核对发布页的校验清单，并通过 GitHub CLI 验证 EXE 构建来源。

```powershell
Get-FileHash .\KettuPulse.exe, .\KettuPulse-1.5.2-windows-x64.zip -Algorithm SHA256
gh attestation verify KettuPulse.exe --repo kongshan-zhuyu/kettu-plugins
```

## 数据与 UI 入口

- `NativeStdio.cs` 实现 `kettu-pulse-stdio-v1`。使用 UTF-8 无 BOM、LF 分帧，每行最多 1 MiB。启动发送 `ready`，每 15 秒发送 `ping`，收到 `shutdown` 或输入结束时退出。
- `PulseState.cs` 定义同步数据。`Pulse.StartNative` 派发到 UI 线程，`Pulse.ApplySync` 更新当前快照。`RemoteSnapshot.cs` 读取本机 Kettu 的远端快照，详见[配对电脑的活跃会话](../../plugins/kettu-pulse/README.md#配对电脑的活跃会话)。
- `Pulse.Present` 准备展示数据，`Pulse.cs` 的 `Capsule` 负责绘制，`Appearance.cs` 控制外观。悬停过渡在固定透明画布内完成。贴顶刘海只保留一对 13 DIP 圆肩，阴影使用 96 DPI 的纯 `BlurEffect` 缓存。
- `PulseActions.cs` 和 `Monitor.cs` 处理审批。只有核验通过且唯一匹配本机会话的审批卡才会在该行显示「去审批」。换卡或内容变化后等待 300 毫秒，只接受同一按钮的左键按下与松开。回执按 ID 和令牌匹配。

## English

Use the [plugin ZIP and setup guide](../../plugins/kettu-pulse/README.md#english) for installation. To build from source, run the commands above on Windows x64 with .NET Framework 4.8 and Node.js 22. Offline checks cover the protocol, WPF rendering and DPI cache invalidation. Verify actual placement on displays with different scale settings in both pointer and foreground-window modes.

The release tag triggers a Windows build. Verify the CI executable and its provenance, then pin its SHA-256 and byte count in the manifest and tests on the main branch before packaging the five plugin files. The executable is a separate release asset.
