import Cocoa

// 下班倒计时 · macOS 菜单栏版
// 默认：周一至周五 08:30–17:30
//   - 08:30 到点开始显示倒计时
//   - 17:30 到点自动退出程序
//   - 非工作日不显示（周日~周六中仅周一至周五生效）

private let cal = Calendar.current

// MARK: - 配置

struct WorkConfig {
    var startMin: Int
    var endMin: Int
    static let defaultStart = 8 * 60 + 30   // 08:30
    static let defaultEnd = 17 * 60 + 30    // 17:30

    static var current: WorkConfig {
        let d = UserDefaults.standard
        let s = d.object(forKey: "startMin") as? Int ?? defaultStart
        let e = d.object(forKey: "endMin") as? Int ?? defaultEnd
        return WorkConfig(startMin: s, endMin: e)
    }

    func save() {
        UserDefaults.standard.set(startMin, forKey: "startMin")
        UserDefaults.standard.set(endMin, forKey: "endMin")
    }
}

// MARK: - 时间计算

func isWorkday(_ date: Date) -> Bool {
    let wd = cal.component(.weekday, from: date)
    return wd >= 2 && wd <= 6 // 周一到周五
}

func dateAt(_ day: Date, minutes: Int) -> Date {
    cal.date(byAdding: .minute, value: minutes, to: cal.startOfDay(for: day))!
}

func hm(_ minutes: Int) -> String {
    return String(format: "%02d:%02d", minutes / 60, minutes % 60)
}

func fmtShort(_ secs: TimeInterval) -> String {
    let total = max(0, Int(secs))
    let h = total / 3600
    let m = (total % 3600) / 60
    let s = total % 60
    return String(format: "%d:%02d:%02d", h, m, s)
}

func progressBar(_ p: Double, cells: Int = 10) -> String {
    let filled = Int((p * Double(cells)).rounded())
    let f = max(0, min(cells, filled))
    return String(repeating: "▓", count: f) + String(repeating: "░", count: cells - f)
}

func weekdayName(_ date: Date) -> String {
    let names = ["周日", "周一", "周二", "周三", "周四", "周五", "周六"]
    return names[cal.component(.weekday, from: date) - 1]
}

// MARK: - 开机自启（登录启动 + 每个工作日上班时间定时拉起）

let launchAgentLabel = "com.xiaochen.xiaban-countdown"

var launchAgentPath: String {
    return NSHomeDirectory() + "/Library/LaunchAgents/\(launchAgentLabel).plist"
}

func isAutoStartEnabled() -> Bool {
    return FileManager.default.fileExists(atPath: launchAgentPath)
}

/// 写入 LaunchAgent：登录时启动 + 周一到周五每天 startMin 定时启动
func writeLaunchAgent(cfg: WorkConfig) -> Bool {
    let exe = Bundle.main.executablePath ?? CommandLine.arguments[0]
    // launchd 的 Weekday：0/7=周日，1=周一 … 5=周五，6=周六
    var intervals: [[String: Int]] = []
    for wd in 1...5 {
        intervals.append(["Weekday": wd, "Hour": cfg.startMin / 60, "Minute": cfg.startMin % 60])
    }
    let plist: [String: Any] = [
        "Label": launchAgentLabel,
        "ProgramArguments": [exe],
        "RunAtLoad": true,
        "KeepAlive": false,
        "LimitLoadToSessionType": "Aqua",
        "StartCalendarInterval": intervals
    ]
    do {
        let dir = (launchAgentPath as NSString).deletingLastPathComponent
        try FileManager.default.createDirectory(atPath: dir, withIntermediateDirectories: true)
        let data = try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
        try data.write(to: URL(fileURLWithPath: launchAgentPath))
        return true
    } catch {
        return false
    }
}

func removeLaunchAgent() {
    let p = Process()
    p.executableURL = URL(fileURLWithPath: "/bin/launchctl")
    p.arguments = ["bootout", "gui/\(getuid())/\(launchAgentLabel)"]
    try? p.run()
    p.waitUntilExit()
    try? FileManager.default.removeItem(atPath: launchAgentPath)
}

/// 注册到 launchd（若已注册则忽略失败）
func loadLaunchAgent() {
    let p = Process()
    p.executableURL = URL(fileURLWithPath: "/bin/launchctl")
    p.arguments = ["bootstrap", "gui/\(getuid())", launchAgentPath]
    try? p.run()
    p.waitUntilExit()
}

