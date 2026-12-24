# Kettu Pulse 更新日志

## 1.5.0

### GitHub Release 正文

Kettu Pulse 1.5.0 全面迁移至 Kettu 0.1.98+ 原生托管模式，新增 Bot 树形分组与历史三区、画布内列表滚动、空闲边缘唤醒与行内待处理精确分流，并重构顶边刘海纯阴影渲染。

> **发布说明**：本次通过 GitHub Release 分发正式插件包（ZIP 根目录为 `plugin.json`，不含 `bin/`）与独立资产 `KettuPulse.exe`（由 Kettu 按清单自动下载校验），**不代表 Kettu 社区市场已上线 1.5.0**。

- **Kettu 原生托管与 stdio 协议**　通过 `native.programs` 自动从同仓库 Release 下载、校验（`sha256` + `size`）并托管启动 `KettuPulse.exe`，经 `kettu-pulse-stdio-v1`（UTF-8 无 BOM、LF 分帧）实时同步会话、Bot、主机、审批与设置；移除 1.4 独立启动与手动地址配对流程。
- **Bot 树形分组与历史三区**　支持 Bot 主会话、子任务以及经只读 `read_bot_work` 核验归属的本机复用项目会话树形归组与独立折叠；最近 3 条、查看更早与运行中「最近结束」区均延续 Bot 树形视觉、独立会话不合并与准确跳转，历史展开态顶部固定提供「返回最近」。
- **V27 卡片、滚动列表与纯阴影刘海**　升级 V27 暗色半透明玻璃视觉，支持展开列表画布内滚轮滚动、空闲隐藏后边缘悬停唤醒（约 0.2 秒）、15 家 AI 供应商矢量图标与完整托盘控制（查看审批、展开会话、固定展开、临时避让 10 秒、标题隐私开关、演示通知、问题反馈）；顶边贴顶刘海保留顶部唯一一对 13 DIP 凹弧外撇圆肩，阴影改用 96 DPI 纯 `BlurEffect` 无耳缓存并在展开/收起过渡按当前尺寸即时生成，根除实黑外撇三角与横线渗出。
- **命令审批与行内待处理精确分流**　请求身份（`request.id` + 一次性 48 位令牌 + 5 分钟 TTL）与会话归属分离；合规单步 `execute` 请求（最多 20 条路径、单路径 512 字符，安全清理异常标题而不误丢合规请求）直接提供「拒绝」「允许一次」与打开 Kettu 入口，绝不提供始终允许或自动批准，无路径时隐藏路径区块，保留 300ms 武装与 `Enter`/`Space` 拦截。点击行内「去处理 / 去审批」（含 Bot 主会话自身等待高亮与行内入口）仅唯一命中本机核验卡时打开对应审批卡，否则给出明确反馈抽屉并优先尝试定位该会话（子会话不可独立打开时尝试定位准确父会话）；抽屉变矮后不因静止光标被动关闭，迟到的本行核验卡保持可达且不被 `CheckAutoOpenApprovals` 静默消费或抢错卡；结构化布局确定性命中避免无关同步打断点击或闪烁提示。
- **默认隐私与权限透明**　本机灵动岛默认显示会话标题与活动详情（`showTitles: true`，一并允许显示转发审批卡）及多会话列表（`showSessions: true`），回复预览默认关闭（`preview: false`）。在插件设置中关闭标题会同步隐藏标题、步骤、活动详情、预览、结束标题及通知正文并清除待处理审批卡；仅在托盘关闭（`%LOCALAPPDATA%\KettuPulse\show-titles.txt`）时审批卡仍保留命令与路径。新增 `workspace.read`、`bots.manage`（仅只读 `read_bot_work` 提取关联 ID 与轮次时间，不保存或转发提示词、摘要与正文）、`remote.hosts` 与 `native` 权限。

