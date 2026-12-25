# 下班倒计时 · Xiaban Countdown

一个常驻 macOS 顶部菜单栏的小工具：**上班时间到点自动出现，下班时间到点自动退出。**
纯 Swift + AppKit 单文件实现，无第三方依赖，不联网、不读日历，全部状态都在本机。

![preview](assets/preview.png)

## 功能

- 工作日 **08:30** 自动启动（launchd 定时任务），菜单栏出现 `距下班 2:48:34`，每秒刷新
- 工作日 **17:30** 到点自动退出程序，菜单栏图标消失
- 上班时间之前、周末不显示
- 点开菜单可看：今日进度条 + 百分比、当前工作时段
- 菜单内可随时**调整上下班时间**、切换**常用时段**、开关**登录时自动启动**
- 原生菜单栏应用（`LSUIElement`），不占 Dock、不抢焦点

## 时间规则

| 时间 | 行为 |
| --- | --- |
| 工作日 08:30 之前 | 不显示图标（到 08:30 自动出现） |
| 工作日 08:30 – 17:30 | 菜单栏显示 `距下班 HH:MM:SS` |
| 工作日 17:30 | 程序自动退出 |
| 周六 / 周日 | 不显示（即使被启动也会立即退出） |

> 默认时段写死为 08:30 – 17:30，可在菜单里修改并持久化；
> 17:30 – 次日 08:30 之间手动双击打开会直接退出，属预期行为。

## 安装

### 方式一：下载 Release（推荐）

1. 到 [Releases](../../releases) 下载 `XiabanCountdown-universal.zip` 并解压
2. 把 `XiabanCountdown.app` 拖进「应用程序」文件夹
3. 首次打开若被 Gatekeeper 拦截（应用未做 Apple Developer ID 签名），执行：

   ```bash
   xattr -dr com.apple.quarantine /Applications/XiabanCountdown.app
   ```

   或右键 App →「打开」一次即可
4. 工作时段内点开菜单栏 → 勾选「登录时自动启动」，之后每天 08:30 自动出现、17:30 自动退出

### 方式二：从源码构建

需要 macOS 13+ 和 Xcode Command Line Tools（`xcode-select --install`）：

```bash
git clone https://github.com/<your-name>/xiaban-countdown.git
cd xiaban-countdown
bash build.sh
open XiabanCountdown.app
```

`build.sh` 会交叉编译 arm64 + x86_64 并用 `lipo` 合成通用二进制，支持 Apple Silicon 和 Intel Mac。

## 菜单说明

| 菜单项 | 说明 |
| --- | --- |
| 今日进度 ▓▓▓▓▓░░░░░ 68% | 上班以来已过去的时间占比 |
| 工作时段 08:30 – 17:30 · 周五 | 当前配置与星期 |
| 调整上下班时间… | 弹窗修改上班/下班时刻，改完即生效并同步自启定时 |
| 常用时段 | 08:30–17:30 / 09:00–18:00 / 09:00–17:30 / 08:30–17:00 / 09:00–18:30 / 10:00–19:00 |
| 登录时自动启动 | 开关 LaunchAgent（登录启动 + 每个工作日上班时间定时启动） |
| 退出下班倒计时 ⌘Q | 退出程序 |

## 实现说明

- 源码只有 `Sources/xiaban_countdown.swift` 一个文件，约 400 行，AppKit + Timer 每秒刷新
- 配置存在 `~/Library/Preferences/com.xiaochen.xiaban-countdown.plist`（`startMin` / `endMin`，单位：自 0 点起的分钟数）
- 「登录时自动启动」会写入 `~/Library/LaunchAgents/com.xiaochen.xiaban-countdown.plist`：
  - `RunAtLoad = true`：登录后若在工作时段则直接显示
  - `StartCalendarInterval`：周一至周五每天 08:30 自动拉起
  - 工作时间修改后，已加载的定时在下次登录生效
- 单实例保护：重复启动时第二个进程会自动退出
- 不读写网络，无任何遥测

## 项目结构

```
.
├── Sources/xiaban_countdown.swift   # 全部源码（Swift/AppKit）
├── assets/                          # 图标与效果预览
├── build.sh                         # 一键构建通用二进制 App
├── .github/workflows/build.yml      # CI：PR 构建，打 tag 自动发 Release
├── LICENSE                          # MIT
└── README.md
```

## 发布 Release

仓库已配置 GitHub Actions：推送 `v*` 标签即自动构建并生成 Release 附件。

```bash
git tag v1.0.0
git push origin v1.0.0
```

## 已知限制

- 未做 Apple Developer ID 签名与公证，其他 Mac 首次运行需手动放行（见上文）
- 仅按周一到周五工作制处理，暂不支持法定节假日/调休
- 菜单图标为系统字体文字，非独立图标集

## License

[MIT](LICENSE)