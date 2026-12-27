import AppKit
import simd

/// Tests that use a scripted mouse, so the real pointer is never moved.
enum SelfTest {
    /// Runs the follower without any window and checks each reaction.
    static func logic() -> Bool {
        var ok = true
        func check(_ n: String, _ b: Bool, _ note: String = "") { print(b ? "PASS" : "FAIL", n, note); ok = ok && b }
        func run(_ secs: Double, _ f: Follower, _ g: (Double, Int) -> MouseSample) -> Set<Act> { var s = Set<Act>(); for i in 0..<Int(secs * 60) { f.step(1 / 60, g(Double(i) / 60, i)); s.insert(f.anim.act) }; return s }
        func at(_ x: CGFloat, _ y: CGFloat) -> MouseSample { var m = MouseSample(); m.p = CGPoint(x: x, y: y); return m }
        func fresh() -> Follower { let f = Follower(); f.size = 0.72; f.jump(to: CGPoint(x: 500, y: 500)); _ = run(1.5, f) { _, _ in at(500, 500) }; return f }

        var f = fresh(); check("settles to idle", f.anim.act == .idle, f.anim.act.rawValue)
        let paw = projectGround(cos(f.anim.heading) * 33, sin(f.anim.heading) * 33)
        check("paws rest on the pointer", hypot(f.pos.x + CGFloat(paw.x) * 0.72 - 500, f.pos.y + CGFloat(paw.y) * 0.72 - 501) < 2)
        for (n, x, y) in [("right", 900.0, 500.0), ("left", 100, 500), ("up", 500, 900), ("down", 500, 100)] {
            f = fresh(); let s = run(0.6, f) { _, _ in at(x, y) }
            check("runs \(n)", s.contains(.run)); check("catches up \(n)", hypot(f.pos.x - x, f.pos.y - y) < 45, "gap \(Int(f.gap))")
        }
        for (n, a) in [("right", Float(0)), ("left", .pi), ("up", .pi / 2), ("down", -.pi / 2)] { for v in [60.0, 150, 400] {
            f = fresh(); _ = run(1, f) { t, _ in at(500 + CGFloat(cos(a)) * v * t, 500 + CGFloat(sin(a)) * v * t) }
            check("faces \(n) when going \(n) at \(Int(v))", abs(wrapAngle(f.anim.heading - a)) < 0.3, "\(f.anim.heading)")
        } }
        f = fresh(); var worst: Float = 0; _ = run(20, f) { t, i in   // frantic use: the springs must never fly apart
            var m = at(500 + 380 * CGFloat(sin(t * 3.1) * cos(t * 1.7)), 500 + 300 * CGFloat(sin(t * 2.3))); m.leftClicks = i % 47 == 0 ? 1 : 0; m.scroll = i % 200 < 30 ? 6 : 0
            let p = f.anim.pose; worst = max(worst, simd_length(p.head), simd_length(p.hip), simd_length(p.chest), simd_length(p.fl)); if worst.isNaN { worst = 999 }; return m }
        check("body holds together", worst < 95, "\(worst)")
        f = fresh(); for _ in 0..<40 { var m = at(900, 500); m.leftClicks = 1; f.step(0.5, m) }
        check("survives a slow computer", simd_length(f.anim.pose.head) < 95)
        f = fresh(); check("slow move walks", run(1, f) { t, _ in at(500 + 90 * t, 500) }.contains(.walk))
        f = fresh(); check("left click", run(0.1, f) { _, i in var m = at(500, 500); m.leftClicks = i == 2 ? 1 : 0; return m }.contains(.leftPaw))
        f = fresh(); check("right click", run(0.1, f) { _, i in var m = at(500, 500); m.rightClicks = i == 2 ? 1 : 0; return m }.contains(.rightPaw))
        f = fresh(); check("middle click", run(0.1, f) { _, i in var m = at(500, 500); m.otherClicks = i == 2 ? 1 : 0; return m }.contains(.bothPaws))
        f = fresh(); check("drag", run(0.5, f) { t, i in var m = at(500 + 100 * t, 500); m.left = true; m.leftClicks = i == 0 ? 1 : 0; return m }.contains(.drag))
        _ = run(1, f) { _, _ in at(550, 500) }; check("drag ends", f.anim.act == .idle, f.anim.act.rawValue)
        f = fresh(); check("scroll rolls", run(0.4, f) { _, _ in var m = at(500, 500); m.scroll = 4; return m }.contains(.roll))
        _ = run(1, f) { _, _ in at(500, 500) }; check("roll ends", f.anim.act == .idle, f.anim.act.rawValue)
        f = fresh(); check("volume talks", run(0.1, f) { _, i in var m = at(500, 500); m.volume = i == 1 ? 0.5 : nil; return m }.contains(.meow))
        f = fresh(); check("busy waits", run(0.2, f) { _, _ in var m = at(500, 500); m.busy = true; return m }.contains(.loading))
        f = fresh(); var s = run(1.6, f) { t, _ in at(500 + 35 * CGFloat(sin(t * 2 * .pi * 3)), 500) }; check("gentle shake purrs", s.contains(.purr) && !s.contains(.fall))
        f = fresh(); s = run(1.6, f) { t, _ in at(500 + 150 * CGFloat(sin(t * 2 * .pi * 4)), 500) }; check("hard shake falls", s.contains(.fall) && !s.contains(.purr))
        for (n, wide, fast, a) in [("spinning", 150.0, 4.0, Act.fall), ("purring", 35.0, 3.0, Act.purr)] {
            f = fresh()
            for i in 0..<200 where f.anim.act != a { f.step(1 / 60.0, at(500 + CGFloat(wide * sin(Double(i) / 60 * 2 * .pi * fast)), 500)) }
            var stalls = 0, busy = 0, far: CGFloat = 0
            for i in 0..<100 {
                let q = Double(i) / 60 * 2.2, p = f.pos
                f.step(1 / 60.0, at(500 + CGFloat(400 * sin(q)), 900 - CGFloat(400 * cos(q))))
                if f.anim.act == a { busy += 1 }
                if i > 30 { far = max(far, f.gap); if hypot(f.pos.x - p.x, f.pos.y - p.y) < 2 { stalls += 1 } }
            }
            check("glides along while \(n)", stalls == 0 && busy == 100 && far < 260)
        }
        f = fresh(); s = run(60, f) { _, _ in at(500, 500) }; check("sits, then sleeps", s.contains(.sit) && f.anim.act == .sleep)
        check("wakes", run(0.3, f) { _, _ in at(530, 500) }.contains(.wake))
        f = fresh(); f.allowSleep = false; check("no nap when off", !run(60, f) { _, _ in at(500, 500) }.contains(.sleep))
        func left(_ toy: Plaything) -> Follower { let f = fresh(); f.toy = toy; return f }
        f = left(.yarn); check("does not play too soon", !run(8, f) { _, _ in at(500, 500) }.contains(.play)); s = run(40, f) { _, _ in at(500, 500) }
        check("plays when left alone, with breaks", s.contains(.play) && s.contains(.sit) && !s.contains(.sleep)); _ = run(40, f) { _, _ in at(500, 500) }; check("sleeps after playing", f.anim.act == .sleep)
        f = left(.fish); check("plays nothing while you type", !run(60, f) { _, i in var m = at(500, 500); m.typed = i % 60 == 0; return m }.contains(.play))
        for toy in Plaything.real {
            f = left(toy); _ = run(18, f) { _, _ in at(500, 500) }; check("plays with \(toy.rawValue)", f.anim.act == .play && f.anim.toy == toy && f.anim.toyShow > 0.95)
            var jump: Float = 0, body: Float = 0, was = toy.spot(0).p; for i in 1..<3000 { let p = toy.spot(Float(i) / 120).p; jump = max(jump, simd_length(p - was)); was = p }
            let a = Animator(); a.toys = toy; a.play(.play); for _ in 0..<1500 { a.step(1 / 60); body = max(body, simd_length(a.pose.head), simd_length(a.pose.fl), simd_length(a.pose.hl)) }
            check("\(toy.rawValue) moves smoothly", jump < 5 && body < 95, "\(jump) \(body)")
            _ = run(0.1, f) { _, _ in at(560, 500) }; check("drops the \(toy.rawValue) when the mouse moves", f.anim.act != .play); _ = run(0.4, f) { _, _ in at(560, 500) }; check("and it is gone", f.anim.toyShow < 0.02)
        }
        f = left(.none); check("no toy, no play", !run(39, f) { _, _ in at(500, 500) }.contains(.play)); f = left(.any); _ = run(18, f) { _, _ in at(500, 500) }; check("surprise picks a real toy", Plaything.real.contains(f.anim.toy) && f.anim.act == .play)
        func cues(_ secs: Double, _ g: (Double, Int) -> MouseSample) -> [Act] { let f = fresh(); var l: [Act] = []; for i in 0..<Int(secs * 60) { f.step(1 / 60, g(Double(i) / 60, i)); if let c = f.cue { l.append(c) } }; return l }
        check("one sound per click", cues(1) { _, i in var m = at(500, 500); m.leftClicks = i == 2 ? 1 : 0; return m } == [.leftPaw])
        check("one sound per scroll", cues(1) { _, _ in var m = at(500, 500); m.scroll = 4; return m } == [.roll])
        check("one sound per volume change", cues(1) { _, i in var m = at(500, 500); m.volume = i == 1 ? 0.5 : nil; return m } == [.meow])
        check("hard shake sounds once", cues(1.6) { t, _ in at(500 + 150 * CGFloat(sin(t * 2 * .pi * 4)), 500) } == [.fall])
        check("moving and resting are silent", cues(60) { t, _ in at(500 + min(400, 300 * t), 500) }.isEmpty)
        let broken = Sounds.shared.broken(); check("every sound file plays", broken.isEmpty, broken.joined(separator: " "))
        for _ in 0..<200 { let r = Style.random(); if (try? JSONDecoder().decode(Style.self, from: JSONEncoder().encode(r))) != r { check("style round trip", false) } }
        f = fresh(); _ = run(0.6, f) { _, _ in at(900, 500) }; _ = run(1.5, f) { _, _ in at(900, 500) }
        check("turns back to face you", abs(wrapAngle(f.anim.heading + 0.8)) < 0.1, "\(f.anim.heading)")
        let heroes = Style.builtins.filter { $0.power != .none }
        let expected: [String: Power] = ["voltpaw": .lightning, "emberfox": .fire, "frostbun": .ice,
                                         "bouldor": .quake, "duskclaw": .shadow, "novahound": .stars]
        check("Metal primitive layout", Renderer.checkLayout())
        check("stable shader species indices", Animal.allCases.firstIndex(of: .koi) == 68
              && Animal.allCases.firstIndex(of: .lobster) == 78 && Animal.allCases.firstIndex(of: .swallow) == 79)
        if let swallow = Style.builtins.first(where: { $0.id == "swallow" }) {
            let frame = Still.galleryFrame(swallow).frame
            check("swallow forked tail and pointed wings", frame.u.p3.z == 79
                  && frame.prims.filter { $0.info.x == Part.tail.rawValue }.count == 3
                  && frame.prims.filter { $0.info.x == Part.body.rawValue && $0.b.w == 0.9 }.count == 2)
        }
        let profiles = Animal.allCases.filter { !$0.isBespoke }
        check("catalogue presets, profiles and voices", profiles.count == 51 && Sounds.names.count == 85
              && Set(profiles.map(\.rawValue)) == Set(SpeciesData.profiles.keys)
              && Set(Catalog.animals) == Set(SpeciesData.profiles.keys)
              && Set(Catalog.words.keys) == Set(Catalog.animals)
              && profiles.allSatisfy { animal in Style.builtins.contains { $0.animal == animal } })
        check("hero gallery group", heroes.count == Style.builtins.filter { $0.group == .heroes }.count)
        var edited = Style.builtins[0]
        edited.changeAnimal(to: .cow)
        check("changing species selects the catalogue coat", edited.pattern == .patches && edited.resolvedTail == .classic)
        edited.pattern = .hood
        edited.changeAnimal(to: .panda)
        check("changing species preserves hero suits", edited.pattern == .hood)
        let switched = Animator()
        switched.configure(.jellyfish)
        switched.configure(.cat)
        check("switching back clears the catalogue gait", switched.goalPose.head == Animator().goalPose.head)
        check("93 distinct presets", Style.builtins.count == 93 && Set(Style.builtins.map(\.id)).count == 93)
        check("menu bar portraits are centered and unclipped", Style.builtins.filter { $0.animal != .picture }.allSatisfy { s in
            let (frame, crop) = Still.portrait(s)
            let ends = frame.prims.flatMap { [$0.a, $0.b] }
            guard frame.prims.first?.info.x == Part.head.rawValue, crop.width == crop.height,
                  let low = ends.map({ $0.y - $0.w }).min(), let high = ends.map({ $0.y + $0.w }).max() else { return false }
            let bottom = CGFloat(low) - crop.minY, top = crop.maxY - CGFloat(high)
            return min(bottom, top) > CGFloat(frame.u.p1.y) && abs(bottom - top) < 0.001
        })
        let neckwear = Style.builtins.filter { [.bow, .collar, .cape].contains($0.accessory) }
        check("menu bar accessories extend below the chin", !neckwear.isEmpty && neckwear.allSatisfy { s in
            let parts = Still.portrait(s).frame.prims
            guard let head = parts.first, head.info.x == Part.head.rawValue else { return false }
            let chin = min(head.a.y - head.a.w, head.b.y - head.b.w)
            return parts.contains { $0.info.x == Part.acc.rawValue && min($0.a.y - $0.a.w, $0.b.y - $0.b.w) < chin }
        })
        check("six original heroes", heroes.count == 6 && heroes.allSatisfy {
            expected[$0.id] == $0.power && $0.accessory == .cape && $0.pattern.isSuit
        })
        check("all presets round trip", (try? JSONDecoder().decode([Style].self, from: JSONEncoder().encode(Style.builtins))) == Style.builtins)
        for hero in heroes {
            let powers = Powers(seed: 1)
            f = fresh()
            func advance(_ m: MouseSample) {
                f.step(1 / 60, m)
                powers.step(1 / 60, hero, feet: f.pos, k: f.size, act: f.anim.act, heading: f.anim.heading, cue: f.cue)
            }
            for i in 1...60 { advance(at(500 + CGFloat(i) * 10, 500)) }
            let trail = powers.sparks(hero, k: f.size)
            powers.clear()
            var tap = at(1100, 500); tap.leftClicks = 1; advance(tap)
            let burst = powers.sparks(hero, k: f.size)
            check("\(hero.name) trail and click", trail.count > 10 && burst.count > 3)
            for _ in 0..<2700 { advance(at(1100, 500)) }
            check("\(hero.name) sleeps without particles", f.anim.act == .sleep && powers.empty)

            let frames = PowerFrames()
            let first = frames.sample(hero, act: .run, heading: 0, t: 0)
            _ = frames.sample(hero, act: .run, heading: 0, t: 0.25)
            check("\(hero.name) replay matches export", !first.isEmpty && frames.sample(hero, act: .run, heading: 0, t: 0) == first)
            powers.step(1 / 60, hero, feet: .zero, k: 1, act: .bothPaws, heading: 0, cue: .bothPaws)
            var sticker = hero; sticker.animal = .picture
            powers.step(1 / 60, sticker, feet: .zero, k: 1, act: .bothPaws, heading: 0, cue: .bothPaws)
            check("\(hero.name) switching to a sticker clears effects", powers.empty)
        }
        if ProcessInfo.processInfo.environment["CATCURSOR_DIR"] != nil {
            let root = Store.folder.appendingPathComponent(UUID().uuidString)
            func freshModel() -> Model { Model(store: StyleStore(folder: root.appendingPathComponent("settings"))) }
            let q = freshModel(), was = (q.sounds, q.soundVolume); q.sounds = false; q.soundVolume = 0.3
            check("sound settings are remembered", { let r = freshModel(); return !r.sounds && r.soundVolume == 0.3 }()); (q.sounds, q.soundVolume) = was
            let appearance = (q.language, q.look, q.toy)
            q.language = "ja"; q.look = .parts; q.toy = .feather
            let saved = freshModel()
            check("language, theme and toy survive restart", saved.language == "ja" && saved.look == .parts && saved.toy == .feather)
            (q.language, q.look, q.toy) = appearance
            let a = freshModel(); a.selected = "marmalade"; a.edit { $0.fur = "3366FF" }; a.edit { $0.name = "Blue" }
            check("editing a built-in makes one copy", a.custom.count == 1 && a.current.name == "Blue" && Style.builtins[1].fur == "F08C2E")
            a.save(); let b = freshModel(); check("custom style survives a restart", b.custom == a.custom && b.current == a.current)
            b.remove(b.current); check("delete falls back to Midnight", b.custom.isEmpty && b.current.id == "midnight")
            do { try storage(root) { check($0, $1) } }
            catch { check("style storage", false, error.localizedDescription) }
        }
        if let en = Lang.english {     // only inside the finished app, where the language files are
            let ids = Lang.all.filter { $0.file == nil }.map(\.id); check("ships five languages", Set(ids).isSuperset(of: ["en", "zh-Hans", "fr", "ja", "es"]), "\(ids)")
            for l in Lang.all where l.file == nil && l.id != "en" { let gone = en.texts.keys.filter { Language.base($0) == $0 && l.texts[$0] == nil }; check("\(l.name) is complete", gone.isEmpty, gone.joined(separator: " ")) }
            var missing: [String] = []; func need(_ k: String) { if en.texts[k] == nil { missing.append(k) } }
            Act.allCases.forEach { need("move.\($0.rawValue)") }; Plaything.allCases.forEach { need("toy.\($0.rawValue)") }; Animal.allCases.forEach { need("animal.\($0.rawValue)") }; Pattern.allCases.forEach { need("pattern.\($0)") }; Accessory.allCases.forEach { need("wear.\($0.rawValue)") }; Power.allCases.forEach { need("power.\($0.rawValue)") }; Style.builtins.forEach { need("style.\($0.id)") }
            check("every move and style has a text", missing.isEmpty, missing.joined(separator: " "))
            Lang.use("en"); check("English stays as it was", Style.builtins.allSatisfy { $0.shortName == $0.name && $0.says == $0.word } && Animal.cat.label == "Cat" && L("menu.off") == "Turn Off" && L("cursor.login") == "Open when I log in")
            func finds(_ w: [String]) -> String? { Lang.match(w)?.id }
            check("follows the computer", finds(["fr-CA"]) == "fr" && finds(["zh-CN"]) == "zh-Hans" && finds(["zh-Hans-SG"]) == "zh-Hans" && finds(["es_MX"]) == "es" && finds(["ja"]) == "ja" && finds(["xx", "ja-JP"]) == "ja" && finds(["en-GB", "fr"]) == "en")
            check("Traditional Chinese readers don't get Simplified", finds(["zh-Hant-TW"]) == nil && finds(["zh-HK"]) == nil)
            Lang.use("fr"); var mine = Style.builtins.first { $0.id == "bear" }!; let shown = mine.shortName; mine.id = "X"; mine.name = "Bear"; mine.word = "Hello"
            check("built-in styles are translated, own names and words are not", shown == "Ours" && mine.shortName == "Bear" && mine.says == "Hello" && Style.builtins.first { $0.id == "bear" }!.says == "GROAR !")
            check("a copy of a copy keeps its name", Model.copyName("Ours") == "Ours à moi" && Model.copyName("Ours à moi") == "Ours à moi")
            check("fills in words", L("delete.ask", ["name": "{name} $1"]) == "Supprimer « {name} $1 » ?")
            func read(_ s: String) -> Language? { try? Language(Data(s.utf8), id: "t", english: en.texts) }
            let bits = read(#"{"language":"Test","code":"xx","texts":{"tab.style":"Look","delete.ask":"Gone?","nonsense":"x","tab.cursor":5,"edit.nose":" ","menu.off.mac":"Uit"}}"#)
            check("keeps only the good lines of a file", bits?.texts == ["tab.style": "Look", "menu.off.mac": "Uit"], "\(bits?.texts ?? [:])")
            check("refuses broken files", read("{") == nil && read("[]") == nil && read(#"{"texts":{"tab.style":"x"}}"#) == nil && read(#"{"language":"A","texts":{}}"#) == nil)
            check("the file to translate opens again", read(Lang.template())?.texts.count == en.texts.count && Lang.template().contains("My language"))
            Lang.use("")
        } else { check("ships languages", false) }
        return ok
    }

    private static func storage(_ root: URL, check: (String, Bool) -> Void) throws {
        let fm = FileManager.default, old = root.appendingPathComponent("old"), new = root.appendingPathComponent("new")
        let source = old.appendingPathComponent("styles.json"), file = new.appendingPathComponent("styles.json")
        try fm.createDirectory(at: old, withIntermediateDirectories: true)
        let data = Data("""
        [{"id":"mask","animal":"fox","pattern":6},
         {"id":"hood","pattern":7,"accessory":"cape","hero":"lightning"},
         {"id":"giant","animal":"panda","pattern":6,"tailKind":"puff","crest":"none"},
         {"id":"red","animal":"redpanda","pattern":7,"tailKind":"ringed"},
         {"id":"mix","animal":"cat","pattern":6,"crest":"plates","hero":"ice"},
         {"id":"sticker","animal":"picture","imageFile":"pet.png"}]
        """.utf8)
        try data.write(to: source)
        let image = Data("sticker data".utf8)
        try image.write(to: old.appendingPathComponent("pet.png"))
        try fm.createSymbolicLink(at: old.appendingPathComponent("link.png"), withDestinationURL: old.appendingPathComponent("pet.png"))
        func openStore() -> StyleStore { StyleStore(folder: new, legacy: old) }
        let store = openStore()
        var styles = try store.load()
        check("mask and hood coexist with both panda patterns", styles.map(\.pattern) == [.suit, .hood, .panda, .redpanda, .panda, .solid])
        check("sticker copied", try Data(contentsOf: new.appendingPathComponent("pet.png")) == image)
        check("sticker paths stay local", Store.sticker("../old/pet.png", in: new) == nil && Store.sticker("link.png", in: old) == nil)
        guard styles.count == 6 else { return }
        check("legacy powers and Studio anatomy", styles[0].power == .none && styles[1].power == .lightning && styles[1].accessory == .cape
              && styles[3].tailKind == .ringed && styles[4].crest == .plates && styles[4].power == .ice)
        styles[1].power = .none; styles[3].power = .fire
        try store.save(styles)
        check("power edits persist", try openStore().load() == styles)
        try store.save([])
        check("empty list is not reimported", try openStore().load().isEmpty)
        check("legacy file untouched", try Data(contentsOf: source) == data)

        let mixed = Data(#"[{"id":"a","futureKey":42},{"id":"b","animal":"unknown"},{"id":"c","hero":"future"},{"id":"d","pattern":9}]"#.utf8)
        try mixed.write(to: file)
        let model = Model(store: openStore())
        check("skip only unreadable rows", model.custom.map(\.id) == ["a", "d"] && model.styleWarning != nil)
        model.save()
        check("unchanged file stays byte-identical", try Data(contentsOf: file) == mixed)
        model.selected = "a"; model.edit { $0.power = .stars }; model.save()
        let rows = try JSONSerialization.jsonObject(with: Data(contentsOf: file)) as? [[String: Any]] ?? []
        check("unknown fields and rows survive edits", rows.count == 4 && rows[0]["futureKey"] as? Int == 42
              && rows[0]["hero"] as? String == "stars" && rows[1]["animal"] as? String == "unknown" && rows[2]["hero"] as? String == "future")
        let external = Data("[]".utf8)
        try external.write(to: file)
        model.edit { $0.name = "New" }; model.save()
        check("external changes are not overwritten", try Data(contentsOf: file) == external && model.styleWarning != nil)
        for invalid in ["[", "{}"] {
            let bytes = Data(invalid.utf8)
            try bytes.write(to: file)
            let broken = Model(store: openStore())
            broken.save()
            check("bad configuration is protected", try Data(contentsOf: file) == bytes && !broken.canEditStyles && broken.styleWarning != nil)
        }
    }

    /// Plays every reaction on screen with a scripted pointer, saving pictures of the overlay window only.
    static func run(_ o: Overlay, _ m: Model) {
        let s = NSScreen.main!.frame, c = CGPoint(x: s.midX, y: s.midY)
        o.script = { t in
            var x = MouseSample(); x.p = c
            switch t {
            case ..<1.5: x.p = CGPoint(x: c.x + 300 * cos(t * 3), y: c.y + 160 * sin(t * 3))
            case ..<3: x.leftClicks = 0; if abs(t - 2.2) < 0.009 { x.leftClicks = 1 }
            case ..<4: x.scroll = 5
            case ..<5.5: if abs(t - 4.4) < 0.009 { x.volume = 0.8 }
            case ..<7: x.p = CGPoint(x: c.x + 160 * sin(t * 25), y: c.y)
            case ..<10: break
            default: return nil
            }
            return x
        }
        o.start()
        guard let i = CommandLine.arguments.firstIndex(of: "--selftest"), CommandLine.arguments.count > i + 1 else { return }
        let dir = CommandLine.arguments[i + 1]; var n = 0
        Timer.scheduledTimer(withTimeInterval: 0.31, repeats: true) { _ in
            n += 1; snap(o.windowNumber, "\(dir)/f\(n).png")
            if let power = o.power, power.showing { snap(power.windowNumber, "\(dir)/p\(n).png") }
        }
    }

    // Render just the pet window without starting the pointer, preferences or event monitors.
    static func snapPet(_ s: Style, _ act: Act, _ path: String) -> Bool {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let win = overlayWindow(CGSize(width: 240 * 0.72, height: 220 * 0.72), level: 2001)
        let view = CatView(frame: .zero)
        win.contentView = view
        win.center(); win.orderFrontRegardless()
        defer { win.close() }
        let a = Animator()
        a.heading = -2.3; a.configure(s.animal); a.play(act); a.seek(0.5)
        view.render(a, s)
        RunLoop.main.run(until: Date(timeIntervalSinceNow: 0.25))
        return snap(win.windowNumber, path)
    }

    /// Picture of one of this app's own windows (needs no Screen Recording permission).
    @discardableResult
    static func snap(_ id: Int, _ path: String) -> Bool {
        typealias Fn = @convention(c) (CGRect, UInt32, UInt32, UInt32) -> Unmanaged<CGImage>?
        guard let f = dlsym(dlopen(nil, RTLD_NOW), "CGWindowListCreateImage"),
              let i = unsafeBitCast(f, to: Fn.self)(.null, CGWindowListOption.optionIncludingWindow.rawValue, UInt32(id), CGWindowImageOption.boundsIgnoreFraming.rawValue)?.takeRetainedValue() else { return false }
        return Still.png(i, path)
    }
}
