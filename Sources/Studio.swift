import AppKit
import SwiftUI
import UniformTypeIdentifiers

private var gold: Color { Look.now.accent }
private var pageBg: Color { Look.now.page }
private var cardBg: Color { Look.now.card }

private struct StudioBar: View {
    @ObservedObject var model: Model
    @State private var speaking = false

    var body: some View {
        HStack(spacing: 12) {
            Image(nsImage: Thumbs.image(model.current, 32))
            Text(model.current.shortName).font(.headline).lineLimit(1)
            Spacer()
            looks
            languages
        }.padding(.horizontal, 18).preferredColorScheme(.light)
    }

    /// Which way the settings look and move.
    private var looks: some View {
        HStack(spacing: 2) {
            ForEach(Look.allCases) { k in
                Button { withAnimation(.easeOut(duration: 0.15)) { model.look = k } } label: {
                    Group { if k == .yarn { Ball(side: 22) } else { BitView(part: .ears, f: 0.8, style: model.current, side: 24) } }.frame(width: 36, height: 28).background(Capsule().fill(model.look == k ? .white : .clear).shadow(color: .black.opacity(model.look == k ? 0.2 : 0), radius: 1.5, y: 0.5)).contentShape(Capsule())
                }.buttonStyle(.plain).help(L("look.title") + ": " + L("look.\(k.rawValue)")).accessibilityLabel(L("look.title") + ": " + L("look.\(k.rawValue)")).accessibilityAddTraits(model.look == k ? .isSelected : [])
            }
        }.padding(2).background(Capsule().fill(.black.opacity(0.08)))
    }

    /// The cat says hello in the language it speaks. People who can't read the current one still find it by its name.
    private var languages: some View {
        Button { speaking.toggle() } label: {
            HStack(spacing: 6) {
                Text(L("word.meow")).font(.system(size: 11.5, weight: .black, design: .rounded)).lineLimit(1).padding(.horizontal, 9).padding(.bottom, 6).frame(height: 28).background(Bubble().fill(.white)).background(Bubble().stroke(.black.opacity(0.14), lineWidth: 1)).offset(y: 2)
                Text(Lang.now?.name ?? "English").font(.system(size: 13, weight: .semibold)).lineLimit(1)
            }.fixedSize().contentShape(Rectangle())
        }.buttonStyle(.plain).foregroundStyle(.black).padding(.horizontal, 6).accessibilityLabel(L("language.title") + ": " + (Lang.now?.name ?? "English"))
        .popover(isPresented: $speaking, arrowEdge: .bottom) { LanguagePicker(model: model) { speaking = false } }
    }
}

private struct StudioPage: View {
    @ObservedObject var model: Model
    let page: AnyView
    var body: some View { page.preferredColorScheme(.light).tint(model.look.accent) }
}

struct Pill: ButtonStyle {
    var on = false
    private let look = Look.now
    func makeBody(configuration c: Configuration) -> some View {
        c.label.font(.system(size: 12, weight: on ? .semibold : .medium)).lineLimit(1).fixedSize()
            .padding(.horizontal, 11).frame(height: 27)
            .background(Capsule().fill(on ? look.accent : (c.isPressed ? Color.black.opacity(0.12) : look.card)))
            .foregroundStyle(on ? look.ink : .black).contentShape(Capsule())
    }
}

/// Shared state across the 4 native NSTabView tabs.
final class ControlCenterState: ObservableObject {
    @Published var mechAct: Act = .walk
    @Published var mechHeading: Float = -2.3
    @Published var mechFrame: Int = 0         // 0...23
    @Published var mechPlaying: Bool = true
    @Published var mechSpeed: Float = 1.0     // 0.25, 0.5, 1.0
    @Published var mechBones: Bool = true

    @Published var sheetAct: Act = .walk
    @Published var sheetHeading: Float = -2.3
    @Published var sheetBones: Bool = false

    @Published var playgroundTrigger: (act: Act, nonce: Int) = (.idle, 0)
    @Published var playgroundYarnResetNonce: Int = 0

    weak var tabView: NSTabView?

    func jumpToMechanism(act: Act, frame: Int, heading: Float, bones: Bool) {
        mechAct = act
        mechFrame = max(0, min(23, frame))
        mechHeading = heading
        mechBones = bones
        mechPlaying = false
        tabView?.selectTabViewItem(at: 2)
    }

    func triggerPlayground(_ act: Act) {
        playgroundTrigger = (act, playgroundTrigger.nonce + 1)
    }
}

/// Native 4-tab NSTabView controller for 「喵趣光标 · CatCursor 控制中心」.
final class ControlCenterController: NSViewController {
    let model: Model
    let overlay: Overlay
    let state = ControlCenterState()
    private let tabView = NSTabView()

    init(model: Model, overlay: Overlay) {
        self.model = model
        self.overlay = overlay
        super.init(nibName: nil, bundle: nil)
    }
    required init?(coder: NSCoder) { fatalError() }

    private let titles = ["studio.play", "studio.workshop", "studio.mechanism", "studio.sheet"]
    func refreshAppearance() {
        guard isViewLoaded else { return }
        view.layer?.backgroundColor = NSColor(hex: model.look.pageHex).cgColor
        for (item, key) in zip(tabView.tabViewItems, titles) { item.label = L(key) }
    }

    override func loadView() {
        let root = NSView(frame: NSRect(x: 0, y: 0, width: 1020, height: 760))
        // Match the native tabs and hosted controls to the studio's fixed light backgrounds.
        root.appearance = NSAppearance(named: .aqua)
        root.wantsLayer = true
        root.layer?.backgroundColor = NSColor(hex: model.look.pageHex).cgColor

        tabView.translatesAutoresizingMaskIntoConstraints = false
        tabView.tabViewType = .topTabsBezelBorder
        tabView.font = .systemFont(ofSize: 13, weight: .medium)
        state.tabView = tabView

        let tabs: [AnyView] = [
            AnyView(PlaygroundTab(model: model, overlay: overlay, state: state)),
            AnyView(WorkshopTab(model: model)),
            AnyView(MechanismTab(model: model, state: state)),
            AnyView(SpriteSheetTab(model: model, state: state))
        ]

        for (title, view) in zip(titles, tabs) {
            let item = NSTabViewItem(identifier: title)
            item.label = L(title)
            let host = NSHostingView(rootView: StudioPage(model: model, page: view))
            item.view = host
            tabView.addTabViewItem(item)
        }

        let bar = NSHostingView(rootView: StudioBar(model: model))
        bar.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(bar)
        root.addSubview(tabView)
        NSLayoutConstraint.activate([
            tabView.leadingAnchor.constraint(equalTo: root.leadingAnchor, constant: 10),
            tabView.trailingAnchor.constraint(equalTo: root.trailingAnchor, constant: -10),
            bar.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            bar.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            bar.topAnchor.constraint(equalTo: root.topAnchor),
            bar.heightAnchor.constraint(equalToConstant: 42),
            tabView.topAnchor.constraint(equalTo: bar.bottomAnchor),
            tabView.bottomAnchor.constraint(equalTo: root.bottomAnchor, constant: -10),
        ])
        self.view = root
    }
}

// MARK: - Shared Helpers

