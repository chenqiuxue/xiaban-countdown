# 下班倒计时 · Xiaban Countdown

一个跨平台的工作日下班倒计时小工具：**上班时间到点自动出现，下班时间到点自动退出。**
不联网、不读日历，全部状态都在本机。

- **macOS**：常驻顶部菜单栏（Swift + AppKit，单文件，无第三方依赖）
- **Windows**：系统托盘图标 + 桌面顶部悬浮倒计时条（C# WinForms，单文件，仅依赖系统自带 .NET Framework 4.x）

![preview](assets/preview.png)

## 功能

- 工作日 **08:30** 自动启动，显示 `距下班 2:48:34`，每秒刷新
- 工作日 **17:30** 到点自动退出程序，图标消失
- 上班时间之前、周末不显示
- 点开菜单可看：今日进度条 + 百分比、当前工作时段
- 菜单内可随时**调整上下班时间**、切换**常用时段**、开关**登录时自动启动**
- macOS 不占 Dock、不抢焦点；Windows 悬浮条可拖动、置顶、不进 Alt+Tab

## 时间规则

| 时间 | 行为 |
| --- | --- |
| 工作日 08:30 之前 | 不显示（到 08:30 自动出现） |
| 工作日 08:30 – 17:30 | 显示 `距下班 HH:MM:SS` |
| 工作日 17:30 | 程序自动退出 |
| 周六 / 周日 | 不显示（即使被启动也会立即退出） |

> 默认时段为 08:30 – 17:30，可在菜单里修改并持久化；
> 17:30 – 次日 08:30 之间手动双击打开会直接退出，属预期行为。

## 下载安装

到 [Releases](../../releases) 下载对应平台的压缩包：

| 平台 | 文件 | 要求 |
| --- | --- | --- |
| macOS | `XiabanCountdown-macos-universal.zip` | macOS 13+，Apple Silicon / Intel 通用 |
| Windows | `XiabanCountdown-win.zip` | Windows 10 / 11（自带 .NET Framework 4.x 即可） |

### macOS

1. 解压后把 `XiabanCountdown.app` 拖进「应用程序」文件夹
2. 首次打开若被 Gatekeeper 拦截（应用未做 Apple Developer ID 签名），执行：

   ```bash
   xattr -dr com.apple.quarantine /Applications/XiabanCountdown.app
   ```

   或右键 App →「打开」一次即可
3. 工作时段内点开菜单栏 → 勾选「登录时自动启动」，之后每天 08:30 自动出现、17:30 自动退出

### Windows

1. 解压得到 `XiabanCountdown.exe`（单文件，可放到任意目录）
2. 工作时段内双击运行：系统托盘出现图标，屏幕右上角出现悬浮倒计时条
   - 悬浮条可按住拖动，位置会被记住
   - 托盘图标或悬浮条上**右键**打开菜单
3. 若 SmartScreen 提示「已保护你的电脑」，点「更多信息 → 仍要运行」（exe 未做代码签名）
4. 菜单里勾选「登录时自动启动」：写入 `HKCU\...\Run` 并在任务计划程序创建 `XiabanCountdown` 任务（周一至周五 08:30 启动）

## 菜单说明（两端一致）

| 菜单项 | 说明 |
| --- | --- |
| 今日进度 ▓▓▓▓▓░░░░░ 68% | 上班以来已过去的时间占比 |
| 工作时段 08:30 – 17:30 · 周五 | 当前配置与星期 |
| 调整上下班时间… | 弹窗修改上班/下班时刻，改完即生效并同步自启定时 |
| 常用时段 | 08:30–17:30 / 09:00–18:00 / 09:00–17:30 / 08:30–17:00 / 09:00–18:30 / 10:00–19:00 |
| 登录时自动启动 | 开关开机自启（macOS：LaunchAgent；Windows：注册表 Run + 计划任务） |
| 退出下班倒计时 | 退出程序 |

## 从源码构建

```bash
git clone https://github.com/chenqiuxue/xiaban-countdown.git
cd xiaban-countdown
```

### macOS

需要 macOS 13+ 和 Xcode Command Line Tools（`xcode-select --install`）：

```bash
bash build.sh          # 交叉编译 arm64 + x86_64 并用 lipo 合成通用二进制
open XiabanCountdown.app
```

### Windows

在仓库根目录打开 PowerShell（依赖 Windows 自带的 .NET Framework 4.x，无需安装 SDK）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build-windows.ps1
.\XiabanCountdown.exe
```

## 实现说明

**macOS**

- 源码：`Sources/xiaban_countdown.swift`（单文件，约 390 行，AppKit + Timer 每秒刷新）
- 配置：`~/Library/Preferences/com.xiaochen.xiaban-countdown.plist`（`startMin` / `endMin`，自 0 点起的分钟数）
- 自启：`~/Library/LaunchAgents/com.xiaochen.xiaban-countdown.plist`
  - `RunAtLoad = true`：登录后若在工作时段则直接显示
  - `StartCalendarInterval`：周一至周五每天 08:30 自动拉起

**Windows**

- 源码：`Sources/xiaban_countdown_windows.cs`（单文件，WinForms + NotifyIcon）
- 配置：注册表 `HKCU\Software\XiabanCountdown`（`StartMin` / `EndMin` / `PosX` / `PosY`）
- 自启：`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（登录启动）+ 计划任务 `XiabanCountdown`（周一至周五 08:30 启动）
- 单实例保护：命名 Mutex

两端都不读写网络，无任何遥测。

## 项目结构

```
.
├── Sources/
│   ├── xiaban_countdown.swift          # macOS 源码（Swift/AppKit）
│   └── xiaban_countdown_windows.cs     # Windows 源码（C#/WinForms）
├── assets/                             # 图标（icns / ico / png）与效果预览
├── build.sh                            # macOS 构建脚本（通用二进制）
├── build-windows.ps1                   # Windows 构建脚本（.NET Framework csc）
├── .github/workflows/build.yml         # CI：推送构建，打 tag 自动发 Release
├── LICENSE                             # MIT
└── README.md
```

## 发布 Release

推送 `v*` 标签即自动构建 macOS 与 Windows 两个平台并生成 Release 附件：

```bash
git tag v1.0.0
git push origin v1.0.0
```

## 已知限制

- 两端均未做代码签名/公证，首次运行需手动放行（macOS：去 quarantine；Windows：SmartScreen）
- 仅按周一到周五工作制处理，暂不支持法定节假日/调休
- Windows 版未做实机运行测试，如遇问题欢迎提 Issue

## License

[MIT](LICENSE)