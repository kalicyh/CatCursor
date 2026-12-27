import AppKit
import UniformTypeIdentifiers

/// Still pictures: gallery thumbnails, app icon, menu bar icon, 24-frame sprite sheets, test sheets.
enum Still {
    static func image(_ s: Style, act: Act = .idle, t: Float = 0, heading: Float = -2.3, scale: CGFloat = 2, crop: CGRect = CGRect(x: 0, y: 0, width: 240, height: 220), shadow: Float = 1, bones: Bool = false, sparks: [Spark] = [], tweak: ((inout Pose) -> Void)? = nil) -> CGImage? {
        let w = Int(crop.width * scale), h = Int(crop.height * scale)
        guard let c = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        let a = Animator(); a.heading = heading
        a.configure(s.animal)
        if act == .walk { a.gait = 1.6 } else if act == .run { a.gait = 2.6 }
        a.play(act); a.seek(t)
        c.scaleBy(x: scale, y: scale); c.translateBy(x: -crop.minX, y: -crop.minY)
        if s.animal == .picture {
            guard let g = Sticker.image(s) else { return nil }
            c.draw(g, in: CGRect(x: 120 - 60, y: 46, width: 120, height: 120))
            return c.makeImage()
        }
        var p = a.pose; tweak?(&p)
        let f = buildRig(p, style: s, heading: heading + a.spin, eyes: a.eyes, spinner: act == .loading ? frac(t) : -1, time: t, shadow: shadow, bones: bones, wind: a.wind, speed: a.speed, gait: a.gait, phase: a.phase)
        if !sparks.isEmpty, let g = SparkRenderer.shared.image(sparks, crop, scale: scale) { c.draw(g, in: crop) }
        if let g = Renderer.shared.image(f, crop: crop, scale: scale) { c.draw(g, in: crop) }
        Effects.draw(c, a, f, s, bones: bones)
        return c.makeImage()
    }

    /// Generates an array of evenly-spaced transparent frames for the 24-frame Sprite Sheet preview.
    static func frames(_ s: Style, act: Act, heading: Float = -2.3, count: Int = 24, scale: CGFloat = 0.75, bones: Bool = false) -> [CGImage] {
        let dur = act.cycleDuration, powers = PowerFrames()
        var out: [CGImage] = []
        out.reserveCapacity(count)
        for i in 0..<count {
            let t = dur * Float(i) / Float(max(1, count))
            let sparks = powers.sample(s, act: act, heading: heading, t: t)
            if let img = image(s, act: act, t: t, heading: heading, scale: scale, bones: bones, sparks: sparks) {
                out.append(img)
            }
        }
        return out
    }

    /// Composes a transparent 24-frame PNG sprite sheet (6 columns × 4 rows).
    static func spriteSheet(_ s: Style, act: Act, heading: Float = -2.3, count: Int = 24, cols: Int = 6, cellW: Int = 240, cellH: Int = 220, bones: Bool = false) -> CGImage? {
        let rows = (count + cols - 1) / cols
        let W = cols * cellW, H = rows * cellH
        guard let c = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        let dur = act.cycleDuration, powers = PowerFrames()
        for i in 0..<count {
            let t = dur * Float(i) / Float(max(1, count))
            let sparks = powers.sample(s, act: act, heading: heading, t: t)
            guard let frame = image(s, act: act, t: t, heading: heading, scale: 1.5, bones: bones, sparks: sparks) else { continue }
            let col = i % cols, row = i / cols
            let rect = CGRect(x: col * cellW, y: H - (row + 1) * cellH, width: cellW, height: cellH)
            c.draw(frame, in: rect)
        }
        return c.makeImage()
    }

    /// Presents NSSavePanel to export a 24-frame transparent PNG sprite sheet.
    @MainActor
    static func exportSpriteSheet(_ s: Style, act: Act, heading: Float, bones: Bool) -> URL? {
        let panel = NSSavePanel()
        panel.allowedContentTypes = [.png]
        panel.canCreateDirectories = true
        let safeName = s.name.replacingOccurrences(of: " ", with: "-")
        panel.nameFieldStringValue = "CatCursor-\(safeName)-\(act.rawValue)-24f.png"
        panel.title = L("sheet.export")
        guard panel.runModal() == .OK, let url = panel.url else { return nil }
        if let sheetImg = spriteSheet(s, act: act, heading: heading, count: 24, cols: 6, cellW: 240, cellH: 220, bones: bones) {
            png(sheetImg, url.path)
            return url
        }
        return nil
    }