struct Flow: Layout {
    var gap: CGFloat = 6
    private func place(_ w: CGFloat, _ s: Subviews) -> (CGSize, [CGRect]) {
        var rows: [[(Int, CGSize)]] = [[]], x: CGFloat = 0
        for (i, v) in s.enumerated() {
            let z = v.sizeThatFits(.unspecified)
            if x + z.width > w, x > 0 { rows.append([]); x = 0 }
            rows[rows.count - 1].append((i, z)); x += z.width + gap
        }
        var out = [CGRect](repeating: .zero, count: s.count), y: CGFloat = 0
        for r in rows {
            let total = r.reduce(0) { $0 + $1.1.width } + gap * CGFloat(max(0, r.count - 1))
            var px = (w - total) / 2
            let h = r.map(\.1.height).max() ?? 0
            for (i, z) in r { out[i] = CGRect(x: px, y: y, width: z.width, height: z.height); px += z.width + gap }
            y += h + gap
        }
        return (CGSize(width: w, height: max(0, y - gap)), out)
    }
    func sizeThatFits(proposal p: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize { place(p.width ?? 480, subviews).0 }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (i, r) in place(b.width, subviews).1.enumerated() {
            subviews[i].place(at: CGPoint(x: b.minX + r.minX, y: b.minY + r.minY), proposal: .init(r.size))
        }
    }
}

enum Thumbs {
    private static var cache: [String: NSImage] = [:]
    static func image(_ s: Style, _ size: CGFloat = 72) -> NSImage {
        let key = "\(s)-\(size)"; if let i = cache[key] { return i }
        if cache.count > 150 { cache.removeAll() }
        let crop = s.animal == .picture ? CGRect(x: 52, y: 40, width: 136, height: 136) : CGRect(x: 52, y: 38, width: 142, height: 142)
        let i = Still.image(s, heading: -2.2, scale: max(1.4, size / 64), crop: crop).map { NSImage(cgImage: $0, size: NSSize(width: size, height: size)) } ?? NSImage()
        cache[key] = i; return i
    }
}

// MARK: - Tab 1: Playground (游乐场)

struct PlaygroundSandboxView: NSViewRepresentable {
    let model: Model
    let state: ControlCenterState

    final class SandboxHost: NSView {
        var model: Model!
        var state: ControlCenterState!
        private let cat = CatView(frame: .zero), sparks = SparkView(frame: .zero)
        private let follower = Follower()
        private var link: CADisplayLink?
        private var last: CFTimeInterval = 0
        private var pointer = CGPoint(x: 220, y: 150)
        private var mouseDown = false
        private var pendingLeftClick = false
        private var pendingRightClick = false
        private var manualActUntil: CFTimeInterval = 0
        private var lastTriggerNonce = 0
        private var lastYarnNonce = 0

        // Mini physical yarn ball inside sandbox
        private var yarnPos = CGPoint(x: 420, y: 150)
        private var yarnVel = CGVector(dx: 0, dy: 0)
        private var yarnSpin: CGFloat = 0
        private var yarnGrabbed = false
        private let yarnR: CGFloat = 16

        // Mock macOS window inside sandbox for perching test
        private var mockWindowRect: CGRect {
            CGRect(x: max(24, bounds.width - 250), y: 26, width: 220, height: 122)
        }

        override init(frame: NSRect) {
            super.init(frame: frame)
            wantsLayer = true
            layer?.cornerRadius = 14
            layer?.masksToBounds = true
            addSubview(sparks); addSubview(cat)
            follower.jump(to: CGPoint(x: 200, y: 150))
        }
        required init?(coder: NSCoder) { fatalError() }

        override func viewDidMoveToWindow() {
            link?.invalidate(); link = nil
            if window != nil {
                let area = NSTrackingArea(rect: bounds, options: [.activeInKeyWindow, .mouseMoved, .inVisibleRect], owner: self, userInfo: nil)
                addTrackingArea(area)
                link = displayLink(target: self, selector: #selector(tick(_:)))
                link?.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
                link?.add(to: .main, forMode: .common)
            }
        }

        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override var mouseDownCanMoveWindow: Bool { false }

        override func mouseMoved(with e: NSEvent) {
            pointer = convert(e.locationInWindow, from: nil)
        }
        override func mouseDown(with e: NSEvent) {
            let p = convert(e.locationInWindow, from: nil)
            pointer = p; mouseDown = true
            if hypot(p.x - yarnPos.x, p.y - yarnPos.y) < yarnR + 8 {
                yarnGrabbed = true; yarnVel = .zero
            } else {
                pendingLeftClick = true
                manualActUntil = 0
            }
        }
        override func rightMouseDown(with e: NSEvent) {
            pointer = convert(e.locationInWindow, from: nil)
            pendingRightClick = true
            manualActUntil = 0
        }
        override func mouseDragged(with e: NSEvent) {
            let p = convert(e.locationInWindow, from: nil)
            let dt = CGFloat(1.0 / 60.0)
            if yarnGrabbed {
                yarnVel = CGVector(dx: (p.x - yarnPos.x) / dt * 0.55, dy: (p.y - yarnPos.y) / dt * 0.55)
                yarnSpin -= (p.x - yarnPos.x) / yarnR
                yarnPos = p
            }
            pointer = p
        }
        override func mouseUp(with e: NSEvent) {
            mouseDown = false
            yarnGrabbed = false
        }

        override func draw(_ dirtyRect: NSRect) {
            guard let c = NSGraphicsContext.current?.cgContext else { return }
            // Desktop wallpaper gradient
            let bg = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: [NSColor(hex: "F5F3EE").cgColor, NSColor(hex: "E6E3DA").cgColor] as CFArray, locations: [0, 1])!
            c.drawLinearGradient(bg, start: CGPoint(x: 0, y: bounds.height), end: CGPoint(x: 0, y: 0), options: [])

            // Subtle dot grid
            c.setFillColor(NSColor(white: 0, alpha: 0.06).cgColor)
            var gx: CGFloat = 20
            while gx < bounds.width {
                var gy: CGFloat = 20
                while gy < bounds.height {
                    c.fillEllipse(in: CGRect(x: gx - 1, y: gy - 1, width: 2, height: 2))
                    gy += 24
                }
                gx += 24
            }

            // Mock macOS window for window-perching test
            let wr = mockWindowRect
            c.saveGState()
            c.setShadow(offset: CGSize(width: 0, height: -4), blur: 10, color: NSColor(white: 0, alpha: 0.12).cgColor)
            let wp = CGPath(roundedRect: wr, cornerWidth: 10, cornerHeight: 10, transform: nil)
            c.addPath(wp); c.setFillColor(NSColor.white.withAlphaComponent(0.92).cgColor); c.fillPath()
            c.restoreGState()
            c.addPath(wp); c.setStrokeColor(NSColor(white: 0, alpha: 0.12).cgColor); c.setLineWidth(1); c.strokePath()

            // Titlebar strip
            let bar = CGRect(x: wr.minX, y: wr.maxY - 24, width: wr.width, height: 24)
            c.setFillColor(NSColor(hex: "EAEAE6").cgColor)
            c.fill(bar)
            let dots: [(CGFloat, String)] = [(12, "FF5F57"), (26, "FEBC2E"), (40, "28C840")]
            for (ox, hex) in dots {
                c.setFillColor(NSColor(hex: hex).cgColor)
                c.fillEllipse(in: CGRect(x: wr.minX + ox - 4, y: wr.maxY - 16, width: 8, height: 8))
            }
            let titleAttr: [NSAttributedString.Key: Any] = [.font: NSFont.systemFont(ofSize: 10.5, weight: .medium), .foregroundColor: NSColor(white: 0.35, alpha: 1)]
            NSString(string: L("stage.test")).draw(at: CGPoint(x: wr.minX + 54, y: wr.maxY - 19), withAttributes: titleAttr)

            // Draw sandbox yarn ball
            c.saveGState()
            c.setFillColor(NSColor(white: 0, alpha: 0.13).cgColor)
            c.fillEllipse(in: CGRect(x: yarnPos.x - 14, y: yarnPos.y - 18, width: 28, height: 9))
            c.translateBy(x: yarnPos.x, y: yarnPos.y)
            c.rotate(by: yarnSpin)
            let yr = CGRect(x: -yarnR, y: -yarnR, width: yarnR * 2, height: yarnR * 2)
            c.setFillColor(NSColor.white.cgColor)
            c.fillEllipse(in: yr.insetBy(dx: -1.8, dy: -1.8))
            c.addEllipse(in: yr); c.clip()
            c.setFillColor(NSColor(hex: model.look.accentHex).cgColor); c.fill(yr)
            c.setStrokeColor(NSColor(hex: "B98A1E").cgColor); c.setLineWidth(1.2)
            for g in [CGFloat(0.5), -1.0, 2.2] {
                c.saveGState(); c.rotate(by: g)
                for i in 0..<4 {
                    let y = -7 + CGFloat(i) * 4.5
                    c.move(to: CGPoint(x: -yarnR, y: y)); c.addQuadCurve(to: CGPoint(x: yarnR, y: y), control: CGPoint(x: 0, y: y + 6)); c.strokePath()
                }
                c.restoreGState()
            }
            c.restoreGState()
        }

