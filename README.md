# Kettu 插件

每个插件在 `plugins/<名称>/` 下独立导入。Windows 伴随程序的源码和离线检查放在 `windows/<名称>/` 下。增加插件时，请同步更新根目录的 `.gitignore` 文件清单。

| 插件 | 市场管理内容 | 配套程序 |
| --- | --- | --- |
| [Kettu Pulse](plugins/kettu-pulse/) | 灵动岛启停、仅提醒、底部显示 | [Windows x64 安装、编译与回滚](windows/kettu-pulse/) |

Kettu Pulse 适配 Kettu 0.1.73。市场只导入插件目录，Windows 端需要单独编译和启动。仓库仅包含源码、说明和模拟数据预览。