// MARK: - AppDelegate

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    var statusItem: NSStatusItem!
    var timer: Timer?
    var menu: NSMenu!

    var detailItem: NSMenuItem!
    var periodItem: NSMenuItem!
    var presetItems: [NSMenuItem] = []
    var autoStartItem: NSMenuItem!

    let presets: [(Int, Int)] = [
        (8 * 60 + 30, 17 * 60 + 30),
        (9 * 60, 18 * 60),
        (9 * 60, 17 * 60 + 30),
        (8 * 60 + 30, 17 * 60),
        (9 * 60, 18 * 60 + 30),
        (10 * 60, 19 * 60)
    ]

    func applicationDidFinishLaunching(_ notification: Notification) {
        // 防多开
        if let bid = Bundle.main.bundleIdentifier {
            let others = NSRunningApplication.runningApplications(withBundleIdentifier: bid).filter { $0 != NSRunningApplication.current }
            if !others.isEmpty {
                NSApp.terminate(nil)
                return
            }
        }

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let btn = statusItem.button {
            btn.font = NSFont.monospacedDigitSystemFont(ofSize: 13, weight: .medium)
        }

        menu = NSMenu()
        menu.delegate = self
        menu.autoenablesItems = false

        detailItem = NSMenuItem(title: "", action: nil, keyEquivalent: "")
        detailItem.isEnabled = false
        menu.addItem(detailItem)

        periodItem = NSMenuItem(title: "", action: nil, keyEquivalent: "")
        periodItem.isEnabled = false
        menu.addItem(periodItem)

        menu.addItem(NSMenuItem.separator())

        let adjust = NSMenuItem(title: "调整上下班时间…", action: #selector(adjustTime), keyEquivalent: "")
        adjust.target = self
        adjust.isEnabled = true
        menu.addItem(adjust)

        // 常用时段子菜单
        let presetMenu = NSMenu()
        presetMenu.autoenablesItems = false
        for (i, p) in presets.enumerated() {
            let item = NSMenuItem(title: "\(hm(p.0)) – \(hm(p.1))", action: #selector(applyPreset(_:)), keyEquivalent: "")
            item.target = self
            item.tag = i
            item.isEnabled = true
            presetMenu.addItem(item)
            presetItems.append(item)
        }
        let presetRoot = NSMenuItem(title: "常用时段", action: nil, keyEquivalent: "")
        presetRoot.submenu = presetMenu
        presetRoot.isEnabled = true
        menu.addItem(presetRoot)

        menu.addItem(NSMenuItem.separator())

        autoStartItem = NSMenuItem(title: "登录时自动启动", action: #selector(toggleAutoStart), keyEquivalent: "")
        autoStartItem.target = self
        autoStartItem.isEnabled = true
        menu.addItem(autoStartItem)

        menu.addItem(NSMenuItem.separator())

        let quit = NSMenuItem(title: "退出下班倒计时", action: #selector(quit), keyEquivalent: "q")
        quit.target = self
        quit.isEnabled = true
        menu.addItem(quit)

        statusItem.menu = menu

        // 先判定一次：不在工作时段直接退出
        if !inWorkWindow(Date()) {
            NSApp.terminate(nil)
            return
        }

        refresh()
        timer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.tick()
        }
        RunLoop.main.add(timer!, forMode: .common)
    }

    /// 当前是否处于「工作日 + 上班时间之后 + 下班时间之前」
    func inWorkWindow(_ now: Date) -> Bool {
        guard isWorkday(now) else { return false }
        let today = cal.startOfDay(for: now)
        let cfg = WorkConfig.current
        let start = dateAt(today, minutes: cfg.startMin)
        let end = dateAt(today, minutes: cfg.endMin)
        return now >= start && now < end
    }

    /// 每秒触发：到点显示、到点退出
    func tick() {
        let now = Date()
        let cfg = WorkConfig.current

        // 周末或工作日已到/过了下班时间 → 自动退出程序
        if !isWorkday(now) {
            NSApp.terminate(nil)
            return
        }
        let today = cal.startOfDay(for: now)
        let start = dateAt(today, minutes: cfg.startMin)
        let end = dateAt(today, minutes: cfg.endMin)

        if now >= end {
            NSApp.terminate(nil)
            return
        }
        if now < start {
            // 还没到上班时间：不显示图标，等到点自动出现
            if statusItem.isVisible { statusItem.isVisible = false }
            return
        }
        if !statusItem.isVisible { statusItem.isVisible = true }
        refresh()
    }

    func refresh() {
        let now = Date()
        let cfg = WorkConfig.current
        let today = cal.startOfDay(for: now)
        let start = dateAt(today, minutes: cfg.startMin)
        let end = dateAt(today, minutes: cfg.endMin)
        guard now >= start, now < end else { return }

        let rem = end.timeIntervalSince(now)
        let total = max(1, end.timeIntervalSince(start))
        let p = max(0, min(1, now.timeIntervalSince(start) / total))

        statusItem.button?.title = "距下班 " + fmtShort(rem)
        detailItem.title = "今日进度 \(progressBar(p)) \(Int(p * 100))%"
        periodItem.title = "工作时段 \(hm(cfg.startMin)) – \(hm(cfg.endMin)) · \(weekdayName(now))"

        for (i, item) in presetItems.enumerated() {
            let pp = presets[i]
            item.state = (pp.0 == cfg.startMin && pp.1 == cfg.endMin) ? .on : .off
        }
    }

    func menuWillOpen(_ menu: NSMenu) {
        refresh()
        autoStartItem.state = isAutoStartEnabled() ? .on : .off
    }

    // MARK: 动作

    func configChanged() {
        refresh()
        // 若已开启自启，按新的上班时间重写定时任务（下次登录/重启后生效）
        if isAutoStartEnabled() {
            _ = writeLaunchAgent(cfg: WorkConfig.current)
        }
    }

    @objc func applyPreset(_ sender: NSMenuItem) {
        let p = presets[sender.tag]
        WorkConfig(startMin: p.0, endMin: p.1).save()
        configChanged()
    }

    @objc func toggleAutoStart() {
        let want = !isAutoStartEnabled()
        if want {
            if writeLaunchAgent(cfg: WorkConfig.current) {
                loadLaunchAgent()
            }
        } else {
            removeLaunchAgent()
        }
        autoStartItem.state = isAutoStartEnabled() ? .on : .off
    }

    @objc func quit() {
        NSApp.terminate(nil)
    }

    @objc func adjustTime() {
        NSApp.activate(ignoringOtherApps: true)

        let cfg = WorkConfig.current
        let alert = NSAlert()
        alert.messageText = "调整上下班时间"
        alert.informativeText = "周一至周五生效：上班时间开始显示，下班时间自动退出程序。"
        alert.addButton(withTitle: "保存")
        alert.addButton(withTitle: "取消")

        let container = NSView(frame: NSRect(x: 0, y: 0, width: 280, height: 74))

        let startLabel = NSTextField(labelWithString: "上班时间")
        startLabel.frame = NSRect(x: 0, y: 44, width: 70, height: 22)
        container.addSubview(startLabel)

        let startPicker = makeTimePicker(minutes: cfg.startMin)
        startPicker.frame = NSRect(x: 130, y: 40, width: 120, height: 28)
        container.addSubview(startPicker)

        let endLabel = NSTextField(labelWithString: "下班时间")
        endLabel.frame = NSRect(x: 0, y: 8, width: 70, height: 22)
        container.addSubview(endLabel)

        let endPicker = makeTimePicker(minutes: cfg.endMin)
        endPicker.frame = NSRect(x: 130, y: 4, width: 120, height: 28)
        container.addSubview(endPicker)

        alert.accessoryView = container
        alert.window.initialFirstResponder = startPicker

        let resp = alert.runModal()
        if resp == .alertFirstButtonReturn {
            let s = minutesFromPicker(startPicker)
            let e = minutesFromPicker(endPicker)
            if e <= s {
                let warn = NSAlert()
                warn.messageText = "下班时间需要晚于上班时间"
                warn.addButton(withTitle: "好")
                warn.runModal()
                return
            }
            WorkConfig(startMin: s, endMin: e).save()
            configChanged()
        }
    }

    func makeTimePicker(minutes: Int) -> NSDatePicker {
        let p = NSDatePicker()
        p.datePickerStyle = .textFieldAndStepper
        p.datePickerElements = .hourMinute
        p.isBezeled = true
        p.dateValue = cal.date(bySettingHour: minutes / 60, minute: minutes % 60, second: 0, of: Date()) ?? Date()
        return p
    }

    func minutesFromPicker(_ p: NSDatePicker) -> Int {
        let c = cal.dateComponents([.hour, .minute], from: p.dateValue)
        return (c.hour ?? 0) * 60 + (c.minute ?? 0)
    }
}

// MARK: - 入口

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()