        @objc private func tick(_ l: CADisplayLink) {
            guard let w = window, w.isVisible, !w.isMiniaturized, !isHiddenOrHasHiddenAncestor else { return }
            let now = l.timestamp
            let dt = last == 0 ? 1 / 60.0 : min(0.05, now - last); last = now

            var cue: Act?
            if state.playgroundTrigger.nonce != lastTriggerNonce {
                lastTriggerNonce = state.playgroundTrigger.nonce
                let act = state.playgroundTrigger.act
                cue = act
                follower.anim.play(act, restart: true)
                manualActUntil = now + Double(act.duration ?? 2.2)
            }
            if state.playgroundYarnResetNonce != lastYarnNonce {
                lastYarnNonce = state.playgroundYarnResetNonce
                yarnPos = CGPoint(x: bounds.midX + 90, y: bounds.midY)
                yarnVel = CGVector(dx: -260, dy: 180)
            }

            // Yarn physics inside sandbox
            if !yarnGrabbed {
                yarnPos.x += yarnVel.dx * CGFloat(dt)
                yarnPos.y += yarnVel.dy * CGFloat(dt)
                yarnSpin -= yarnVel.dx * CGFloat(dt) / yarnR
                let damp = CGFloat(exp(-1.7 * dt))
                yarnVel.dx *= damp; yarnVel.dy *= damp
                if hypot(yarnVel.dx, yarnVel.dy) < 4 { yarnVel = .zero }
                let b = bounds.insetBy(dx: yarnR + 8, dy: yarnR + 8)
                if b.width > 20 && b.height > 20 {
                    if yarnPos.x < b.minX { yarnPos.x = b.minX; yarnVel.dx = abs(yarnVel.dx) * 0.72 }
                    if yarnPos.x > b.maxX { yarnPos.x = b.maxX; yarnVel.dx = -abs(yarnVel.dx) * 0.72 }
                    if yarnPos.y < b.minY { yarnPos.y = b.minY; yarnVel.dy = abs(yarnVel.dy) * 0.72 }
                    if yarnPos.y > b.maxY { yarnPos.y = b.maxY; yarnVel.dy = -abs(yarnVel.dy) * 0.72 }
                }
            }

            let k: CGFloat = max(0.55, min(1.05, CGFloat(model.size) / 96.0))
            follower.size = k
            follower.allowSleep = model.naps
            follower.toy = model.toy
            let style = model.current
            follower.anim.configure(style.animal)

            if now < manualActUntil {
                follower.anim.speed = 0
                follower.anim.gait = follower.anim.act == .run ? 2.6 : 1.5
                follower.anim.step(Float(dt))
            } else {
                var m = MouseSample()
                m.p = yarnGrabbed || hypot(yarnVel.dx, yarnVel.dy) > 35 ? yarnPos : pointer
                m.left = mouseDown
                m.leftClicks = pendingLeftClick ? 1 : 0; pendingLeftClick = false
                m.rightClicks = pendingRightClick ? 1 : 0; pendingRightClick = false
                if model.windowPerching {
                    let wr = mockWindowRect
                    let ledge = WindowLedge(minX: wr.minX + 32, maxX: wr.maxX - 32, y: wr.maxY)
                    if pointer.x >= ledge.minX - 24 && pointer.x <= ledge.maxX + 24 && abs(pointer.y - ledge.y) < 34 {
                        m.perchLedge = ledge
                    }
                }
                follower.step(dt, m)
                cue = follower.cue
            }

            let sz = CGSize(width: CGFloat(canvasW) * k, height: CGFloat(canvasH) * k)
            let origin = CGPoint(x: follower.pos.x - CGFloat(originU.x) * k, y: follower.pos.y - CGFloat(originU.y) * k)
            cat.frame = CGRect(origin: origin, size: sz)
            sparks.frame = bounds
            sparks.preview(dt, style, follower.anim, feet: follower.pos, k: k, cue: cue, inPlace: now < manualActUntil)
            cat.render(follower.anim, style, bones: model.showBones)
            needsDisplay = true
        }
    }

    func makeNSView(context: Context) -> SandboxHost {
        let h = SandboxHost(frame: .zero)
        h.model = model
        h.state = state
        return h
    }
    func updateNSView(_ nsView: SandboxHost, context: Context) {}
}

struct PlaygroundTab: View {
    @ObservedObject var model: Model
    let overlay: Overlay
    @ObservedObject var state: ControlCenterState
    @State private var yarnOnDesktop = false

    var body: some View {
        VStack(spacing: 14) {
            // Header
            HStack(spacing: 10) {
                Image(nsImage: Thumbs.image(model.current)).resizable().frame(width: 28, height: 28)
                VStack(alignment: .leading, spacing: 2) {
                    Text(L("stage.sandbox")).font(.system(size: 16, weight: .bold))
                    Text(model.current.displayName + " · " + L("stage.hint")).font(.system(size: 11.5)).foregroundStyle(.secondary)
                }
                Spacer()
                Button(model.enabled ? L("studio.stop") : L("studio.start")) {
                    model.enabled.toggle()
                }.buttonStyle(Pill(on: model.enabled))
                Button(model.sounds ? L("stage.mute") : L("stage.unmute")) {
                    model.sounds.toggle()
                    if model.sounds { model.sound(.meow) }
                }.buttonStyle(Pill(on: !model.sounds))
            }

            // Interactive mini desktop sandbox
            ZStack(alignment: .topLeading) {
                PlaygroundSandboxView(model: model, state: state)
                    .frame(maxWidth: .infinity)
                    .frame(minHeight: 180, maxHeight: 310)
                    .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color.black.opacity(0.08), lineWidth: 1))
                HStack(spacing: 6) {
                    Text(L("stage.drag"))
                        .font(.system(size: 11, weight: .medium))
                        .padding(.horizontal, 10).padding(.vertical, 4)
                        .background(Capsule().fill(Color.white.opacity(0.82)))
                    Button(L("stage.throw")) { state.playgroundYarnResetNonce += 1 }
                        .buttonStyle(Pill())
                }.padding(10)
            }

