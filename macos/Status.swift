import AppKit
import SwiftUI
import QuartzCore

// The web player is the only clock and audio graph. The status item mirrors
// messages as they arrive; it never creates its own timer or music session.
final class Playback: ObservableObject {
    @Published var title = "Sona"
    @Published var ready = false
    @Published var playing = false
    @Published var muted = false
    @Published var volume = 100
    @Published var locked = false
    @Published var editing = false
    @Published var compact = false
    @Published var full = false
    @Published var completed = false
    @Published var pinned = false
    @Published var progress = 0.0
    @Published var remaining: Int?
    @Published var fault = false
    var command: (String) -> Void = { _ in }
    var clock: String {
        guard let n = remaining else { return "" }
        return n >= 3600 ? String(format: "%d:%02d:%02d", n/3600, n/60%60, n%60) :
            String(format: "%d:%02d", n/60, n%60)
    }
    var shortTitle: String {
        let prefix = "Тоны Сольфеджио · "
        if title.hasPrefix(prefix) { return "Сольфеджио · " + title.dropFirst(prefix.count) }
        return title
    }
    var shortStatus: String {
        if ready && !completed && muted { return playing ? "Без звука" : "Пауза · Без звука" }
        return status
    }
    var status: String {
        if !ready { return fault ? "Плеер недоступен" : "Загрузка…" }
        if completed { return "Сеанс завершён" }
        return (playing ? "Играет" : "На паузе") + (muted ? "  ·  Без звука" : "")
    }
    func reset() {
        ready = false
        title = "Sona"
        playing = false
        muted = false
        volume = 100
        locked = false
        editing = false
        completed = false
        remaining = nil
        progress = 0
        fault = false
    }
    func accept(_ value: String) {
        switch value {
        case "muted","audible": muted = value == "muted"
        case "playing","paused": playing = value == "playing"
        case "locked","modes": locked = value == "locked"
        case "dialog","clear": editing = value == "dialog"
        case "clock:none","clock:done":
            remaining = nil
            completed = value == "clock:done"
            progress = 0
        default:
            if value.hasPrefix("volume:"), let n = Int(value.dropFirst(7)), (0...100).contains(n) {
                if volume != n { volume = n }
            } else if value.hasPrefix("track:") {
                let name = value.dropFirst(6)
                guard !name.isEmpty, name.utf16.count <= 43,
                      name.rangeOfCharacter(from: .controlCharacters) == nil else { return }
                title = String(name)
            } else if value.hasPrefix("clock:") {
                let parts = value.split(separator: ":", omittingEmptySubsequences: false)
                guard parts.count == 3, let n = Int(parts[1]), (0...86400).contains(n),
                      let p = Int(parts[2]), (0...1000).contains(p) else { return }
                if remaining != n { remaining = n }
                if completed { completed = false }
                let ratio = Double(p)/1000
                if progress != ratio { progress = ratio }
            }
        }
    }
}

// Both halves follow the same path as the player, including when a
// second tap reverses the animation. The outer button never changes size.
private struct PlaybackMark: Shape {
    var phase: CGFloat
    var animatableData: CGFloat {
        get { phase }
        set { phase = newValue }
    }
    func path(in rect: CGRect) -> Path {
        func point(_ x: CGFloat, _ y: CGFloat, _ u: CGFloat, _ v: CGFloat) -> CGPoint {
            CGPoint(x: rect.minX + (x+(u-x)*phase)*rect.width,
                    y: rect.minY + (y+(v-y)*phase)*rect.height)
        }
        var path = Path()
        path.move(to: point(0.19,0.05,0.14,0.09))
        path.addLine(to: point(0.58,0.26,0.39,0.09))
        path.addLine(to: point(0.58,0.74,0.39,0.91))
        path.addLine(to: point(0.19,0.95,0.14,0.91))
        path.closeSubpath()
        path.move(to: point(0.54,0.24,0.61,0.09))
        path.addLine(to: point(0.99,0.49,0.86,0.09))
        path.addLine(to: point(0.99,0.51,0.86,0.91))
        path.addLine(to: point(0.54,0.76,0.61,0.91))
        path.closeSubpath()
        return path
    }
}

