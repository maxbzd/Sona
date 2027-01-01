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

// Native NSButton tracking, key focus and accessibility, with an outline for
// an optional restart and a filled action only on a real load error.
final class LaunchAction: NSButton {
    var primary = false
    private var region: NSTrackingArea?
    @objc dynamic var emphasis: CGFloat = 0 { didSet { needsDisplay = true } }
    override class func defaultAnimation(forKey key: NSAnimatablePropertyKey) -> Any? {
        if key == #keyPath(LaunchAction.emphasis) { return CABasicAnimation() }
        return super.defaultAnimation(forKey: key)
    }
    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let region { removeTrackingArea(region) }
        let area = NSTrackingArea(rect:.zero, options:[.activeInActiveApp,.inVisibleRect,.mouseEnteredAndExited], owner:self, userInfo:nil)
        addTrackingArea(area)
        region = area
    }
    override func mouseEntered(with event: NSEvent) { tint(1) }
    override func mouseExited(with event: NSEvent) { tint(0) }
    private func tint(_ target: CGFloat) {
        guard Identity.motion else { emphasis = target; return }
        NSAnimationContext.runAnimationGroup { c in
            c.duration = 0.15
            c.timingFunction = CAMediaTimingFunction(name:.easeOut)
            animator().emphasis = target
        }
    }
    private var pill: NSBezierPath {
        NSBezierPath(roundedRect:bounds.insetBy(dx:1,dy:1),xRadius:bounds.height/2,yRadius:bounds.height/2)
    }
    override func drawFocusRingMask() { pill.fill() }
    override func draw(_ dirtyRect: NSRect) {
        let pressed = cell?.isHighlighted == true
        let contrast = NSWorkspace.shared.accessibilityDisplayShouldIncreaseContrast
        let level: CGFloat = pressed ? 1 : emphasis * 0.55
        NSColor(white:primary ? 1 - level * 0.16 : level * 0.21, alpha:1).setFill()
        pill.fill()
        if !primary {
            NSColor(white:contrast ? 0.94 : 0.31 + level * 0.38, alpha:1).setStroke()
            pill.stroke()
        }
        let attr: [NSAttributedString.Key:Any] = [
            .foregroundColor:primary ? NSColor.black : NSColor.white,
            .font:NSFont.systemFont(ofSize:14,weight:.medium)
        ]
        let size = (title as NSString).size(withAttributes:attr)
        (title as NSString).draw(at:.init(x:bounds.midX-size.width/2,y:bounds.midY-size.height/2), withAttributes:attr)
    }
}

// Animated by Core Animation while WebKit parses the first document.
// No frame loop, no second player, and no animation when Reduce Motion is on.
final class Welcome: NSView {
    override var isFlipped: Bool { true }
    let symbol = CALayer()
    let title = NSTextField(labelWithString: "")
    let message = NSTextField(wrappingLabelWithString: "")
    let retry = LaunchAction(title: "Повторить", target: nil, action: nil)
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
        title.wantsLayer = true
        addSubview(title)
        if let text = error { present(text, action:true, failure:true) }
    }
    required init?(coder: NSCoder) { fatalError("No archive") }
    @objc private func reload() { again?() }

    func waiting(restart: Bool) {
        guard retry.superview == nil, restart || message.superview == nil else { return }
        present(restart ? "Запуск идёт дольше обычного" : "Загружаем плеер", action:restart, failure:false)
    }
    private func present(_ text: String, action: Bool, failure: Bool) {
        let animate = !failure && Identity.motion && window?.isVisible == true
        let previousMark = symbol.position
        let previousTitle = title.layer?.position
        message.stringValue = text
        if message.superview == nil {
            message.wantsLayer = true
            message.textColor = NSColor(white:0.76,alpha:1)
            message.alignment = .center
            message.font = .systemFont(ofSize:14)
            addSubview(message)
        }
        if action {
            retry.title = failure ? "Повторить" : "Повторить запуск"
            retry.primary = failure
            retry.isBordered = false
            retry.wantsLayer = true
            retry.target = self
            retry.action = #selector(reload)
            if failure { retry.keyEquivalent = "\r" }
            addSubview(retry)
        }
        needsLayout = true
        layoutSubtreeIfNeeded()
        guard animate else { return }
        // Both layers share one curve. The action itself is a fixed hit
        // target, even if the window is resized during the reveal.
        let lift = CABasicAnimation(keyPath:"position")
        lift.duration = 0.27
        lift.timingFunction = CAMediaTimingFunction(name:.easeInEaseOut)
        lift.fromValue = previousMark
        lift.toValue = symbol.position
        symbol.add(lift,forKey:"lift")
        if let position = previousTitle, let ink = title.layer {
            lift.fromValue = position
            lift.toValue = ink.position
            ink.add(lift,forKey:"lift")
        }
        let fade = CABasicAnimation(keyPath:"opacity")
        fade.fromValue = 0
        fade.toValue = 1
        fade.duration = 0.29
        fade.timingFunction = CAMediaTimingFunction(name:.easeIn)
        message.layer?.add(fade,forKey:"appear")
        if action { retry.layer?.add(fade,forKey:"appear") }
    }
    override func layout() {
        super.layout()
        let hint = message.superview != nil
        let action = retry.superview != nil
        let width = max(1,min(365,bounds.width-36))
        let size = NSRect(x:0,y:0,width:width,height:200)
        let height = hint ? ceil(message.cell?.cellSize(forBounds:size).height ?? 20) : 0
        let lower = action ? max(86,36+height+18) + 44 : hint ? 36+height : 23
        let center = NSPoint(x:bounds.midX,y:bounds.midY-(lower-23)/2)
        CATransaction.begin()
        CATransaction.setDisableActions(true)
        symbol.position = NSPoint(x:center.x-51,y:center.y)
        CATransaction.commit()
        title.setFrameOrigin(NSPoint(x:center.x-15,y:center.y-title.frame.height/2))
        if hint { message.frame = NSRect(x:center.x-width/2,y:center.y+36,width:width,height:height) }
        if action { retry.frame = NSRect(x:center.x-90,y:center.y+lower-44,width:180,height:44) }
    }
}