            // 12-action quick trigger grid + live controls
            HStack(alignment: .top, spacing: 14) {
                VStack(alignment: .leading, spacing: 8) {
                    Text(L("stage.quick")).font(.system(size: 13, weight: .bold))
                    LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 4), spacing: 8) {
                        ForEach(Act.quickBar) { a in
                            Button {
                                state.triggerPlayground(a)
                                model.sound(a)
                            } label: {
                                Text(a.label)
                                    .font(.system(size: 11.5, weight: .medium))
                                    .lineLimit(1).minimumScaleFactor(0.72)
                                    .frame(maxWidth: .infinity)
                                    .frame(height: 30)
                                    .background(RoundedRectangle(cornerRadius: 8).fill(cardBg))
                                    .overlay(RoundedRectangle(cornerRadius: 8).stroke(Color.black.opacity(0.08), lineWidth: 1))
                            }.buttonStyle(.plain)
                        }
                    }
                }
                .padding(14)
                .background(RoundedRectangle(cornerRadius: 14).fill(Color.white.opacity(0.65)))
                .frame(maxWidth: .infinity)

                VStack(alignment: .leading, spacing: 10) {
                    Text(L("stage.live")).font(.system(size: 13, weight: .bold))
                    PlaySlider(label: L("cursor.size") + " · \(Int(model.size)) pt", part: .size, look: model.look, style: model.current, range: 36...150, value: $model.size)
                    PlaySlider(label: L("cursor.volume") + " · \(Int(model.soundVolume * 100))%", part: .volume, look: model.look, style: model.current, range: 0...1, value: $model.soundVolume) { model.sound(.meow) }.disabled(!model.sounds)
                    Divider()
                    Toggle(L("stage.both"), isOn: $model.showBones)
                    Toggle(L("stage.perch"), isOn: $model.windowPerching)
                    HStack(spacing: 8) {
                        Button(yarnOnDesktop ? L("stage.away") : L("stage.yarn")) {
                            if overlay.yarn.present { overlay.yarn.remove(); yarnOnDesktop = false }
                            else { overlay.yarn.toss(from: NSEvent.mouseLocation); yarnOnDesktop = true }
                        }.buttonStyle(Pill(on: yarnOnDesktop)).disabled(!model.enabled)
                    }
                }
                .font(.system(size: 12.5))
                .toggleStyle(PlayToggle(look: model.look, style: model.current))
                .padding(14)
                .background(RoundedRectangle(cornerRadius: 14).fill(cardBg))
                .frame(width: 310)
            }
            Spacer(minLength: 0)
        }
        .padding(16)
        .background(pageBg)
        .onAppear { yarnOnDesktop = overlay.yarn.present }
    }
}

// MARK: - Tab 2: Make Your Own (捏脸工坊)

final class Stage: ObservableObject {
    let anim = Animator()
    @Published var act = Act.idle
    @Published var bones = false
    var gait: Float { act == .run ? 2.7 : 1.5 }
    var cue: Act?
    func play(_ a: Act) { act = a; cue = a; anim.play(a, restart: true) }
}

struct StageView: NSViewRepresentable {
    let stage: Stage, model: Model
    final class Host: NSView {
        let cat = CatView(frame: .zero), sparks = SparkView(frame: .zero)
        var link: CADisplayLink?, last: CFTimeInterval = 0, stage: Stage!, model: Model!
        override init(frame: NSRect) { super.init(frame: frame); addSubview(sparks); addSubview(cat) }
        required init?(coder: NSCoder) { fatalError() }
        override func layout() { super.layout(); sparks.frame = bounds; cat.frame = bounds }
        override func viewDidMoveToWindow() {
            link?.invalidate(); link = nil
            if window != nil {
                link = displayLink(target: self, selector: #selector(tick(_:)))
                link?.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
                link?.add(to: .main, forMode: .common)
            }
        }
        override func mouseDragged(with e: NSEvent) { stage.anim.heading = wrapAngle(stage.anim.heading + Float(e.deltaX) * 0.014) }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override var mouseDownCanMoveWindow: Bool { false }
        @objc func tick(_ l: CADisplayLink) {
            guard let w = window, w.isVisible, !w.isMiniaturized, !isHiddenOrHasHiddenAncestor else { return }
            let dt = last == 0 ? 1 / 60.0 : min(0.05, l.timestamp - last); last = l.timestamp
            let style = model.current
            stage.anim.configure(style.animal)
            stage.anim.gait = stage.gait
            if stage.act == .play, stage.anim.t >= 8 { stage.play(.idle) }
            if stage.anim.finished { stage.anim.play(stage.act, restart: true); stage.cue = stage.act }
            stage.anim.step(Float(dt))
            let k = bounds.width / CGFloat(canvasW)
            let feet = CGPoint(x: CGFloat(originU.x) * k, y: CGFloat(originU.y) * k)
            sparks.preview(dt, style, stage.anim, feet: feet, k: k, cue: stage.cue, inPlace: true)
            stage.cue = nil
            cat.render(stage.anim, style, bones: stage.bones)
        }
    }
    func makeNSView(context: Context) -> Host { let h = Host(frame: .zero); h.stage = stage; h.model = model; return h }
    func updateNSView(_ v: Host, context: Context) {}
}

struct WorkshopTab: View {
    @ObservedObject var model: Model
    @StateObject var stage = Stage()
    @State private var subTab = 0
    @State private var confirmDelete: Style?
    @State private var search = ""
    /// The gallery group filter; nil means every group.
    @State private var group: AnimalGroup?

    var body: some View {
        VStack(spacing: 10) {
            GeometryReader { bounds in
                let previewHeight = max(160, min(310, bounds.size.height - 74))
                HStack(alignment: .top, spacing: 16) {
                    VStack(spacing: 10) {
                        ZStack(alignment: .bottomTrailing) {
                            ZStack {
                                Ellipse().fill(Color.black.opacity(0.055)).frame(width: 300, height: 120).offset(y: 72)
                                StageView(stage: stage, model: model).frame(width: 420, height: 380).offset(y: -18).scaleEffect(min(1, previewHeight / 310))
                            }.frame(maxWidth: .infinity).frame(height: previewHeight).clipped()
                            HStack(spacing: 6) {
                                Text(L("stage.turn")).font(.system(size: 11)).foregroundStyle(.secondary)
                                Button(L("stage.bones")) { stage.bones.toggle() }.buttonStyle(Pill(on: stage.bones)).disabled(model.current.animal == .picture)
                            }
                        }
                        Flow {
                            ForEach(Act.quickBar) { a in
                                Button(a.shortLabel) { stage.play(a); model.sound(a) }.buttonStyle(Pill(on: stage.act == a))
                            }
                        }
                    }.frame(maxWidth: .infinity)

                    VStack(spacing: 10) {
                        Picker("", selection: $subTab) {
                            Text(L("tab.style")).tag(0)
                            Text(L("tab.cursor")).tag(1)
                        }.pickerStyle(.segmented).labelsHidden()
                        ScrollView {
                            Group {
                                if subTab == 0 { StyleEditor(model: model).disabled(!model.canEditStyles) }
                                else { CursorSettings(model: model, stage: stage) }
                            }.id(model.language).padding(14)
                        }
                        .background(RoundedRectangle(cornerRadius: 14).fill(cardBg))
                    }.frame(width: 330)
                }.frame(height: bounds.size.height, alignment: .top)
            }

            if let warning = model.styleWarning {
                Text(warning).font(.system(size: 12)).foregroundStyle(.red)
            }
            gallery.layoutPriority(1)
        }
        .padding(16)
        .background(pageBg)
        .confirmationDialog(L("delete.ask", ["name": confirmDelete?.displayName ?? ""]), isPresented: Binding(get: { confirmDelete != nil }, set: { if !$0 { confirmDelete = nil } })) {
            Button(L("delete.title"), role: .destructive) { if let s = confirmDelete { model.remove(s) }; confirmDelete = nil }
        } message: { Text(L("delete.warning")) }
    }

