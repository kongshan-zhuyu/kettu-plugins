# Kettu 插件

## Kettu Pulse 1.1.1

在 Windows 桌面查看 Kettu 的会话进度。需要授权时，悬浮条会优先显示请求。点击返回 Kettu，在原会话中确认。空闲时默认隐藏。

**[下载 Windows x64 版](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.1/KettuPulse.exe)** · [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.1.1/SHA256SUMS.txt) · [发布说明与社区绑定信息](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.1.1) · [安装、更新与卸载指南](plugins/kettu-pulse/README.md)

![社区安装三步与模拟会话卡片。启用插件，校验并启动 EXE，再从托盘绑定来源。](pulse-guide.png)

- **运行环境**为 Windows 10 1703 及以上或 Windows 11，x64，.NET Framework 4.8。适配依据是 Kettu 0.1.73 与 0.1.74 的内部 v1 数据格式，其他版本需重新验证。
- **市场只提供 19 项设置**，不能分发、启动、更新或移除 `KettuPulse.exe`。请先阅读[校验和安装步骤](plugins/kettu-pulse/README.md)，再手动运行。项目构建的 EXE 未加 Windows 数字签名。
- **只保留一个来源**。已有 GitHub 或本地安装请沿用原来源。社区用户须在发布页核对条目并绑定。审核中或没有绑定信息时，请等待上架，切勿按名称选择同名条目。

## 源码与许可

[插件目录](plugins/kettu-pulse/)包含设置清单、指南、图标和许可。[Windows 目录](windows/kettu-pulse/)包含 WPF 伴随程序源码、构建脚本与离线检查。仓库使用 `.gitignore` 逐项放行文件。增加插件时请同步维护清单，不要提交本机状态、日志或构建产物。

本仓库的自有代码、文档、脉冲图标与模拟图采用 [MIT 许可证](LICENSE)。安装图中的卡片由本项目的 WPF 绘制代码和虚构会话生成。

Kettu Pulse 是独立社区项目。Kettu 及其 macOS 官方实现的代码和素材未随本项目分发，官方项目的 AGPL-3.0 许可不在本仓库的 MIT 授权范围内。Windows、.NET Framework 和 WPF 由运行环境提供。文中产品名、商标归各自权利人所有。
