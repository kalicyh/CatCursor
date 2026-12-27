import AppKit
import Carbon.HIToolbox
import SwiftUI

final class App: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate {
    let model = Model()
    var overlay: Overlay!, item: NSStatusItem!, window: NSWindow?
    private var panel: MenuPanel?
    private var hotKey: EventHotKeyRef?, iconWork: DispatchWorkItem?
    private let iconQueue = DispatchQueue(label: "local.catcursor.icons", qos: .utility)

    func applicationDidFinishLaunching(_ n: Notification) {
        let me = Bundle.main.bundleIdentifier ?? ""
        if !me.isEmpty, NSRunningApplication.runningApplications(withBundleIdentifier: me).count > 1 { NSApp.terminate(nil); return }
        overlay = Overlay(model: model)
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        item.button?.target = self; item.button?.action = #selector(openMenu); item.button?.sendAction(on: [.leftMouseDown, .rightMouseDown])
        model.onToggle = { [weak self] on in on ? self?.overlay.start() : self?.overlay.stop() }
        model.onStyle = { [weak self] in self?.refreshIcons() }
        model.onLanguage = { [weak self] in self?.buildMainMenu(); self?.refreshStudio() }
        model.onLook = { [weak self] in
            self?.refreshStudio()
            self?.overlay.yarn.recolor()
            self?.refreshIcons()
        }
        refreshIcons(); registerHotKey(); buildMainMenu()
        if CommandLine.arguments.contains("--selftest") { SelfTest.run(overlay, model); return }
        if model.enabled { overlay.start() }
        let login = NSAppleEventManager.shared().currentAppleEvent?.paramDescriptor(forKeyword: keyAEPropData)?.enumCodeValue == keyAELaunchedAsLogInItem
        if !login, !CommandLine.arguments.contains("--background") { openStudio() }
        if let i = CommandLine.arguments.firstIndex(of: "--snapstudio"), CommandLine.arguments.count > i + 1 {
            let p = CommandLine.arguments[i + 1]
            DispatchQueue.main.asyncAfter(deadline: .now() + 2.5) { SelfTest.snap(self.window!.windowNumber, p); print("arrow visible:", SystemPointer.visible); NSApp.terminate(nil) }
        }
    }
    func applicationWillTerminate(_ n: Notification) { model.save(); overlay?.stop() }
    func applicationShouldHandleReopen(_ a: NSApplication, hasVisibleWindows f: Bool) -> Bool { openStudio(); return true }

    /// The menu bar and Dock icons follow the chosen style.
    private func refreshIcons() {
        iconWork?.cancel()
        let w = DispatchWorkItem { [weak self] in
            guard let self else { return }
            let s = self.model.current, look = self.model.look
            let apply: (CGImage?, CGImage?) -> Void = { [weak self] headImg, appImg in
                guard let self, self.model.current == s, self.model.look == look else { return }
                if let i = headImg {
                    let g = NSImage(cgImage: i, size: NSSize(width: 22, height: 22))
                    g.accessibilityDescription = "CatCursor"
                    self.item.button?.image = g
                }
                if let i = appImg { NSApp.applicationIconImage = NSImage(cgImage: i, size: NSSize(width: 256, height: 256)) }
            }
            if s.animal == .picture {
                apply(Still.head(s, px: 66), Still.appIcon(s, px: 512, look: look))
            } else {
                self.iconQueue.async {
                    let h = Still.head(s, px: 66)
                    let a = Still.appIcon(s, px: 512, look: look)
                    DispatchQueue.main.async { apply(h, a) }
                }
            }
        }
        iconWork = w; DispatchQueue.main.asyncAfter(deadline: .now() + 0.1, execute: w)
    }

    private func refreshStudio() {
        window?.title = L("studio.title")
        window?.backgroundColor = NSColor(hex: model.look.pageHex)
        (window?.contentViewController as? ControlCenterController)?.refreshAppearance()
    }