    private var gallery: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 8) {
                Text(L("gallery.summary", ["count": String(Style.builtins.count)])).font(.system(size: 12.5, weight: .bold))
                Spacer()
                Button(L("gallery.surprise")) { model.add(.random()) }.buttonStyle(Pill()).disabled(!model.canEditStyles)
                Button(L("gallery.copy")) { model.duplicate() }.buttonStyle(Pill()).disabled(!model.canEditStyles)
                if !model.current.isBuiltin { Button(L("gallery.delete")) { confirmDelete = model.current }.buttonStyle(Pill()) }
            }
            HStack(spacing: 6) {
                Image(nsImage: NSImage(systemSymbolName: "magnifyingglass", accessibilityDescription: "") ?? NSImage())
                    .resizable().frame(width: 13, height: 13).foregroundStyle(.secondary)
                TextField(L("gallery.search"), text: $search)
                    .textFieldStyle(.plain)
                    .frame(height: 24)
                if !search.isEmpty { Button(L("gallery.clear")) { search = "" }.buttonStyle(Pill()) }
            }
            .padding(.horizontal, 8).padding(.vertical, 2)
            .background(RoundedRectangle(cornerRadius: 8).fill(cardBg))

            // Group filters. The counts keep the tabs honest about what is inside.
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 5) {
                    Button { group = nil } label: {
                        Text(L("gallery.all") + " " + String(galleryItems.count)).font(.system(size: 11.5, weight: group == nil ? .bold : .medium))
                            .padding(.horizontal, 9).frame(height: 24)
                            .background(Capsule().fill(group == nil ? gold : cardBg)).foregroundStyle(group == nil ? Look.now.ink : .black)
                    }.buttonStyle(.plain)
                    ForEach(AnimalGroup.allCases) { g in
                        let n = galleryItems.filter { $0.group == g }.count
                        if n > 0 {
                            Button { group = g } label: {
                                Text("\(g.shortLabel) \(n)").font(.system(size: 11.5, weight: group == g ? .bold : .medium))
                                    .padding(.horizontal, 9).frame(height: 24)
                                    .background(Capsule().fill(group == g ? gold : cardBg)).foregroundStyle(group == g ? Look.now.ink : .black)
                            }.buttonStyle(.plain)
                        }
                    }
                }
            }

            // The grid: a fixed column count, so every character gets the same cell
            // and the whole set can be scanned at a glance.
            let items = filteredItems
            if items.isEmpty {
                Text(L("gallery.none", ["query": search])).font(.system(size: 12)).foregroundStyle(.secondary).padding(.vertical, 12)
            } else {
                ScrollViewReader { sc in
                    ScrollView {
                        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: 7), spacing: 6) {
                            ForEach(items) { s in
                                Button { model.selected = s.id } label: {
                                    VStack(spacing: 2) {
                                        Image(nsImage: Thumbs.image(s)).resizable().scaledToFit().frame(width: 66, height: 58)
                                        Text(s.shortName).font(.system(size: 10, weight: s.id == model.selected ? .bold : .regular)).lineLimit(1).frame(width: 66)
                                    }.padding(.vertical, 4).padding(.horizontal, 3)
                                    .background(RoundedRectangle(cornerRadius: 10).fill(s.id == model.selected ? gold.opacity(0.45) : cardBg)).contentShape(Rectangle())
                                }.buttonStyle(.plain).id(s.id)
                            }
                        }.padding(.bottom, 4)
                    }
                    .frame(minHeight: 96, idealHeight: 178, maxHeight: 178)
                    .onAppear { sc.scrollTo(model.selected, anchor: .top) }
                    .onChange(of: model.selected) { _, n in withAnimation { sc.scrollTo(n, anchor: .top) } }
                }
            }
        }
    }

    /// The styles shown in the gallery: the user's own first, then the built-ins.
    private var galleryItems: [Style] { model.custom.reversed() + Style.builtins }

    /// The gallery items after the search box and the group filter.
    private var filteredItems: [Style] {
        let q = search.trimmingCharacters(in: .whitespaces).lowercased()
        return galleryItems.filter { s in
            if let g = group, s.group != g { return false }
            guard !q.isEmpty else { return true }
            return s.matches(q)
        }
    }
}

struct StyleEditor: View {
    @ObservedObject var model: Model
    private func bind<T>(_ k: WritableKeyPath<Style, T>) -> Binding<T> { Binding(get: { model.current[keyPath: k] }, set: { v in model.edit { $0[keyPath: k] = v } }) }
    private func color(_ t: String, _ k: WritableKeyPath<Style, String>) -> some View {
        Swatches(label: t, look: model.look, hex: bind(k))
    }
    private func slider(_ t: String, _ k: WritableKeyPath<Style, Float>, _ r: ClosedRange<Float>) -> some View {
        let parts: [WritableKeyPath<Style, Float>: Bit] = [\.eyeSize: .eyeSize, \.pupilSize: .pupilSize, \.head: .head,
            \.ears: .ears, \.tail: .tail, \.fluff: .fluff, \.outlineWidth: .edge]
        return PlaySlider(label: t, part: parts[k] ?? .body, look: model.look, style: model.current,
                          range: Double(r.lowerBound)...Double(r.upperBound),
                          value: Binding(get: { Double(model.current[keyPath: k]) }, set: { v in model.edit { $0[keyPath: k] = Float(v) } }))
    }
    private func title(_ t: String) -> some View { Text(t).font(.system(size: 12, weight: .bold)).padding(.top, 6) }

