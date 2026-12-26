import Foundation
import UniformTypeIdentifiers

enum Store {
    private static let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
    private static let override = ProcessInfo.processInfo.environment["CATCURSOR_DIR"]
    static let folder = override.map { URL(fileURLWithPath: $0, isDirectory: true) } ?? support.appendingPathComponent("CatCursor Studio")
    static let legacy = override == nil ? support.appendingPathComponent("Cat Cursor") : nil

    static func sticker(_ name: String, in folder: URL = folder) -> URL? {
        guard name == (name as NSString).lastPathComponent,
              UTType(filenameExtension: (name as NSString).pathExtension)?.conforms(to: .image) == true else { return nil }
        let url = folder.appendingPathComponent(name)
        guard let values = try? url.resourceValues(forKeys: [.isRegularFileKey, .isSymbolicLinkKey]),
              values.isRegularFile == true, values.isSymbolicLink == false else { return nil }
        return url
    }
}

/// Both predecessors wrote to "Cat Cursor". Only read it once, never write back to it.
final class StyleStore {
    private let folder: URL, legacy: URL?
    private var file: URL { folder.appendingPathComponent("styles.json") }
    private var snapshot: Data?
    private var saved: [Style] = []
    private var unrecognized: [(Int, Any)] = []
    private var extraFields: [String: [String: Any]] = [:]
    private(set) var loaded = false
    var warning: String? {
        unrecognized.isEmpty ? nil : L("error.unknown", ["count": String(unrecognized.count)])
    }

    convenience init() { self.init(folder: Store.folder, legacy: Store.legacy) }

    init(folder: URL, legacy: URL? = nil) {
        self.folder = folder
        self.legacy = legacy
    }

    private func read(_ url: URL) throws -> Data? {
        do { return try Data(contentsOf: url) }
        catch CocoaError.fileReadNoSuchFile { return nil }
    }

    func load() throws -> [Style] {
        loaded = false
        saved.removeAll()
        unrecognized.removeAll()
        extraFields.removeAll()
        let fm = FileManager.default
        try fm.createDirectory(at: folder, withIntermediateDirectories: true)
        snapshot = try read(file)
        let source = try snapshot ?? legacy.flatMap { try read($0.appendingPathComponent("styles.json")) }
        guard let rows = try JSONSerialization.jsonObject(with: source ?? Data("[]".utf8)) as? [Any] else {
            throw CocoaError(.fileReadCorruptFile)
        }
        let decoder = JSONDecoder()
        var ids = Set(Style.builtins.map(\.id))
        for (index, row) in rows.enumerated() {
            guard let fields = row as? [String: Any],
                  fields["id"] != nil || fields["name"] is String || fields["animal"] is String,
                  let data = try? JSONSerialization.data(withJSONObject: fields),
                  let style = try? decoder.decode(Style.self, from: data),
                  !style.id.isEmpty, ids.insert(style.id).inserted else {
                unrecognized.append((index, row))
                continue
            }
            saved.append(style)
            extraFields[style.id] = fields.filter { Style.CodingKeys(rawValue: $0.key) == nil }
        }
        if snapshot == nil, let legacy {
            for case let row as [String: Any] in rows {
                guard let name = row["imageFile"] as? String, let image = Store.sticker(name, in: legacy) else { continue }
                let destination = folder.appendingPathComponent(name)
                if !fm.fileExists(atPath: destination.path) { try fm.copyItem(at: image, to: destination) }
            }
            // Write last: a failed import can be retried. An empty list still marks a completed import.
            try write(saved)
        }
        loaded = true
        return saved
    }

    func save(_ styles: [Style]) throws {
        guard loaded, styles != saved else { return }
        try write(styles)
        saved = styles
    }

    private func write(_ styles: [Style]) throws {
        let encoded = try JSONEncoder().encode(styles)
        guard let fields = try JSONSerialization.jsonObject(with: encoded) as? [[String: Any]] else {
            throw CocoaError(.fileWriteUnknown)
        }
        var rows: [Any] = zip(styles, fields).map { style, record in
            record.merging(extraFields[style.id] ?? [:]) { known, _ in known }
        }
        for (index, value) in unrecognized { rows.insert(value, at: min(index, rows.count)) }
        let data = try JSONSerialization.data(withJSONObject: rows, options: [.sortedKeys])
        guard try read(file) == snapshot else { throw CocoaError(.fileWriteFileExists) }
        try data.write(to: file, options: .atomic)
        snapshot = data
    }
}
