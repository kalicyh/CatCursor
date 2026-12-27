import AppKit

enum FramingCheck {
    static func run() -> Bool {
        var failures = 0
        for s in Style.builtins {
            guard let image = Still.thumbnail(s), image.width == 144, image.height == 144,
                  let ctx = CGContext(data: nil, width: 144, height: 144, bitsPerComponent: 8, bytesPerRow: 144 * 4,
                                      space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue),
                  let pixels = ctx.data?.assumingMemoryBound(to: UInt8.self) else {
                print("FAIL \(s.id) thumbnail"); failures += 1; continue
            }
            ctx.draw(image, in: CGRect(x: 0, y: 0, width: 144, height: 144))
            var left = 144, top = 144, right = -1, bottom = -1
            for y in 0..<144 {
                for x in 0..<144 where pixels[(y * 144 + x) * 4 + 3] > 12 {
                    left = min(left, x); right = max(right, x)
                    top = min(top, y); bottom = max(bottom, y)
                }
            }
            let side = max(right - left, bottom - top) + 1
            let offset = max(abs(left + right - 143), abs(top + bottom - 143))
            let good = left > 0 && top > 0 && right < 143 && bottom < 143
                && side >= (s.animal == .picture ? 36 : 90) && side <= 136 && offset <= 24
            if !good { failures += 1 }
            print(good ? "PASS" : "FAIL", s.id, "bounds", left, top, right, bottom)
        }
        print("Gallery thumbnails: \(Style.builtins.count), failures: \(failures)")
        return failures == 0
    }
}