private struct Tactile: ButtonStyle {
    @Environment(\.isEnabled) var enabled
    @Environment(\.accessibilityReduceMotion) var reduced
    @State private var over = false
    var primary = false
    func makeBody(configuration: Configuration) -> some View {
        let hot = over && enabled
        let pressed = configuration.isPressed && enabled
        let ink = primary ? (pressed ? 0.84 : hot ? 0.96 : 1.0) : (pressed ? 0.17 : hot ? 0.11 : 0)
        return configuration.label
            .foregroundStyle(primary ? Color.black : .white.opacity(hot ? 1 : 0.86))
            .background(Capsule().fill(Color.white.opacity(ink)))
            .scaleEffect(reduced ? 1 : pressed ? 0.95 : primary && hot ? 1.025 : 1)
            .opacity(enabled ? 1 : 0.36)
            .animation(reduced ? nil : .easeOut(duration: hot ? 0.14 : 0.19), value: over)
            .animation(reduced ? nil : .easeOut(duration: pressed ? 0.08 : 0.17), value: pressed)
            .contentShape(Rectangle())
            .onHover { over = $0 }
    }
}

// Animate a tick only in the tiny fill, never the continuously changing
// clock or the panel layout. Resetting a session must reset the bar at once.
private struct TimeLine: View {
    @Environment(\.accessibilityReduceMotion) var reduced
    let value: Double
    @State private var shown: Double?
    var body: some View {
        GeometryReader { proxy in
            Capsule().fill(.white.opacity(0.22)).overlay(alignment: .leading) {
                Capsule().fill(.white.opacity(0.9))
                    .frame(width: proxy.size.width * (shown ?? value))
            }
        }.frame(height: 2)
        .onAppear { shown = value }
        .onChange(of: value) { next in
            let diff = next - (shown ?? next)
            withAnimation(!reduced && diff > 0 && diff < 0.04 ? .easeOut(duration: 0.32) : nil) { shown = next }
        }
        .accessibilityHidden(true)
    }
}

private struct MoveTarget: NSViewRepresentable {
    final class Grip: NSView {
        var open: (() -> Void)?
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override func mouseDown(with event: NSEvent) {
            if event.clickCount == 2 { open?() }
            else { window?.performDrag(with: event) }
        }
        override func resetCursorRects() { addCursorRect(bounds, cursor: .openHand) }
    }
    let open: () -> Void
    func makeNSView(context: Context) -> Grip { Grip(frame:.zero) }
    func updateNSView(_ view: Grip, context: Context) { view.open = open }
}

// AppKit owns hit testing, tracking, keyboard adjustments and VoiceOver.
// Only the track and knob change, including on different macOS releases.
private final class VolumeTrack: NSSliderCell {
    override func drawBar(inside rect: NSRect, flipped: Bool) {
        let knob = knobRect(flipped: flipped)
        let highContrast = NSWorkspace.shared.accessibilityDisplayShouldIncreaseContrast
        let thickness: CGFloat = highContrast ? 4 : 2
        let track = NSRect(x:rect.minX, y:knob.midY-thickness/2, width:rect.width, height:thickness)
        let amount = min(track.width,max(0,knob.midX-track.minX))
        let rightToLeft = controlView?.userInterfaceLayoutDirection == .rightToLeft
        let active = NSRect(x:rightToLeft ? track.minX+amount : track.minX, y:track.minY,
                            width:rightToLeft ? track.width-amount : amount,height:thickness)
        NSColor(white:highContrast ? 0.39 : 0.26,alpha:1).setFill()
        NSBezierPath(roundedRect:track,xRadius:2,yRadius:2).fill()
        NSColor.white.withAlphaComponent(isEnabled ? 0.9 : 0.3).setFill()
        NSBezierPath(roundedRect:active,xRadius:2,yRadius:2).fill()
    }
    override func drawKnob(_ rect: NSRect) {
        let slider = controlView as? PanelLevel
        let radius: CGFloat = 5 + (isEnabled ? (slider?.emphasis ?? 0) : 0)
        let circle = NSRect(x:rect.midX-radius,y:rect.midY-radius,width:radius*2,height:radius*2)
        NSColor.white.withAlphaComponent(isEnabled ? 1 : 0.4).setFill()
        NSBezierPath(ovalIn:circle).fill()
    }
}