    var body: some View {
        let s = model.current, pic = s.animal == .picture
        VStack(alignment: .leading, spacing: 8) {
            HStack { Text(L("edit.name")); TextField(L("edit.name"), text: Binding(get: { s.shortName }, set: { v in model.edit { $0.name = v } })).textFieldStyle(.roundedBorder) }
            if s.isBuiltin { Text(L("edit.copyNote")).font(.system(size: 11)).foregroundStyle(.secondary) }
            Picker(L("edit.character"), selection: Binding(get: { s.animal }, set: { animal in
                model.edit { $0.changeAnimal(to: animal) }
            })) {
                ForEach(Animal.allCases) { Text($0.label).tag($0) }
            }
            if pic {
                HStack {
                    Text(L("edit.emoji"))
                    TextField("🐸", text: Binding(get: { s.emoji }, set: { v in model.edit { $0.emoji = v.last.map(String.init) ?? ""; $0.imageFile = nil } })).textFieldStyle(.roundedBorder).frame(width: 60)
                    Spacer()
                    Button(L("edit.emojiList")) { NSApp.orderFrontCharacterPalette(nil) }
                }
                Button(L("edit.ownPicture")) { model.choosePicture() }
            } else {
                title(L("edit.coat"))
                Picker(L("edit.pattern"), selection: bind(\.pattern)) { ForEach(Pattern.allCases) { Text($0.label).tag($0) } }
                color(L("edit.mainColour"), \.fur)
                if s.pattern != .solid || s.animal == .bear { color(s.pattern.isSuit ? L("edit.suit") : s.pattern == .panda ? L("edit.black") : (s.pattern == .belly ? L("edit.belly") : L("edit.secondColour")), \.fur2) }
                color(L("edit.insideEars"), \.inner)
                title(L("edit.face"))
                color(L("edit.eyes"), \.eye); color(L("edit.pupils"), \.pupil)
                slider(L("edit.eyeSize"), \.eyeSize, 0.6...1.4); slider(L("edit.pupilSize"), \.pupilSize, 0.3...0.95)
                if s.animal != .fox && s.animal != .dog && s.animal != .picture && !s.animal.isSwimmer { Toggle(L("edit.nose"), isOn: bind(\.nose)) }
                if s.animal.isFish {
                    title(L("edit.fish"))
                    slider(L("edit.dorsal"), \.ears, 0.5...1.6)
                    slider(L("edit.caudal"), \.tail, 0.6...1.5)
                    Text(L("edit.fishNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal == .shark || s.animal == .dolphin {
                    title(s.animal == .shark ? L("edit.shark") : L("edit.dolphin"))
                    slider(L("edit.round"), \.chub, 0.85...1.3)
                    slider(L("edit.fins"), \.ears, 0.6...1.6)
                    slider(s.animal == .shark ? L("edit.crescent") : L("edit.horizontal"), \.tail, 0.7...1.5)
                    Text(s.animal == .shark ? L("edit.sharkNote") : L("edit.dolphinNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal == .turtle {
                    title(L("edit.turtle"))
                    slider(L("edit.shell"), \.chub, 0.9...1.35)
                    slider(L("edit.paddle"), \.ears, 0.6...1.5)
                    color(L("edit.shellColor"), \.accessoryColor)
                    Text(L("edit.turtleNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal == .seal {
                    title(L("edit.seal"))
                    slider(L("edit.round"), \.chub, 0.9...1.4)
                    slider(L("edit.head"), \.head, 0.85...1.25)
                    slider(L("edit.fore"), \.ears, 0.6...1.5)
                    slider(L("edit.rear"), \.tail, 0.6...1.5)
                    Text(L("edit.sealNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal.isCrab {
                    title(L("edit.crab"))
                    slider(L("edit.width"), \.chub, 0.85...1.3)
                    slider(L("edit.claws"), \.ears, 0.6...1.5)
                    color(L("edit.clawColor"), \.accessoryColor)
                    Text(L("edit.crabNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal.isFrog {
                    title(L("edit.frog"))
                    slider(L("edit.round"), \.chub, 0.9...1.35)
                    slider(L("edit.hind"), \.ears, 0.7...1.5)
                    color(L("edit.belly"), \.accessoryColor)
                    Text(L("edit.frogNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal.isSquirrel {
                    title(L("edit.squirrel"))
                    slider(L("edit.fluff"), \.fluff, 1.6...3.4)
                    slider(L("edit.head"), \.head, 0.9...1.25)
                    slider(L("edit.ears"), \.ears, 0.8...1.6)
                    Text(L("edit.squirrelNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal == .pig {
                    title(L("edit.pig"))
                    slider(L("edit.round"), \.chub, 0.9...1.4)
                    slider(L("edit.head"), \.head, 0.9...1.25)
                    color(L("edit.snout"), \.accessoryColor)
                    Text(L("edit.pigNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal == .hedgehog {
                    title(L("edit.hedgehog"))
                    slider(L("edit.round"), \.chub, 0.9...1.4)
                    slider(L("edit.spines"), \.ears, 0.7...1.6)
                    color(L("edit.spineColor"), \.accessoryColor)
                    Text(L("edit.hedgehogNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal.isGiraffe {
                    title(L("edit.giraffe"))
                    slider(L("edit.neck"), \.head, 0.85...1.35)
                    slider(L("edit.legs"), \.ears, 0.7...1.5)
                    color(L("edit.hoof"), \.accessoryColor)
                    Text(L("edit.giraffeNote")).font(.system(size: 11)).foregroundStyle(.secondary)
                } else if s.animal.isBird {
                    title(s.animal == .penguin ? L("edit.penguin") : (s.animal == .owl ? L("edit.owl") : L("edit.bird")))
                    slider(L("edit.round"), \.chub, 0.9...1.35)
                    if s.animal != .penguin { slider(s.animal == .owl ? L("edit.tuft") : L("edit.comb"), \.ears, 0.5...1.6) }
                    slider(L("edit.tailFeather"), \.tail, 0.6...1.5)
                    color(s.animal == .penguin ? L("edit.gold") : (s.animal == .owl ? L("edit.wing") : L("edit.wattle")), \.accessoryColor)
                } else {
                    title(L("edit.bodyTitle"))
                    slider(L("edit.round"), \.chub, 0.8...1.35); slider(L("edit.head"), \.head, 0.8...1.25)
                    slider(L("edit.ears"), \.ears, 0.5...1.5); slider(L("edit.tail"), \.tail, 0.4...1.3)
                    Picker(L("edit.tailType"), selection: bind(\.tailKind)) { ForEach(TailKind.allCases) { Text($0.label).tag($0) } }
                    if s.resolvedTail != .puff { slider(L("edit.fluff"), \.fluff, 0.8...3) }
                }
                title(L("edit.crest"))
                Picker(L("edit.plates"), selection: bind(\.crest)) { ForEach(Crest.allCases) { Text($0.label).tag($0) } }
                if s.resolvedCrest != .none && s.accessory == .none { color(L("edit.crestColor"), \.accessoryColor) }
                title(L("edit.extras"))
                Picker(L("edit.wearing"), selection: bind(\.accessory)) { ForEach(Accessory.allCases) { Text($0.label).tag($0) } }
                if s.accessory != .none || s.pattern.isSuit { color(s.pattern.isSuit ? L("edit.boots") : L("edit.itsColour"), \.accessoryColor) }
                Picker(L("edit.power"), selection: bind(\.power)) { ForEach(Power.allCases) { Text($0.label).tag($0) } }
            }
            title(L("edit.sticker"))
            color(L("edit.edgeColour"), \.outline); slider(L("edit.edgeWidth"), \.outlineWidth, 0...2)
            HStack { Text(L("edit.says")); TextField(L("word.meow"), text: Binding(get: { s.says }, set: { v in model.edit { $0.word = String(v.prefix(10)) } })).textFieldStyle(.roundedBorder) }
            color(!pic && s.power != .none ? L("edit.powerColour") : L("edit.hearts"), \.accent)
        }.font(.system(size: 12.5)).toggleStyle(PlayToggle(look: model.look, style: s)).frame(maxWidth: .infinity, alignment: .leading)
    }
}

struct CursorSettings: View {
    @ObservedObject var model: Model
    let stage: Stage
    var body: some View {
        VStack(alignment: .leading, spacing: 11) {
            Tiles(label: L("toy.title"), look: model.look, tint: model.look.accent, items: Plaything.allCases.map { k in
                .init(id: k.rawValue, label: k.label, picture: Plaything.picture(k, 46), on: k == model.toy, pick: {
                    model.toy = k
                    stage.anim.toys = k
                    stage.play(k == .none ? .idle : .play)
                })
            }, across: 3)
            Text(L("toy.note")).font(.system(size: 11.5)).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            Divider()
            PlaySlider(label: L("cursor.size"), part: .size, look: model.look, style: model.current, range: 36...150, value: $model.size)
            PlaySlider(label: L("cursor.opacity"), part: .opacity, look: model.look, style: model.current, range: 0.3...1, value: $model.opacity)
            Divider()
            Text(L("cursor.arrow")).font(.system(size: 12.5, weight: .bold))
            HStack { Text(L("cursor.arrowSize")).frame(width: 72, alignment: .leading); Slider(value: $model.pointerSize, in: 1...2.65) }.disabled(model.followSystemPointer)
            HStack(spacing: 5) {
                ForEach(SystemPointerSize.steps, id: \.value) { s in
                    Button(s.label) { model.pointerSize = s.value }.buttonStyle(Pill(on: abs(model.pointerSize - s.value) < 0.02))
                }
            }.disabled(model.followSystemPointer)
            Toggle(L("cursor.follow"), isOn: $model.followSystemPointer)
            Text(L("cursor.note"))
                .font(.system(size: 11)).foregroundStyle(.secondary)
            Divider()
            Toggle(L("cursor.hideArrow"), isOn: $model.hidePointer)
            Toggle(L("cursor.dot"), isOn: $model.showDot).disabled(!model.hidePointer)
            Toggle(L("cursor.typing"), isOn: $model.hideTyping)
            Toggle(L("cursor.naps"), isOn: $model.naps)
            Toggle(L("stage.perch"), isOn: $model.windowPerching)
            Toggle(L("cursor.bones"), isOn: $model.showBones)
            Divider()
            Toggle(L("cursor.sounds"), isOn: Binding(get: { model.sounds }, set: { model.sounds = $0; model.sound(.meow) }))
            PlaySlider(label: L("cursor.volume"), part: .volume, look: model.look, style: model.current, range: 0...1, value: $model.soundVolume) { model.sound(.meow) }.disabled(!model.sounds)
            Divider()
            Toggle(L("cursor.login"), isOn: Binding(get: { model.atLogin }, set: { model.atLogin = $0 }))
            if let e = model.loginError { Text(e).font(.system(size: 11)).foregroundStyle(.red) }
            Divider()
            Text(L("cursor.shortcut", ["keys": "⌃⌥⌘C"])).font(.system(size: 11.5)).foregroundStyle(.secondary)
        }.font(.system(size: 12.5)).toggleStyle(PlayToggle(look: model.look, style: model.current)).frame(maxWidth: .infinity, alignment: .leading)
    }
}

// MARK: - Tab 3: Mechanism (骨骼与机制)

struct MechanismStageView: NSViewRepresentable {
    let model: Model
    let state: ControlCenterState

    final class MechHost: NSView {
        let cat = CatView(frame: .zero), sparks = SparkView(frame: .zero)
        let anim = Animator(), powers = PowerFrames()
        var model: Model!
        var state: ControlCenterState!
        var link: CADisplayLink?
        var last: CFTimeInterval = 0
        private var playingT: Float = 0
        private var lastAct: Act = .walk

        override init(frame: NSRect) { super.init(frame: frame); addSubview(sparks); addSubview(cat) }
        required init?(coder: NSCoder) { fatalError() }
        override func layout() { super.layout(); sparks.frame = bounds; cat.frame = bounds }
        override func viewDidMoveToWindow() {
            link?.invalidate(); link = nil
            if window != nil {
                link = displayLink(target: self, selector: #selector(tick(_:)))
                link?.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
                link?.add(to: .main, forMode: .common)
            }
        }
        override func mouseDragged(with e: NSEvent) {
            state.mechHeading = wrapAngle(state.mechHeading + Float(e.deltaX) * 0.015)
        }
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override var mouseDownCanMoveWindow: Bool { false }

        @objc func tick(_ l: CADisplayLink) {
            guard let w = window, w.isVisible, !w.isMiniaturized, !isHiddenOrHasHiddenAncestor else { return }
            let dt = last == 0 ? 1 / 60.0 : min(0.05, l.timestamp - last); last = l.timestamp
            let act = state.mechAct
            let style = model.current
            anim.configure(style.animal)
            let dur = act.cycleDuration
            if act != lastAct || anim.act != act {
                lastAct = act
                anim.play(act, restart: true)
                playingT = dur * Float(state.mechFrame) / 24.0
            }
            anim.heading = state.mechHeading
            anim.gait = act == .run ? 2.6 : 1.6
            if state.mechPlaying {
                playingT = (playingT + Float(dt) * state.mechSpeed).truncatingRemainder(dividingBy: dur)
                let frameIdx = Int((playingT / dur) * 24.0) % 24
                if frameIdx != state.mechFrame {
                    DispatchQueue.main.async { self.state.mechFrame = frameIdx }
                }
                anim.seek(playingT)
            } else {
                playingT = dur * Float(state.mechFrame) / 24.0
                anim.seek(playingT)
            }
            let frame = powers.sample(style, act: act, heading: anim.heading, t: playingT)
            sparks.show(frame, CGRect(x: 0, y: 0, width: CGFloat(canvasW), height: CGFloat(canvasH)))
            cat.render(anim, style, bones: state.mechBones)
        }
    }

    func makeNSView(context: Context) -> MechHost {
        let h = MechHost(frame: .zero); h.model = model; h.state = state; return h
    }
    func updateNSView(_ nsView: MechHost, context: Context) {}
}

struct MechanismTab: View {
    @ObservedObject var model: Model
    @ObservedObject var state: ControlCenterState

    private let compassAngles: [(String, Float)] = [
        ("↖", 2.35),  ("↑", 1.57),  ("↗", 0.78),
        ("←", 3.14),  ("●", -2.30), ("→", 0.0),
        ("↙", -2.35), ("↓", -1.57), ("↘", -0.78)
    ]

    var body: some View {
        HStack(alignment: .top, spacing: 16) {
            // Left: centered preview stage + 24-frame timeline controls
            VStack(spacing: 12) {
                ZStack(alignment: .topLeading) {
                    RoundedRectangle(cornerRadius: 14).fill(Color.white.opacity(0.75))
                        .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color.black.opacity(0.08), lineWidth: 1))
                    ZStack {
                        Ellipse().fill(Color.black.opacity(0.06)).frame(width: 280, height: 112).offset(y: 78)
                        MechanismStageView(model: model, state: state).frame(width: 440, height: 400).offset(y: -12)
                    }.frame(maxWidth: .infinity, maxHeight: .infinity).clipped()

                    HStack(spacing: 10) {
                        Text(state.mechAct.label).font(.system(size: 13, weight: .bold))
                        Text(L("frame.number", ["frame": String(state.mechFrame + 1)])).font(.system(size: 12, design: .monospaced)).foregroundStyle(.secondary)
                        Spacer()
                        HStack(spacing: 8) {
                            Label(L("frame.spine"), systemImage: "circle.fill").foregroundStyle(Color(nsColor: NSColor(hex: "F2545B")))
                            Label(L("frame.limbs"), systemImage: "circle.fill").foregroundStyle(Color(nsColor: NSColor(hex: "3B9EFF")))
                            Label(L("frame.tips"), systemImage: "circle.fill").foregroundStyle(Color(nsColor: NSColor(hex: "F5C542")))
                        }.font(.system(size: 11))
                    }.padding(12)
                }.frame(height: 390)

                // 24-frame scrubber & playback bar
                VStack(spacing: 10) {
                    HStack(spacing: 10) {
                        Text(L("frame.progress")).font(.system(size: 12, weight: .medium))
                        Slider(value: Binding(get: { Double(state.mechFrame) }, set: {
                            state.mechPlaying = false
                            state.mechFrame = Int($0.rounded())
                        }), in: 0...23, step: 1)
                        Text("\(String(format: "%02d", state.mechFrame + 1))/24").font(.system(size: 12, design: .monospaced)).frame(width: 44)
                    }
                    HStack(spacing: 8) {
                        Button(L("frame.prev")) {
                            state.mechPlaying = false
                            state.mechFrame = (state.mechFrame + 23) % 24
                        }.buttonStyle(Pill())
                        Button(state.mechPlaying ? L("frame.pause") : L("frame.play")) {
                            state.mechPlaying.toggle()
                        }.buttonStyle(Pill(on: state.mechPlaying))
                        Button(L("frame.next")) {
                            state.mechPlaying = false
                            state.mechFrame = (state.mechFrame + 1) % 24
                        }.buttonStyle(Pill())
                        Divider().frame(height: 18)
                        ForEach([Float(0.25), 0.5, 1.0], id: \.self) { spd in
                            Button(String(format: "%g×", spd)) { state.mechSpeed = spd }
                                .buttonStyle(Pill(on: abs(state.mechSpeed - spd) < 0.01))
                        }
                        Spacer()
                        Toggle(L("stage.bones"), isOn: $state.mechBones).toggleStyle(PlayToggle(look: model.look, style: model.current)).font(.system(size: 12.5, weight: .medium))
                    }
                }
                .padding(14)
                .background(RoundedRectangle(cornerRadius: 14).fill(cardBg))
            }.frame(maxWidth: .infinity)

            // Right: 20-action selector + 3×3 compass wheel
            VStack(alignment: .leading, spacing: 14) {
                VStack(alignment: .leading, spacing: 8) {
                    Text(L("frame.moves")).font(.system(size: 13, weight: .bold))
                    LazyVGrid(columns: [GridItem(.flexible(), spacing: 6), GridItem(.flexible(), spacing: 6)], spacing: 6) {
                        ForEach(Act.featured) { a in
                            Button {
                                state.mechAct = a
                                model.sound(a)
                            } label: {
                                Text(a.label)
                                    .font(.system(size: 11, weight: state.mechAct == a ? .semibold : .regular))
                                    .lineLimit(1).minimumScaleFactor(0.72)
                                    .frame(maxWidth: .infinity).frame(height: 26)
                                    .background(RoundedRectangle(cornerRadius: 7).fill(state.mechAct == a ? gold : Color.white.opacity(0.8))).foregroundStyle(state.mechAct == a ? Look.now.ink : .black)
                            }.buttonStyle(.plain)
                        }
                    }
                }
                .padding(12)
                .background(RoundedRectangle(cornerRadius: 14).fill(cardBg))

                VStack(alignment: .leading, spacing: 8) {
                    Text(L("frame.directions")).font(.system(size: 13, weight: .bold))
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(44), spacing: 6), count: 3), spacing: 6) {
                        ForEach(0..<9, id: \.self) { idx in
                            let item = compassAngles[idx]
                            let selected = abs(wrapAngle(state.mechHeading - item.1)) < 0.25
                            Button {
                                state.mechHeading = item.1
                            } label: {
                                Text(item.0)
                                    .font(.system(size: 15, weight: .bold))
                                    .frame(width: 44, height: 34)
                                    .background(RoundedRectangle(cornerRadius: 8).fill(selected ? gold : Color.white)).foregroundStyle(selected ? Look.now.ink : .black)
                                    .overlay(RoundedRectangle(cornerRadius: 8).stroke(Color.black.opacity(0.1), lineWidth: 1))
                            }.buttonStyle(.plain)
                        }
                    }
                }
                .padding(12)
                .background(RoundedRectangle(cornerRadius: 14).fill(cardBg))
            }.frame(width: 310)
        }
        .padding(16)
        .background(pageBg)
    }
}

// MARK: - Tab 4: Sprite Sheet (帧动画表)

struct SpriteSheetTab: View {
    @ObservedObject var model: Model
    @ObservedObject var state: ControlCenterState
    @State private var renderedFrames: [NSImage] = []
    @State private var exportNotice: String?

    private var headingOptions: [(String, Float)] { [
        (L("frame.default"), -2.3),
        (L("frame.right"), 0),
        (L("frame.front"), -1.57),
        (L("frame.left"), 3.14),
        (L("frame.back"), 1.57)
    ] }

    var body: some View {
        VStack(spacing: 12) {
            HStack(spacing: 12) {
                Picker(L("sheet.action"), selection: $state.sheetAct) {
                    ForEach(Act.featured) { a in Text(a.label).tag(a) }
                }.id(model.language).frame(width: 240)

                Picker(L("sheet.heading"), selection: $state.sheetHeading) {
                    ForEach(headingOptions, id: \.1) { opt in Text(opt.0).tag(opt.1) }
                }.id("heading-" + model.language).frame(width: 170)

                Toggle(L("sheet.bones"), isOn: $state.sheetBones).toggleStyle(PlayToggle(look: model.look, style: model.current)).font(.system(size: 12.5))

                Spacer()

                Button(L("sheet.export")) {
                    if let url = Still.exportSpriteSheet(model.current, act: state.sheetAct, heading: state.sheetHeading, bones: state.sheetBones) {
                        exportNotice = L("sheet.done", ["name": url.lastPathComponent])
                    }
                }.buttonStyle(Pill(on: true))
            }
            .padding(12)
            .background(RoundedRectangle(cornerRadius: 12).fill(cardBg))

            if let notice = exportNotice {
                HStack {
                    Image(systemName: "checkmark.circle.fill").foregroundStyle(.green)
                    Text(notice).font(.system(size: 12))
                    Spacer()
                }.padding(.horizontal, 4)
            }

            ScrollView {
                LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 10), count: 6), spacing: 10) {
                    ForEach(0..<renderedFrames.count, id: \.self) { idx in
                        Button {
                            state.jumpToMechanism(act: state.sheetAct, frame: idx, heading: state.sheetHeading, bones: state.sheetBones)
                        } label: {
                            VStack(spacing: 4) {
                                ZStack(alignment: .topLeading) {
                                    RoundedRectangle(cornerRadius: 10).fill(Color.white.opacity(0.85))
                                        .overlay(RoundedRectangle(cornerRadius: 10).stroke(Color.black.opacity(0.08), lineWidth: 1))
                                    Image(nsImage: renderedFrames[idx])
                                        .resizable()
                                        .scaledToFit()
                                        .padding(4)
                                    Text("#\(idx + 1)")
                                        .font(.system(size: 10, weight: .semibold, design: .monospaced))
                                        .padding(.horizontal, 5).padding(.vertical, 2)
                                        .background(Capsule().fill(Color.black.opacity(0.08)))
                                        .padding(5)
                                }.frame(height: 118)
                            }
                        }
                        .buttonStyle(.plain)
                        .help(L("sheet.jump", ["frame": String(idx + 1)]))
                    }
                }
            }

            Text(L("sheet.hint")).font(.system(size: 11.5)).foregroundStyle(.secondary)
        }
        .padding(16)
        .background(pageBg)
        .onAppear { regenerate() }
        .onChange(of: state.sheetAct) { _, _ in regenerate() }
        .onChange(of: state.sheetHeading) { _, _ in regenerate() }
        .onChange(of: state.sheetBones) { _, _ in regenerate() }
        .onChange(of: model.selected) { _, _ in regenerate() }
        .onChange(of: model.custom) { _, _ in regenerate() }
    }

    private func regenerate() {
        let style = model.current
        let imgs = Still.frames(style, act: state.sheetAct, heading: state.sheetHeading, count: 24, scale: 0.75, bones: state.sheetBones)
        renderedFrames = imgs.map { NSImage(cgImage: $0, size: NSSize(width: 140, height: 128)) }
    }
}
