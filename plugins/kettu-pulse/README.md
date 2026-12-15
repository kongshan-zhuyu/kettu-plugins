# Kettu Pulse

在 Kettu 市场的「已安装」页面管理 Windows 灵动岛。需要从同一版本的仓库编译并手动启动 Windows 伴随程序。详细步骤见仓库中的 `windows/kettu-pulse/README.md`。

- 启用后，正在运行的伴随程序读取本机任务快照。空闲时隐藏，可用托盘菜单演示。
- 「仅在待处理或结束时显示」隐藏运行中的提示。「靠屏幕底部显示」切换上下位置。
- 停用或卸载后，伴随程序清空任务状态、隐藏提示、停止读取任务快照，继续检查插件开关。彻底关闭请右键托盘狐狸图标，选择「退出 Kettu Pulse」。
- 此设置插件依赖 Kettu 0.1.73 内部状态格式。市场不会启动、更新或移除 Windows 可执行文件。只导入指定 GitHub 目录或本机 `%LOCALAPPDATA%\Programs\KettuPulse\plugin` 其中一个。