    /// Fit the head, ears, headwear, neck accessories and outline with 10% padding per side.
    static func portrait(_ s: Style) -> (frame: RigFrame, crop: CGRect) {
        var p = Pose(); p.headPitch = 0.3; p.headRoll = 0.1
        let f = buildRig(p, style: s, heading: -1.75, eyes: .open, spinner: -1, time: 0, shadow: 0, portrait: true)
        return (f, squareCrop(f))
    }

    // Both portrait and full-body images are displayed in square cells.
    private static func squareCrop(_ f: RigFrame) -> CGRect {
        var bounds = CGRect.null
        func include(_ v: SIMD4<Float>, _ sx: Float, _ sy: Float) {
            let r = CGFloat(v.w)
            bounds = bounds.union(CGRect(x: CGFloat(v.x) - r, y: CGFloat(v.y) - r, width: 2 * r, height: 2 * r))
            if f.u.p3.x > 0 {
                // The shader projects each endpoint onto the ground and compresses its shadow vertically.
                let rx = r * 0.85, ry = rx / 2.1
                bounds = bounds.union(CGRect(x: CGFloat(sx) - rx, y: CGFloat(sy) - ry, width: 2 * rx, height: 2 * ry))
            }
        }
        for prim in f.prims {
            include(prim.a, prim.sh.x, prim.sh.y)
            include(prim.b, prim.sh.z, prim.sh.w)
        }
        // Leave space for the shader's soft edge even with the outline disabled.
        let rim = max(1, CGFloat(f.u.p1.y))
        let side = (max(bounds.width, bounds.height) + 2 * rim) / 0.8
        return CGRect(x: bounds.midX - side / 2, y: bounds.midY - side / 2, width: side, height: side)
    }

    static func galleryFrame(_ s: Style) -> (frame: RigFrame, crop: CGRect) {
        let a = Animator()
        a.heading = -2.2; a.configure(s.animal); a.seek(0)
        let f = buildRig(a.pose, style: s, heading: a.heading, eyes: a.eyes, spinner: -1, time: 0,
                         wind: a.wind, speed: a.speed, gait: a.gait, phase: a.phase)
        return (f, squareCrop(f))
    }

    static func thumbnail(_ s: Style, px: CGFloat = 144) -> CGImage? {
        if s.animal == .picture {
            return image(s, scale: (px / 136).nextUp, crop: CGRect(x: 52, y: 40, width: 136, height: 136))
        }
        let (frame, crop) = galleryFrame(s)
        return Renderer.shared.image(frame, crop: crop, scale: (px / crop.width).nextUp)
    }

    static func head(_ s: Style, px: CGFloat) -> CGImage? {
        if s.animal == .picture { return Sticker.image(s, centered: true) }
        let (f, crop) = portrait(s)
        // Renderer truncates the scaled size to whole pixels.
        return Renderer.shared.image(f, crop: crop, scale: (px / crop.width).nextUp)
    }