**发布资产与安装说明**　正式插件包 ZIP 根目录直接为 `plugin.json` 且不含 `bin/`；[KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.0/KettuPulse.exe) 作为同仓库 `kettu-pulse-v1.5.0` Release 的独立资产发布（由 GitHub Actions `windows-2022` 构建并附带构建证明，EXE 未加 Windows 数字签名），安装插件后由 Kettu 按清单 `url`/`sha256`/`size` 自动下载校验，亦可对照 [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.5.0/SHA256SUMS.txt) 或 `gh attestation verify` 核验。本地解压安装建议固定目录（如 `%LOCALAPPDATA%\Programs\KettuPulse\plugin`）；开发者本地调试时可临时改用 `path: "./bin/KettuPulse.exe"`。

**升级与回退**　从 1.4 升级前，请先在 Kettu 主窗口处理完未决请求，右键退出旧版托盘程序（1.4 与 1.5 共用 `Local\KettuPulse.Desktop.v1` 互斥体，且协议不互通），备份旧插件目录与旧 EXE 后停用/移除 1.4 插件，再安装 1.5.0 并审阅权限。如需回退至 1.4.0，请先在 Kettu 停用或卸载 1.5.0 插件（确认托管进程已退出），再恢复备份的 1.4.0 插件与独立程序。详见 [README](README.md) 与 [插件说明](plugins/kettu-pulse/README.md)。

## 1.4.0

### GitHub Release 正文

Kettu Pulse 1.4.0 全面打磨 Windows 胶囊的视觉层次、状态动效和悬停过渡手感，并换上全新的市场图标。

- **悬停过渡无闪烁**　桌面端改用固定透明画布（`432×492` 逻辑尺寸，按工作区裁剪，透明区天然鼠标穿透），悬停展开、移开收起与通知切换不再调整窗口尺寸，消除分层窗口闪烁。同时改用离屏直接绘制快照并重叠交叉淡入淡出，避免重影偏移与收起空窗帧。
- **统一状态信号与品牌图标**　新增 15 家主流 AI 供应商矢量图标与未知品牌首字母兜底（收起态最多叠放 3 枚）。所有运行态统一采用暖橙色 8 相位 `3×3` 点阵动画区分思考、阅读、搜索、编辑、抓取、压缩、回复与执行，等待/完成/出错/空闲改用对应语义图标；单会话收起态显示绿色进度环与计划比例。
- **卡片布局更清爽**　采用纯黑底色、统一 `16px` 边距和固定 `408px` 展开宽度，对齐单/多会话标题与副信息；展开通知改为双段式并本地化结束原因；移除顶栏图钉（改为托盘菜单「固定展开」），去除单等待卡片和审批卡片上的重复 `↗` 入口，流光光带左右内缩至 `10%`。
- **新图标与市场中文简介**　更新 Kettu Marketplace 512×512 插件图标，并补充 `zh-CN` 简介文案。

**升级说明**　本版未新增权限（沿用 `1.3.0` 的四项脚本权限与本机认证协议）。社区用户请先在 Kettu 处理完未决请求，退出托盘程序并备份旧版，确认市场和 Windows x64 程序同为 `1.4.0` 后再一起升级；市场审核期间请保留原 `1.3.0` 配套版本。