final class PanelLevel: NSSlider {
    var change: ((Int) -> Void)?
    private(set) var dragging = false
    private var hover = false
    @objc dynamic var emphasis: CGFloat = 0 {
        didSet { needsDisplay = true }
    }
    override class func defaultAnimation(forKey key: NSAnimatablePropertyKey) -> Any? {
        if key == #keyPath(PanelLevel.emphasis) { return CABasicAnimation() }
        return super.defaultAnimation(forKey: key)
    }
    private func updateKnob() {
        let next: CGFloat = dragging ? 2 : hover ? 1 : 0
        guard Identity.motion, window?.isVisible == true else { emphasis = next; return }
        NSAnimationContext.runAnimationGroup { group in
            group.duration = dragging ? 0.08 : 0.15
            group.timingFunction = CAMediaTimingFunction(name: .easeOut)
            animator().emphasis = next
        }
    }
    private var region: NSTrackingArea?
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let region { removeTrackingArea(region) }
        let area = NSTrackingArea(rect:.zero, options:[.activeAlways,.inVisibleRect,.mouseEnteredAndExited], owner:self, userInfo:nil)
        addTrackingArea(area)
        region = area
    }
    override func mouseEntered(with event: NSEvent) { hover = true; updateKnob() }
    override func mouseExited(with event: NSEvent) { hover = false; updateKnob() }
    override func mouseDown(with event: NSEvent) {
        dragging = true
        updateKnob()
        defer { dragging = false; updateKnob() }
        super.mouseDown(with:event)
    }
    @objc func applyLevel() {
        let percent = Int(doubleValue.rounded())
        setAccessibilityValueDescription("\(percent)%")
        change?(percent)
    }
}

private struct VolumeStrip: NSViewRepresentable {
    @ObservedObject var model: Playback
    @Environment(\.isEnabled) var enabled
    func makeNSView(context: Context) -> PanelLevel {
        let slider = PanelLevel(frame:.zero)
        slider.cell = VolumeTrack()
        slider.controlSize = .small
        slider.minValue = 0
        slider.maxValue = 100
        slider.altIncrementValue = 5
        slider.isContinuous = true
        slider.setAccessibilityLabel("Громкость")
        slider.setContentHuggingPriority(.defaultLow, for:.horizontal)
        slider.setContentCompressionResistancePriority(.defaultLow, for:.horizontal)
        slider.target = slider
        slider.action = #selector(PanelLevel.applyLevel)
        return slider
    }
    func updateNSView(_ slider: PanelLevel, context: Context) {
        slider.isEnabled = enabled
        slider.change = { [weak model] percent in model?.command("volume:"+String(percent)) }
        if !slider.dragging {
            slider.integerValue = model.volume
            slider.setAccessibilityValueDescription("\(model.volume)%")
        }
    }
}

// The rendered speaker is the only wheel target. The marker never handles
// clicks, changes focus or installs a monitor outside the panel.
private struct SpeakerRegion: NSViewRepresentable {
    final class Marker: NSView {
        override func hitTest(_ point: NSPoint) -> NSView? { nil }
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            (window as? QuickPanel)?.speaker = self
        }
    }
    func makeNSView(context: Context) -> Marker { Marker(frame:.zero) }
    func updateNSView(_ view: Marker, context: Context) {}
}