    static func appIcon(_ s: Style, px: Int, look: Look = .now) -> CGImage? {
        guard let c = CGContext(data: nil, width: px, height: px, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        let S = CGFloat(px) / 1024; c.scaleBy(x: S, y: S); c.interpolationQuality = .high
        let r = CGRect(x: 100, y: 100, width: 824, height: 824), path = CGPath(roundedRect: r, cornerWidth: 186, cornerHeight: 186, transform: nil)
        c.saveGState(); c.setShadow(offset: CGSize(width: 0, height: -10 * S), blur: 24 * S, color: NSColor(white: 0, alpha: 0.3).cgColor); c.addPath(path); c.setFillColor(NSColor(hex: look.accentHex).cgColor); c.fillPath(); c.restoreGState()
        c.addPath(path); c.clip()
        let g = CGGradient(colorsSpace: nil, colors: [NSColor(hex: look.icon.0).cgColor, NSColor(hex: look.icon.1).cgColor] as CFArray, locations: nil)!
        c.drawLinearGradient(g, start: CGPoint(x: 0, y: 924), end: CGPoint(x: 0, y: 100), options: [])
        if s.animal == .picture { if let i = Sticker.image(s) { c.draw(i, in: r.insetBy(dx: 110, dy: 110)) } }
        else {
            let side: CGFloat = s.animal == .bunny ? 132 : 95
            if let i = image(s, act: .sit, heading: -1.85, scale: 824 * S / side * 1, crop: CGRect(x: 120 - side / 2, y: 58 + 22, width: side, height: side), shadow: 0, tweak: { $0.headRoll = 0.1; $0.headPitch = 0.3; $0.tailSide = 0; $0.tailUp = 0; $0.eyeOpen = 1; $0.earBack = 0 }) { c.draw(i, in: r) }
        }
        return c.makeImage()
    }

    /// Debug picture of one built-in character, large and centred (--char id out.png).
    static func char(_ id: String, _ path: String) {
        guard let s = Style.builtins.first(where: { $0.id == id }) else { print("no such character: \(id)"); return }
        guard let i = image(s, act: .idle, t: 0.3, heading: -2.3, scale: 2, crop: CGRect(x: 20, y: 4, width: 200, height: 212)) else {
            print("render failed for \(id)"); return
        }
        png(i, path)
        print("wrote \(path)")
    }

    /// Debug contact sheet of every built-in character, four views each (--chars out.png).
    @discardableResult
    static func chars(_ path: String, only: Style? = nil) -> Bool {
        let list = only.map { [$0] } ?? Style.builtins.filter { $0.animal != .picture }
        let cw = 240, ch = 220, cols = 4
        let W = cw * cols, H = ch * list.count
        guard let c = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return false }
        c.setFillColor(NSColor(hex: "E8E8E8").cgColor); c.fill(CGRect(x: 0, y: 0, width: W, height: H))
        let views: [(Act, Float, Float)] = [(.idle, 0.3, -2.3), (.sit, 0.5, -1.2), (.walk, 0.2, 3.0), (.idle, 0.3, -0.2)]
        for (r, s) in list.enumerated() {
            for (k, v) in views.enumerated() {
                guard let i = image(s, act: v.0, t: v.1, heading: v.2, scale: 1) else { return false }
                c.draw(i, in: CGRect(x: k * cw, y: H - (r + 1) * ch, width: cw, height: ch))
            }
        }
        guard let i = c.makeImage() else { return false }
        return png(i, path)
    }

    /// Test sheet: every hero running, turning, tapping and resting, on light and dark.
    static func heroes(_ path: String) {
        let list = Style.builtins.filter { $0.power != .none }, W = 1560, H = 260 * list.count, k: CGFloat = 0.9
        guard let c = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
        for (n, s) in list.enumerated() {
            let y0 = CGFloat(H - 260 * (n + 1)); c.setFillColor(NSColor(hex: "F4F4F2").cgColor); c.fill(CGRect(x: 0, y: y0, width: 1040, height: 260)); c.setFillColor(NSColor(hex: "23252B").cgColor); c.fill(CGRect(x: 1040, y: y0, width: 520, height: 260))
            for col in 0..<3 {
                let f = Follower(), p = Powers(); f.size = k; f.jump(to: CGPoint(x: 60, y: 90)); let dt = 1 / 60.0, end = col == 1 ? 70 : 34
                for i in 0..<end {
                    var m = MouseSample(); m.p = col == 1 ? CGPoint(x: 260, y: 90) : CGPoint(x: 60 + CGFloat(i) * 12.5, y: 95 + 45 * sin(CGFloat(i) * 0.12)); if col == 1 { m.leftClicks = i == 60 ? 1 : 0; if i == 0 { f.jump(to: CGPoint(x: 230, y: 90)) } }
                    f.step(dt, m)
                    p.step(dt, s, feet: f.pos, k: k, act: f.anim.act, heading: f.anim.heading, cue: f.cue)
                }
                let view = CGRect(x: 0, y: 0, width: 520, height: 260), o = CGPoint(x: CGFloat(col) * 520, y: y0)
                if let g = SparkRenderer.shared.image(p.sparks(s, k: k), view, scale: 1) { c.draw(g, in: view.offsetBy(dx: o.x, dy: o.y)) }
                let a = f.anim, r = buildRig(a.pose, style: s, heading: a.heading, eyes: a.eyes, spinner: -1, time: a.time, wind: a.wind, speed: a.speed, gait: a.gait, phase: a.phase), box = CGRect(x: 0, y: 0, width: 240, height: 220)
                if let g = Renderer.shared.image(r, crop: box, scale: k) { c.draw(g, in: CGRect(x: o.x + f.pos.x - 120 * k, y: o.y + f.pos.y - 58 * k, width: 240 * k, height: 220 * k)) }
            }
        }
        if let i = c.makeImage() { png(i, path) }
    }

