# Kettu Pulse 1.4.0

在 Windows 桌面查看 Kettu 多会话进度、待处理请求和结束提醒。悬停展开，点击「Kettu ↗」返回主窗口。

**请分别安装插件和 Windows 程序。** 市场插件包含设置与脚本，不含 EXE。社区版必须两端同版。若市场仍显示 1.1.3 或新版尚在审核，请保留原配套版本。GitHub 发布不代表社区已上线。

**[下载 KettuPulse.exe · Windows x64](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse.exe)** · [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse-1.4.0-windows-x64.zip) · [下载 SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/SHA256SUMS.txt) · [1.4.0 发布页与社区绑定信息](https://github.com/kongshan-zhuyu/kettu-plugins/releases/tag/kettu-pulse-v1.4.0) · [仓库](https://github.com/kongshan-zhuyu/kettu-plugins) · [English setup](plugins/kettu-pulse/README.md#english-setup)

## 1.4.0 使用提示

收起时鼠标可穿过胶囊，快速划过不会挡住下方标签页。开启悬停展开后，停留约 180 毫秒可查看详情，未固定时移出约 400 毫秒收起。单击会话只选中该行，双击或按 Enter 打开 Kettu；可在托盘菜单勾选「固定展开」，按 Esc 或点击面板外部解除。需要临时避让时，可在托盘选择「临时避让（10 秒）」。

桌面端采用固定透明画布承载展开与收起过渡，消除分层窗口改尺寸时的闪烁。单会话使用两行详情卡（标准尺寸为 408 × 78 DIP），多会话固定 408 DIP 宽并按行数切换双行/紧凑行；内置 15 家主流 AI 供应商图标、暖橙 8 相位状态点阵与收起态单会话绿色进度环。极简光带收起后距可用屏幕上沿或下沿约 2 个物理像素，流光光带左右内缩 10%。

在插件设置中可选经典黑、流光或极简光带。1.4.0 未新增权限，审批卡与本机连接行为沿用 1.3.0。升级前请先处理未决请求，确认社区市场和 Windows 程序同为 1.4.0 后再替换。

## 选择使用方式

- **只看进度**。保留本机连接地址为空，使用只读快照。审批请回原会话处理。安装 1.4.0 仍需审阅脚本权限。
- **开启增强功能**。首次需从托盘复制地址并在插件设置中保存。连接后可查看本机会话结束原因，按需开启回复预览和命令审批。已有手动配对请保留原地址和密钥。

[安装、升级与回退](plugins/kettu-pulse/README.md) · [更新日志](CHANGELOG.md) · [Windows 编译与验证](windows/kettu-pulse/README.md) · [问题反馈](https://github.com/kongshan-zhuyu/kettu-plugins/issues/new/choose)

![模拟数据展示多会话、通知和独立审批卡](pulse-guide.png)

## 源码与许可

[插件目录](plugins/kettu-pulse/)包含设置清单、可选本机通信脚本、指南、图标和许可。[Windows 目录](windows/kettu-pulse/)包含 WPF 伴随程序源码、构建脚本与离线检查。仓库使用 `.gitignore` 逐项放行文件。增加插件时请同步维护清单，不要提交本机状态、日志或构建产物。

本仓库的自有代码、文档、脉冲图标与模拟图采用 [MIT 许可证](LICENSE)。安装图中的卡片由本项目的 WPF 绘制代码和虚构会话生成。

Kettu Pulse 是独立社区项目。Kettu 及其 macOS 官方实现的代码和素材未随本项目分发，官方项目的 AGPL-3.0 许可不在本仓库的 MIT 授权范围内。Windows、.NET Framework 和 WPF 由运行环境提供。文中产品名、商标归各自权利人所有。
