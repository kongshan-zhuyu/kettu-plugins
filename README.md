# Kettu Pulse 1.1.3

在 Windows 灵动岛查看 Kettu 多会话进度和审批提醒。悬停展开，查看计划进度、模型和估算时长。点击浮条返回 Kettu，再进入原会话手动审批。

**[下载 KettuPulse.exe · Windows x64](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse.exe)** · [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/KettuPulse-1.1.3-windows-x64.zip) · [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.3/SHA256SUMS.txt) · [发布说明与社区绑定行](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3) · [安装与更新指南](plugins/kettu-pulse/README.md) · [English setup](plugins/kettu-pulse/README.md#english-setup)

**已有用户请同时更新插件和 EXE 到 1.1.3。** 先从托盘退出旧程序，备份旧文件，再沿用原来源更新插件。市场仅提供 19 项设置，不含 EXE。社区版要求两端版本匹配，更新一端后会暂停显示。

**1.1.3 新增反馈入口。** 右键灵动岛或托盘图标，选择「[问题反馈与建议](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)」，即可在 GitHub 上提交 Bug、功能建议或使用体验。

<details>
<summary>查看安装示意图（以 1.1.2 为例）</summary>

![Kettu Pulse 安装步骤与模拟会话。安装一个来源的插件，校验并启动 EXE，首次使用社区版时绑定来源。](pulse-guide.png)

</details>

## 首次安装

适用于 Windows 10 1703 及以上或 Windows 11（均为 x64），需要 .NET Framework 4.8。按 Kettu 0.1.73、0.1.74 的内部 v1 状态格式适配，其他版本需重新验证。

1. **选一个来源。** 在 Kettu 市场核对[发布页](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3)的作者和条目，安装并启用社区版 1.1.3，或通过 GitHub 导入[插件目录](https://github.com/kongshan-zhuyu/kettu-plugins/tree/main/plugins/kettu-pulse)。请勿重复安装。社区版仍在审核或信息不符时请等待。
2. **校验并运行。** 选择 EXE 或 ZIP，按[安装指南](plugins/kettu-pulse/README.md)核对 SHA-256。使用 ZIP 时先校验再解压。程序未加 Windows 数字签名，请手动启动经校验的 `KettuPulse.exe`。
3. **首次使用社区版时绑定。** 从[1.1.3 发布页](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3)正文复制绑定行，在托盘选择「绑定社区来源…」并核对保存。GitHub 用户无需绑定。保持 Kettu 运行，从托盘选择「演示通知（9 秒）」检查显示效果。

## 区分多个会话

多个活动会话按稳定编号区分。标题默认隐藏，可在托盘勾选「展开时显示本机会话标题」。远程或无标题的会话显示智能体名称。程序只在本机读取标题，不保存或上传标题。共享屏幕前建议关闭。下图使用虚构会话。

| 进度、审批提醒和本轮结束 | 开启标题后的多会话列表 |
| --- | --- |
| ![模拟的收起和展开状态](windows/kettu-pulse/preview.png) | ![模拟的本机会话标题与稳定编号](windows/kettu-pulse/title-preview.png) |

## English

Track Kettu sessions and approval requests in a Dynamic Island on Windows. Hover for plan progress, model names and elapsed time. Click to return to Kettu and review the request in its original session.

Right-click the island or tray icon and select “问题反馈与建议” to [report a bug, suggest a feature or share feedback](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose).

Session titles are hidden by default and stay on this computer. [Download the Windows x64 app](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.3) and follow the [setup and upgrade guide](plugins/kettu-pulse/README.md#english-setup). Keep one plugin source and update both the plugin and the EXE. The Marketplace supplies settings only.

## 源码与许可

[插件目录](plugins/kettu-pulse/)包含设置清单、指南、图标和许可。[Windows 目录](windows/kettu-pulse/)包含 WPF 伴随程序源码、构建脚本与离线检查。仓库使用 `.gitignore` 逐项放行文件。增加插件时请同步维护清单，不要提交本机状态、日志或构建产物。

本仓库的自有代码、文档、脉冲图标与模拟图采用 [MIT 许可证](LICENSE)。安装图中的卡片由本项目的 WPF 绘制代码和虚构会话生成。

Kettu Pulse 是独立社区项目。Kettu 及其 macOS 官方实现的代码和素材未随本项目分发，官方项目的 AGPL-3.0 许可不在本仓库的 MIT 授权范围内。Windows、.NET Framework 和 WPF 由运行环境提供。文中产品名、商标归各自权利人所有。