    /// Test sheet: every toy, played with the real springs, a picture every 0.35 s.
    static func toys(_ path: String) {
        let cw = 200, chh = 184, cols = 18, rows = Plaything.real.count * 2, W = cw * cols / 2, H = chh * rows * 2
        guard let c = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
        c.setFillColor(NSColor(hex: "F4F4F2").cgColor); c.fill(CGRect(x: 0, y: 0, width: W, height: H))
        for (n, toy) in Plaything.real.enumerated() { for side in 0..<2 {
            let a = Animator(), s = Style.builtins[[1, 0, 8, 4][(n + side) % 4]]; a.heading = side == 0 ? -2.35 : -0.8; a.toys = toy; a.play(.sit); a.snap(); a.play(.play)
            for k in 0..<cols {
                for _ in 0..<21 { a.step(1 / 60) }
                let f = buildRig(a.pose, style: s, heading: a.heading, eyes: a.eyes, spinner: -1, time: a.time), row = (n * 2 + side) * 2 + k / 9
                let o = CGRect(x: (k % 9) * cw, y: H - (row + 1) * chh, width: cw, height: chh), box = CGRect(x: 0, y: 0, width: 240, height: 220)
                c.saveGState(); c.translateBy(x: o.minX, y: o.minY); c.scaleBy(x: CGFloat(cw) / 240, y: CGFloat(cw) / 240)
                if let g = Renderer.shared.image(f, crop: box, scale: 1) { c.draw(g, in: box) }; Effects.draw(c, a, f, s); c.restoreGState()
            }
        } }
        if let i = c.makeImage() { png(i, path) }
    }

    @discardableResult
    static func png(_ i: CGImage, _ path: String) -> Bool {
        guard let data = NSBitmapImageRep(cgImage: i).representation(using: .png, properties: [:]) else { return false }
        do { try data.write(to: URL(fileURLWithPath: path)); return true }
        catch { print(error.localizedDescription); return false }
    }