struct IslandView: View {
    @ObservedObject var model: Playback
    @Environment(\.accessibilityReduceMotion) var reduced
    @State private var overSpeaker = false
    let isWidget: Bool
    private func key(_ icon: String, _ description: String, _ action: String, primary: Bool = false, disabled: Bool = false) -> some View {
        Button(action: { model.command(action) }) {
            Group {
                if primary && !model.completed {
                    PlaybackMark(phase: model.playing ? 1 : 0).fill(Color.black)
                        .frame(width: 19, height: 19)
                        .animation(reduced ? nil : .timingCurve(0.22,0.72,0.28,1,duration:0.26), value: model.playing)
                } else {
                    Image(systemName: icon)
                        .font(.system(size: primary ? 19 : 16, weight: .regular))
                        .contentTransition(.opacity)
                        .animation(reduced ? nil : .easeOut(duration:0.14), value: icon)
                }
            }
            .frame(width: primary ? 50 : 40, height: primary ? 50 : 40)
        }
        .buttonStyle(Tactile(primary: primary))
        .accessibilityLabel(Text(description))
        .disabled(disabled)
    }
    private func link(_ title: String, _ icon: String, _ action: String, disabled: Bool = false) -> some View {
        Button(action: { model.command(action) }) {
            HStack(spacing: 9) {
                Image(systemName: icon)
                Text(title)
            }.font(.system(size: 13, weight: .medium))
                .frame(maxWidth: .infinity, minHeight: 36)
        }
        .buttonStyle(Tactile())
        .disabled(disabled)
    }
    @ViewBuilder var body: some View {
        if isWidget {
            HStack(spacing: 3) {
                key(model.playing ? "pause.fill" : model.completed ? "arrow.clockwise" : "play.fill",
                    model.playing ? "Пауза" : model.completed ? "Повторить" : "Слушать","play",primary:true,disabled:!model.ready)
                VStack(alignment:.leading,spacing:3) {
                    Text(model.shortTitle).font(.system(size:14,weight:.medium)).lineLimit(1).minimumScaleFactor(0.84)
                    Text((model.clock.isEmpty ? "" : model.clock + "   ·   ") +
                         (overSpeaker && model.ready ? "Громкость \(model.volume)%" : model.shortStatus))
                        .font(.system(size:12)).monospacedDigit().lineLimit(1).minimumScaleFactor(0.86)
                        .foregroundStyle(.white.opacity(0.72))
                        .contentTransition(.opacity)
                        .animation(reduced ? nil : .easeOut(duration: 0.14), value: overSpeaker)
                    if model.remaining != nil {
                        TimeLine(value: model.progress).padding(.top, 3)
                    }
                }.frame(maxWidth:.infinity,alignment:.leading)
                    .padding(.leading,8).padding(.trailing,4).overlay(MoveTarget { model.command("open") })
                    .accessibilityElement(children: .combine)
                    .accessibilityAction(named: Text("Открыть Sona")) { model.command("open") }
                key(model.muted ? "speaker.slash" : "speaker.wave.2",model.muted ? "Включить звук" : "Выключить звук","mute",disabled:!model.ready)
                    .overlay(SpeakerRegion().allowsHitTesting(false).accessibilityHidden(true))
                    .onHover { overSpeaker = $0 }
                    .accessibilityValue(Text("\(model.volume)%"))
                key("pin.fill","Открепить виджет","hold")
            }.padding(.horizontal,10).frame(width:332,height:70)
                .foregroundStyle(.white).background(Color.black)
                .clipShape(RoundedRectangle(cornerRadius:24,style:.continuous))
                .overlay(RoundedRectangle(cornerRadius:24,style:.continuous).strokeBorder(.white.opacity(0.21)))
                .preferredColorScheme(.dark)
        } else { expanded }
    }
    private var expanded: some View {
        VStack(spacing: 0) {
            HStack(spacing: 1) {
                Image(nsImage: Identity.mark()).accessibilityHidden(true)
                Text("SONA").font(.system(size: 10, weight: .semibold)).tracking(4).padding(.leading, 5)
                Spacer()
                key(model.pinned ? "pin.fill" : "pin",model.pinned ? "Открепить виджет" : "Закрепить виджет поверх окон","hold")
                key("power","Выйти из Sona","quit")
            }.padding(.leading, 18).padding(.trailing, 10).frame(height: 44)
            VStack(alignment: .leading, spacing: 5) {
                Text(model.title).font(.system(size: 20, weight: .medium)).lineLimit(1).minimumScaleFactor(0.8)
                HStack(spacing: 5) {
                    Text(model.status).foregroundStyle(.white.opacity(0.68))
                    Spacer()
                    if model.remaining != nil { Text(model.clock).monospacedDigit() }
                }.font(.system(size: 13))
                Color.clear.frame(height: 2).overlay {
                    if model.remaining != nil { TimeLine(value: model.progress) }
                }.padding(.top, 3)
            }.padding(.horizontal, 22).frame(height: 67)
            HStack(spacing: 0) {
                key("backward.end","Предыдущий режим","previousMode",disabled: model.editing || model.locked)
                Spacer()
                key(model.playing ? "pause.fill" : model.completed ? "arrow.clockwise" : "play.fill",
                    model.playing ? "Пауза" : model.completed ? "Повторить" : "Слушать","play",primary: true)
                Spacer()
                key("forward.end","Следующий режим","followingMode",disabled: model.editing || model.locked)
            }.padding(.horizontal, 70).frame(height: 68).disabled(!model.ready)
            HStack(spacing: 7) {
                key(model.muted ? "speaker.slash" : "speaker.wave.2",
                    model.muted ? "Включить звук" : "Выключить звук","mute")
                VolumeStrip(model:model)
                key("clock",model.clock.isEmpty ? "Таймер" : "Осталось "+model.clock,"details",disabled: model.editing)
            }.padding(.horizontal, 12).frame(height: 44).disabled(!model.ready)
            Rectangle().fill(.white.opacity(0.18)).frame(height:1).padding(.horizontal, 22)
            HStack(spacing: 2) {
                link(model.compact ? "Развернуть" : "Мини-плеер","pip","mini",disabled: !model.ready || model.full || model.editing)
                Rectangle().fill(.white.opacity(0.13)).frame(width: 1, height: 18)
                link("Открыть","arrow.up.right","open")
            }.padding(.horizontal, 11).frame(height: 51)
        }
        .frame(width: 326, height: 286)
        .foregroundStyle(.white)
        .background(Color.black)
        .clipShape(RoundedRectangle(cornerRadius: 25, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 25, style: .continuous).strokeBorder(.white.opacity(0.21)))
        .preferredColorScheme(.dark)
    }
}