    @objc func openMenu() {
        guard let b = item.button else { return }
        if NSApp.currentEvent?.type == .rightMouseDown || NSApp.currentEvent?.modifierFlags.contains(.control) == true {
            panel?.close()
            let menu = NSMenu()
            menuNeedsUpdate(menu)
            menu.popUp(positioning: nil, at: NSPoint(x: 0, y: b.isFlipped ? b.bounds.height : 0), in: b)
            return
        }
        if let p = panel { p.close(); return }
        let v = CatMenu(model: model, yarnOut: overlay.yarn.present, throwYarn: { [weak self] in self?.panel?.close(); self?.yarn() }, customize: { [weak self] in self?.panel?.close(); self?.openStudio() }, quit: { NSApp.terminate(nil) })
        let p = MenuPanel(v, under: b) { [weak self] in self?.panel = nil; self?.item.button?.highlight(false) }
        panel = p; p.makeKeyAndOrderFront(nil); DispatchQueue.main.async { p.makeFirstResponder(nil); b.highlight(self.panel != nil) }      // no ring around the first slider until Tab is pressed
    }

    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        func add(_ t: String, _ a: Selector, _ on: Bool = false, key: String = "") {
            let i = NSMenuItem(title: t, action: a, keyEquivalent: key)
            i.target = self; i.state = on ? .on : .off; m.addItem(i)
        }

