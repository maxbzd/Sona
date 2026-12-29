import AppKit
import QuartzCore

// The same three Béziers as the player, in a 64 × 64 artboard.
enum Identity {
    static let main: CGPath = {
        let p = CGMutablePath()
        p.move(to: .init(x: 48, y: 14))
        p.addCurve(to: .init(x: 22, y: 32), control1: .init(x: 27, y: 5), control2: .init(x: 9, y: 24))
        p.addCurve(to: .init(x: 45, y: 33), control1: .init(x: 29, y: 36), control2: .init(x: 39, y: 28))
        p.addCurve(to: .init(x: 16, y: 50), control1: .init(x: 56, y: 42), control2: .init(x: 36, y: 60))
        return p
    }()
    static let lower: CGPath = {
        let p = CGMutablePath()
        p.move(to: .init(x: 12, y: 39))
        p.addCurve(to: .init(x: 42, y: 40), control1: .init(x: 24, y: 50), control2: .init(x: 34, y: 33))
        return p
    }()
    static let upper: CGPath = {
        let p = CGMutablePath()
        p.move(to: .init(x: 22, y: 24))
        p.addCurve(to: .init(x: 52, y: 25), control1: .init(x: 30, y: 31), control2: .init(x: 40, y: 14))
        return p
    }()
    static var motion: Bool { !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion }
    static func mark() -> NSImage {
        let image = NSImage(size: .init(width: 22, height: 22), flipped: true) { _ in
            guard let g = NSGraphicsContext.current?.cgContext else { return false }
            g.scaleBy(x: 22/64, y: 22/64)
            g.setLineCap(.round)
            g.setLineWidth(4.2)
            g.setStrokeColor(NSColor.black.cgColor)
            for path in [main, lower, upper] { g.addPath(path); g.strokePath() }
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "Sona"
        return image
    }
}

// Animated by Core Animation while WebKit parses the first document.
// No frame loop, no second player, and no animation when Reduce Motion is on.
final class Welcome: NSView {
    override var isFlipped: Bool { true }
    let symbol = CALayer()
    let title = NSTextField(labelWithString: "")
    let message = NSTextField(wrappingLabelWithString: "")
    let retry = NSButton(title: "Повторить", target: nil, action: nil)
    var again: (() -> Void)?
    init(frame: CGRect, error: String? = nil) {
        super.init(frame: frame)
        autoresizingMask = [.width, .height]
        wantsLayer = true
        layer?.backgroundColor = NSColor.black.cgColor
        symbol.bounds = .init(x: 0, y: 0, width: 64, height: 64)
        symbol.setAffineTransform(CGAffineTransform(scaleX: 0.72, y: 0.72))
        layer?.addSublayer(symbol)
        for (i, path) in [Identity.main, Identity.lower, Identity.upper].enumerated() {
            let stroke = CAShapeLayer()
            stroke.frame = symbol.bounds
            stroke.path = path
            stroke.fillColor = nil
            stroke.strokeColor = NSColor(white: i == 0 ? 1 : 0.72, alpha: 1).cgColor
            stroke.lineWidth = 3.4
            stroke.lineCap = .round
            symbol.addSublayer(stroke)
            if Identity.motion && error == nil {
                let draw = CABasicAnimation(keyPath: "strokeEnd")
                draw.fromValue = 0
                draw.toValue = 1
                draw.duration = 0.68
                draw.timingFunction = CAMediaTimingFunction(controlPoints: 0.3, 0, 0.18, 1)
                stroke.add(draw, forKey: "draw")
            }
        }
        title.attributedStringValue = NSAttributedString(string: "SONA", attributes: [
            .foregroundColor: NSColor.white, .font: NSFont.systemFont(ofSize: 17, weight: .semibold), .kern: 7.5
        ])
        title.sizeToFit()
        addSubview(title)
        if let text = error {
            message.stringValue = text
            message.textColor = NSColor(white: 0.76, alpha: 1)
            message.alignment = .center
            message.font = .systemFont(ofSize: 14)
            addSubview(message)
            retry.bezelStyle = .rounded
            retry.controlSize = .large
            retry.target = self
            retry.action = #selector(reload)
            retry.keyEquivalent = "\r"
            addSubview(retry)
        }
    }
    required init?(coder: NSCoder) { fatalError("No archive") }
    @objc private func reload() { again?() }
    override func layout() {
        super.layout()
        let center = NSPoint(x: bounds.midX, y: bounds.midY - (retry.superview == nil ? 0 : 55))
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        symbol.position = NSPoint(x: center.x-51, y: center.y)
        CATransaction.commit()
        title.setFrameOrigin(NSPoint(x: center.x-15, y: center.y-title.frame.height/2))
        let width = min(365, bounds.width - 36)
        message.frame = NSRect(x: center.x-width/2, y: center.y+29, width: width, height: 60)
        retry.frame = NSRect(x: center.x-75, y: center.y+105, width: 150, height: 46)
    }
}