// Custom SwiftUI buttons should respond to a single click on an inactive
// panel as well, including pre-macOS 15 hosting views.
private final class PanelContent: NSHostingView<IslandView> {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

final class QuickPanel: NSPanel {
    override var canBecomeKey: Bool { !isWidget }
    override var canBecomeMain: Bool { false }
    var outside: Any?
    var inside: Any?
    let model: Playback
    let size: NSSize
    private let isWidget: Bool
    private let positionKey = "widget.frame"
    fileprivate weak var speaker: NSView?
    private var scrollRemainder: CGFloat = 0

    // One notch matches the Windows slider. Accumulate tiny trackpad
    // movements and discard momentum, so lifting a finger stops the change.
    @discardableResult
    func adjustVolume(at point: NSPoint, by delta: CGFloat, precise: Bool) -> Bool {
        guard isWidget, model.ready, let speaker,
              speaker.bounds.contains(speaker.convert(point,from:nil)) else {
            scrollRemainder = 0
            return false
        }
        let step: Int
        if precise {
            scrollRemainder += delta
            let whole = (scrollRemainder / 5).rounded(.towardZero)
            scrollRemainder -= whole * 5
            step = Int(max(-4,min(4,whole)))
        } else {
            scrollRemainder = 0
            step = delta == 0 ? 0 : delta > 0 ? 4 : -4
        }
        if step != 0 { model.command("volumeBy:"+String(step)) }
        return true
    }
    override func sendEvent(_ event: NSEvent) {
        if isWidget, event.type == .scrollWheel {
            if event.phase.contains(.began) { scrollRemainder = 0 }
            let dy = event.scrollingDeltaY
            if event.momentumPhase.isEmpty, abs(dy) > abs(event.scrollingDeltaX),
               event.modifierFlags.intersection([.command,.option,.shift,.control]).isEmpty,
               adjustVolume(at:event.locationInWindow, by:dy, precise:event.hasPreciseScrollingDeltas) { return }
        }
        super.sendEvent(event)
    }