        add(L("studio.open"), #selector(openStudio), key: ",")
        let t = NSMenuItem(title: model.enabled ? L("studio.stop") : L("studio.start"), action: #selector(toggle), keyEquivalent: "c")
        t.keyEquivalentModifierMask = [.control, .option, .command]; t.target = self; m.addItem(t)
        m.addItem(.separator())

        // Characters submenu (all presets + custom), ordered by category
        let styles = NSMenuItem(title: L("studio.styles", ["count": String(Style.builtins.count)]), action: nil, keyEquivalent: ""), sub = NSMenu()
        func header(_ t: String) { let h = NSMenuItem(title: t, action: nil, keyEquivalent: ""); h.isEnabled = false; sub.addItem(h) }
        // The groups come straight from the species catalogue, so the menu and the
        // gallery always agree on what is in each group.
        let order = AnimalGroup.allCases
        var firstGroup = true
        for grp in order {
            let items = model.all.filter { $0.group == grp }
            guard !items.isEmpty else { continue }
            if !firstGroup { sub.addItem(.separator()) }
            firstGroup = false
            header(grp.label)
            for s in items {
                let i = NSMenuItem(title: s.displayName, action: #selector(pick(_:)), keyEquivalent: "")
                i.target = self; i.representedObject = s.id; i.state = s.id == model.selected ? .on : .off
                let g = Thumbs.image(s).copy() as! NSImage; g.size = NSSize(width: 26, height: 26); i.image = g
                sub.addItem(i)
            }
        }
        styles.submenu = sub; m.addItem(styles)

        // Pet size submenu (S / M / L)
        let sizeMenu = NSMenuItem(title: L("cursor.size"), action: nil, keyEquivalent: ""), sizeSub = NSMenu()
        for (label, val) in [(L("studio.small") + " (52pt)", 52.0), (L("studio.medium") + " (72pt)", 72.0), (L("studio.large") + " (108pt)", 108.0)] {
            let i = NSMenuItem(title: label, action: #selector(pickSize(_:)), keyEquivalent: "")
            i.target = self; i.representedObject = val; i.state = abs(model.size - val) < 8 ? .on : .off
            sizeSub.addItem(i)
        }
        sizeMenu.submenu = sizeSub; m.addItem(sizeMenu)

        m.addItem(.separator())
        add(overlay.yarn.present ? L("menu.yarnAway") : L("menu.yarnThrow"), #selector(yarn))
        m.items.last?.isEnabled = model.enabled
        add(L("stage.perch"), #selector(togglePerch), model.windowPerching)
        add(L("stage.bones"), #selector(toggleBones), model.showBones)
        add(model.sounds ? L("studio.sound", ["volume": String(Int(model.soundVolume * 100))]) : L("studio.muted"), #selector(toggleSounds), model.sounds)
        m.addItem(.separator())
        add(L("menu.quit"), #selector(quit), key: "q")
        m.autoenablesItems = false
    }

    @objc func toggle() { model.enabled.toggle() }
    @objc func toggleSounds() { model.sounds.toggle(); if model.sounds { model.sound(.meow) } }
    @objc func toggleBones() { model.showBones.toggle() }
    @objc func togglePerch() { model.windowPerching.toggle() }
    @objc func pick(_ i: NSMenuItem) { if let s = i.representedObject as? String { model.selected = s } }
    @objc func pickSize(_ i: NSMenuItem) { if let v = i.representedObject as? Double { model.size = v } }
    @objc func yarn() { overlay.yarn.present ? overlay.yarn.remove() : overlay.yarn.toss(from: NSEvent.mouseLocation) }
    @objc func quit() { NSApp.terminate(nil) }

    @objc func openStudio() {
        if window == nil {
            let w = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 1020, height: 760), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
            w.title = L("studio.title")
            w.minSize = NSSize(width: 920, height: 700)
            w.isReleasedWhenClosed = false
            w.delegate = self
            w.backgroundColor = NSColor(hex: model.look.pageHex)
            w.contentViewController = ControlCenterController(model: model, overlay: overlay)
            w.center()
            window = w
        }
        NSApp.setActivationPolicy(.regular)
        window?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }
    func windowWillClose(_ n: Notification) { model.save(); window?.contentViewController = nil; window = nil; NSApp.setActivationPolicy(.accessory) }

    private func buildMainMenu() {
        let main = NSMenu(), a = NSMenuItem(), e = NSMenuItem(), w = NSMenuItem(); main.items = [a, e, w]
        let am = NSMenu(); am.addItem(withTitle: L("menu.hide"), action: #selector(NSApplication.hide(_:)), keyEquivalent: "h"); am.addItem(withTitle: L("menu.quit"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"); a.submenu = am
        let em = NSMenu(title: L("menu.edit")); for (t, s, k) in [(L("menu.undo"), "undo:", "z"), (L("menu.cut"), "cut:", "x"), (L("menu.copy"), "copy:", "c"), (L("menu.paste"), "paste:", "v"), (L("menu.selectAll"), "selectAll:", "a")] { em.addItem(withTitle: t, action: Selector(s), keyEquivalent: k) }; e.submenu = em
        let wm = NSMenu(title: L("menu.window")); wm.addItem(withTitle: L("menu.close"), action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w"); wm.addItem(withTitle: L("menu.minimize"), action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m"); w.submenu = wm
        NSApp.mainMenu = main
    }
    private func registerHotKey() {
        var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, _, p in Unmanaged<App>.fromOpaque(p!).takeUnretainedValue().toggle(); return noErr }, 1, &spec, Unmanaged.passUnretained(self).toOpaque(), nil)
        RegisterEventHotKey(UInt32(kVK_ANSI_C), UInt32(controlKey | optionKey | cmdKey), EventHotKeyID(signature: 0x43415443, id: 1), GetApplicationEventTarget(), 0, &hotKey)
    }
}

let args = CommandLine.arguments
if let i = args.firstIndex(of: "--toys"), args.count > i + 1 { Still.toys(args[i + 1]); exit(0) }
if let i = args.firstIndex(of: "--sheet"), args.count > i + 1 { Still.sheet(args[i + 1]); exit(0) }
if let i = args.firstIndex(of: "--heroes"), args.count > i + 1 { Still.heroes(args[i + 1]); exit(0) }
if let i = args.firstIndex(of: "--chars"), args.count > i + 1 { exit(Still.chars(args[i + 1]) ? 0 : 1) }
if args.contains("--layoutcheck") {
    let ok = Renderer.checkLayout()
    print(ok ? "PASS Metal layout: Prim 96, Uniforms 304" : "FAIL Metal layout")
    exit(ok ? 0 : 1)
}
if args.contains("--framingcheck") { exit(FramingCheck.run() ? 0 : 1) }
if let i = args.firstIndex(where: { ["--thumb", "--views", "--snappet"].contains($0) }) {
    guard args.count > i + 2 else { exit(1) }
    let snap = args[i] == "--snappet", id = args[i + (snap ? 2 : 1)], path = args[i + (snap ? 1 : 2)]
    guard let s = Style.builtins.first(where: { $0.id == id || $0.name == id || Style.zhNames[$0.id] == id || $0.shortName == id }) else {
        print("No such character: \(id)"); exit(1)
    }
    if snap {
        guard let act = Act(rawValue: args.count > i + 3 ? args[i + 3] : "idle") else { exit(1) }
        exit(SelfTest.snapPet(s, act, path) ? 0 : 1)
    }
    if args[i] == "--views" { exit(Still.chars(path, only: s) ? 0 : 1) }
    guard let image = Still.thumbnail(s) else { exit(1) }
    exit(Still.png(image, path) ? 0 : 1)
}
if let i = args.firstIndex(of: "--char"), args.count > i + 2 { Still.char(args[i + 1], args[i + 2]); exit(0) }
if let i = args.firstIndex(of: "--measure"), args.count > i + 1 { AnimMeasure.run(args[i + 1]); exit(0) }
if args.contains("--pointersize") { PointerSizeCheck.run(); exit(0) }
if let i = args.firstIndex(of: "--icon"), args.count > i + 2 { if let g = Still.appIcon(Style.builtins[0], px: Int(args[i + 1])!) { Still.png(g, args[i + 2]) }; exit(0) }
if args.contains("--logictest") { exit(SelfTest.logic() ? 0 : 1) }
let app = NSApplication.shared, delegate = App()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