下载 [KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse.exe) 或 [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/KettuPulse-1.4.0-windows-x64.zip)，请先用 [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.4.0/SHA256SUMS.txt) 校验。详见[安装与回退指南](https://github.com/kongshan-zhuyu/kettu-plugins/blob/kettu-pulse-v1.4.0/plugins/kettu-pulse/README.md)。

首次安装社区版时，请在托盘「绑定社区来源」中核对以下条目和发布者。

```text
kettu:seipiiwuhs @kongshan-zhuyu/kettu-pulse
```

### 社区短说明

1.4.0 全面升级 Windows 胶囊视觉与交互：全新插件图标、15 家品牌矢量图标、暖橙 8 相位运行点阵、收起态绿色进度环、对齐的 408px 展开卡片，以及固定透明画布无闪烁悬停过渡。无新增权限；图钉移至托盘「固定展开」。请确认插件与 Windows 程序同为 1.4.0 后再升级。

## 1.3.0

### GitHub Release 正文

Kettu Pulse 1.3.0 让 Windows 桌面的进度条更少遮挡鼠标，也让等待审批和多会话进度更容易辨认。

- **鼠标和固定**　收起时点击可直接落到下方窗口。停留约 180 毫秒展开，移出约 400 毫秒收起。点击会话只选中该行，点图钉才固定。移除了图钉旁的上箭头，托盘仍可临时避让。
- **外观与进度**　在市场设置里切换经典黑、流光或极简光带，调整动效、亮度和速度。单会话使用两行详情，多会话按行展示进度。极简光带贴近屏幕可用边缘，只显示当前优先会话的真实计划比例。没有计划时仅显示流光。其他会话结束时，正在运行的状态仍然可见。
- **连接与审批**　首次启动可通过设置向导选择是否连接。只有等待提示时，「去 Kettu 处理 ↗」可返回主窗口。符合条件的命令请求使用独立卡片，只有本人明确点击才转达决定。处理完会收起旧详情，下一张新卡仍会提示。
- **断线与排队**　插件在本次运行中最多缓存 64 张卡，每批最多传送 8 张。冷启动或重连后仍可恢复有效请求，首次收到起最多 5 分钟，重复通知不延时。修复累计 4096 个请求后停止接收、调整常规设置清空卡片和无效标题堵住后续请求的问题。

**升级前**请先在 Kettu 处理完未决请求，退出托盘程序并备份旧版。社区用户从 1.1.3 升级需审阅新增脚本及会话摘要、会话内容、自定义网络和代答请求权限。请沿用原来源，将插件和 Windows x64 程序一起更新至 1.3.0。社区版尚未上架时请保留原配套版本。仅看进度可留空连接地址，已有手动配对请保留原地址和密钥。

下载 [KettuPulse.exe](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.3.0/KettuPulse.exe) 或 [便携 ZIP](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.3.0/KettuPulse-1.3.0-windows-x64.zip)，请先用 [SHA256SUMS.txt](https://github.com/kongshan-zhuyu/kettu-plugins/releases/download/kettu-pulse-v1.3.0/SHA256SUMS.txt) 校验。详见[安装与回退指南](https://github.com/kongshan-zhuyu/kettu-plugins/blob/kettu-pulse-v1.3.0/plugins/kettu-pulse/README.md)。

首次安装社区版时，请在托盘「绑定社区来源」中核对以下条目和发布者。

```text
kettu:seipiiwuhs @kongshan-zhuyu/kettu-pulse
```

### 社区短说明

1.3.0 新增经典黑、流光、极简光带和首次连接向导。收起时鼠标可穿透，悬停查看详情，图钉固定。改进多会话进度、命令审批排队和断线恢复。从 1.1.3 升级请审阅新增脚本权限，并另装同版 Windows 程序。仅看进度可不连接，审批需在 Kettu 单独开启。

## 1.2.0

- 重排多会话列表。1–4 条显示两行详情，5–6 条切换为紧凑行，超过 6 条才显示更多入口。移除重复计数、空审批徽章和常驻连接页脚。
- 新增独立审批卡、倒计时、长命令滚动和过期提示，修复卡片越界与页脚占位。只有用户明确点击才能转达支持的命令决定。
- 新增可选本机连接、结束原因、分级通知与脱敏回复预览。首次保存带指纹的地址后在后台自动认证。已有手动配对继续优先使用。
- 插件新增脚本和四项权限。请先[核对权限并按原来源升级两端](plugins/kettu-pulse/README.md)。社区仍在审核时保留原版本。未连接时继续使用快照，真实审批以 Kettu 原会话为准。

## 1.1.3

新增托盘与灵动岛的问题反馈入口。
