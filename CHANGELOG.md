# Kettu Pulse 更新日志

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