    static func sheet(_ path: String) {
        let acts: [(Act, [Float])] = [(.idle, [0, 0.6, 1.2, 1.7]), (.walk, [0, 0.15, 0.3, 0.45]), (.run, [0, 0.1, 0.2, 0.3]), (.sit, [0, 0.8, 1.6, 2.4]), (.loading, [0, 0.4, 0.9, 1.3]), (.sleep, [0.6, 1.5, 2.4, 3.3]),
            (.leftPaw, [0.03, 0.12, 0.2, 0.4]), (.rightPaw, [0.03, 0.12, 0.2, 0.4]), (.bothPaws, [0.03, 0.12, 0.2, 0.4]), (.fall, [0.2, 0.5, 1.4, 2.4]), (.purr, [0.2, 0.7, 1.0, 1.5]), (.stretch, [0.1, 0.3, 0.6, 1.0]),
            (.meow, [0.08, 0.3, 0.6, 1.0]), (.roll, [0, 0.3, 0.7, 1.0]), (.drag, [0, 0.2, 0.4, 0.6]), (.wake, [0.05, 0.3, 0.5, 0.8])]
        let cw = 200, chh = 184, W = cw * 8 , H = chh * 13
        guard let c = CGContext(data: nil, width: W, height: H, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return }
        c.setFillColor(NSColor(hex: "E8E8E8").cgColor); c.fill(CGRect(x: 0, y: 0, width: W, height: H))
        func put(_ i: CGImage?, _ col: Int, _ row: Int) { if let i { c.draw(i, in: CGRect(x: col * cw, y: H - (row + 1) * chh, width: cw, height: chh)) } }
        for (n, a) in acts.enumerated() { for (k, t) in a.1.enumerated() { put(image(Style.builtins[0], act: a.0, t: t, scale: 1), (n % 2) * 4 + k, n / 2) } }
        for k in 0..<8 { put(image(Style.builtins[0], act: .walk, t: 0.2, heading: Float(k) * .pi / 4, scale: 1), k, 8) }
        for k in 0..<8 { put(image(Style.builtins[1], act: .walk, t: 0.2, heading: Float(k) * .pi / 4, scale: 1), k, 9) }
        for (k, s) in Style.builtins.prefix(12).enumerated() { put(image(s, act: k < 8 ? .idle : .sit, scale: 1), k % 8, 10 + k / 8) }
        for k in 0..<4 { put(image(Style.builtins[k + 6], act: .walk, t: 0.2, heading: -0.6, scale: 1), 4 + k, 11) }
        for k in 0..<8 { put(image(Style.builtins[k + 2 > 10 ? k : k + 2], act: [.sit, .sleep, .meow, .run][k % 4], t: 1 * (k % 4 == 2 ? 0.3 : 1.5), scale: 1, bones: k == 7), k, 12) }
        if let i = c.makeImage() { png(i, path) }
    }
}

/// "Picture" characters: an emoji or the user's own image with a sticker edge.
enum Sticker {
    private static var cache: [String: CGImage] = [:]
    static func image(_ s: Style, centered: Bool = false) -> CGImage? {
        let key = "\(centered)|\(s.emoji)|\(s.imageFile ?? "")|\(s.outline)|\(s.outlineWidth)"
        if let i = cache[key] { return i }
        let N = 360, c = { CGContext(data: nil, width: N, height: N, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)! }
        let base = c(), box = CGRect(x: 30, y: 30, width: 300, height: 300)
        base.interpolationQuality = .high
        if let f = s.imageFile, let url = Store.sticker(f), let n = NSImage(contentsOf: url), let g = n.cgImage(forProposedRect: nil, context: nil, hints: nil) {
            let k = min(box.width / CGFloat(g.width), box.height / CGFloat(g.height)), w = CGFloat(g.width) * k, h = CGFloat(g.height) * k
            base.draw(g, in: CGRect(x: 180 - w / 2, y: centered ? 180 - h / 2 : 30, width: w, height: h))
        } else {
            NSGraphicsContext.current = NSGraphicsContext(cgContext: base, flipped: false)
            let a = NSAttributedString(string: s.emoji.isEmpty ? "🐾" : s.emoji, attributes: [.font: NSFont.systemFont(ofSize: 230)]), z = a.size()
            a.draw(at: CGPoint(x: 180 - z.width / 2, y: 180 - z.height / 2))
            NSGraphicsContext.current = nil
        }
        guard let art = base.makeImage() else { return nil }
        let mask = c(); mask.draw(art, in: CGRect(x: 0, y: 0, width: N, height: N)); mask.setBlendMode(.sourceIn); mask.setFillColor(NSColor(hex: s.outline).cgColor); mask.fill(CGRect(x: 0, y: 0, width: N, height: N))
        let out = c()
        if let m = mask.makeImage() { for i in 0..<32 { let g = CGFloat(i) / 32 * 2 * .pi, r = 10 * CGFloat(s.outlineWidth); out.draw(m, in: CGRect(x: cos(g) * r, y: sin(g) * r, width: CGFloat(N), height: CGFloat(N))) } }
        out.draw(art, in: CGRect(x: 0, y: 0, width: N, height: N))
        let r = out.makeImage(); if cache.count > 30 { cache.removeAll() }; cache[key] = r; return r
    }
}