    init(model: Playback, isWidget: Bool = false) {
        self.model = model
        self.isWidget = isWidget
        let dimensions = isWidget ? NSSize(width:332,height:70) : NSSize(width:326,height:286)
        size = dimensions
        super.init(contentRect: .init(origin: .zero, size: dimensions),
                   styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isFloatingPanel = true
        isReleasedWhenClosed = false
        hidesOnDeactivate = false
        level = .floating
        isOpaque = false
        hasShadow = true
        backgroundColor = .clear
        isMovableByWindowBackground = true
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        becomesKeyOnlyIfNeeded = isWidget
        let host = PanelContent(rootView: IslandView(model: model, isWidget: isWidget))
        host.sizingOptions = []
        host.frame = NSRect(origin: .zero, size: size)
        host.wantsLayer = true
        contentView = host
        title = isWidget ? "Виджет Sona" : "Управление Sona"
        setAccessibilityLabel(title)
        NotificationCenter.default.addObserver(self, selector: #selector(reposition),
            name: NSApplication.didChangeScreenParametersNotification, object: nil)
    }
    // A saved point can belong to an unplugged display or be covered by the
    // Dock after a resolution change. Use AppKit's current usable rectangle.
    private func widgetFrame(at origin: NSPoint) -> NSRect {
        let rect = NSRect(origin: origin, size: size)
        let center = NSPoint(x:rect.midX, y:rect.midY)
        guard let display = NSScreen.screens.first(where: { $0.frame.contains(center) }) ??
                screen ?? NSScreen.main else { return rect }
        let area = display.visibleFrame.insetBy(dx: 5, dy: 5)
        return NSRect(x:max(area.minX, min(area.maxX-size.width, rect.minX)),
                      y:max(area.minY, min(area.maxY-size.height, rect.minY)),
                      width:size.width, height:size.height)
    }
    @objc private func reposition(_ notification: Notification) {
        guard isVisible else { return }
        if isWidget { setFrame(widgetFrame(at: frame.origin), display:true) }
        else { dismiss() }
    }
    func show(from item: NSStatusBarButton) {
        guard let anchor = item.window, let screen = anchor.screen ?? NSScreen.main else { return }
        let target = anchor.convertToScreen(item.convert(item.bounds, to: nil))
        let safe = screen.visibleFrame.insetBy(dx: 7, dy: 7)
        let x = min(max(target.midX-size.width/2,safe.minX),safe.maxX-size.width)
        let y = min(target.minY-6,safe.maxY)-size.height
        setFrame(NSRect(origin:NSPoint(x:x,y:max(y,safe.minY)),size:size),display:true)
        reveal(from: target.midX - x)
        watch(anchor)
    }
    // Keep the real window and its hit targets still. A second click during
    // dismissal reverses the visible pose instead of replaying the entrance.
    private var closing: UUID?
    private var folded = CATransform3DIdentity
    var presented: Bool { isVisible && closing == nil }

    private func animate(_ layer: CALayer, from start: CATransform3D, opacity: Float, entering: Bool) {
        let scale = CABasicAnimation(keyPath: "transform")
        scale.fromValue = NSValue(caTransform3D: start)
        scale.toValue = NSValue(caTransform3D: entering ? CATransform3DIdentity : folded)
        scale.duration = entering ? (isWidget ? 0.2 : 0.26) : 0.14
        scale.timingFunction = entering ? CAMediaTimingFunction(controlPoints: 0.18,0.8,0.24,1) :
            CAMediaTimingFunction(controlPoints: 0.32,0,0.75,0.54)
        let fade = CABasicAnimation(keyPath: "opacity")
        fade.fromValue = opacity
        fade.toValue = entering ? 1 : 0
        fade.duration = entering ? (isWidget ? 0.14 : 0.17) : 0.14
        fade.timingFunction = CAMediaTimingFunction(name: .easeOut)
        if !entering {
            // Stay invisible until AppKit has taken the window off screen.
            for animation in [fade, scale] {
                animation.isRemovedOnCompletion = false
                animation.fillMode = .forwards
            }
        }
        layer.add(scale, forKey: "expand")
        layer.add(fade, forKey: "fade")
    }

    private func reveal(from x: CGFloat? = nil) {
        let reversing = closing != nil
        closing = nil
        ignoresMouseEvents = false
        if Identity.motion, !isVisible || reversing, let host = contentView, let layer = host.layer {
            let pose = reversing ? layer.presentation() : nil
            let inset: CGFloat = isWidget ? 0.025 : 0.055
            let pivot = CGPoint(x: x ?? size.width/2, y: isWidget ? size.height/2 :
                                (host.isFlipped ? 0 : size.height))
            folded = CATransform3DMakeScale(1-inset,1-inset,1)
            folded.m41 = inset * (pivot.x - layer.anchorPoint.x * size.width)
            folded.m42 = inset * (pivot.y - layer.anchorPoint.y * size.height)
            animate(layer, from: pose?.transform ?? folded, opacity: pose?.opacity ?? 0, entering: true)
        } else if reversing {
            clearMotion()
        }
        orderFrontRegardless()
    }

    // Outside clicks, Escape and a second status click can fade the menu.
    // Actions that open another surface hand it the space immediately.
    func foldMenu() {
        guard presented, !isWidget else { return }
        guard Identity.motion, let layer = contentView?.layer else { dismiss(); return }
        stopWatching()
        ignoresMouseEvents = true
        let id = UUID()
        closing = id
        let pose = layer.presentation() ?? layer
        CATransaction.begin()
        CATransaction.setCompletionBlock { [weak self] in
            guard let self, self.closing == id else { return }
            self.dismiss()
        }
        animate(layer, from: pose.transform, opacity: pose.opacity, entering: false)
        CATransaction.commit()
    }

    private func watch(_ anchor: NSWindow) {
        stopWatching()
        let clicks: NSEvent.EventTypeMask = [.leftMouseDown,.rightMouseDown,.otherMouseDown]
        // Clicks only, never keys typed in other applications.
        outside = NSEvent.addGlobalMonitorForEvents(matching: clicks) { [weak self] _ in self?.foldMenu() }
        inside = NSEvent.addLocalMonitorForEvents(matching: clicks) { [weak self, weak anchor] event in
            if let panel = self, event.window !== panel, event.window !== anchor { panel.foldMenu() }
            return event
        }
    }
    func showWidget(from source: NSRect) {
        var point = NSPoint(x:source.midX-size.width/2, y:source.maxY-size.height)
        if let text = UserDefaults.standard.string(forKey:positionKey) {
            let saved = NSRectFromString(text)
            if saved.size == size, saved.origin.x.isFinite, saved.origin.y.isFinite {
                point = saved.origin
            }
        }
        setFrame(widgetFrame(at: point),display:true)
        reveal()
    }
    func dismiss() {
        if isWidget && isVisible {
            UserDefaults.standard.set(NSStringFromRect(frame), forKey:positionKey)
        }
        closing = nil
        stopWatching()
        orderOut(nil)
        ignoresMouseEvents = false
        clearMotion()
    }
    private func clearMotion() {
        contentView?.layer?.removeAnimation(forKey: "expand")
        contentView?.layer?.removeAnimation(forKey: "fade")
    }
    private func stopWatching() {
        if let token = inside { NSEvent.removeMonitor(token); inside = nil }
        if let token = outside { NSEvent.removeMonitor(token); outside = nil }
    }
    override func cancelOperation(_ sender: Any?) {
        if !isWidget { foldMenu() }
    }
}
