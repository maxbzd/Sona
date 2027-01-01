#if SONA_SMOKE
import AppKit
import WebKit

extension Sona {
    enum Failure: Error { case test(String) }
    private func verify(_ condition: Bool,_ name: String) throws {
        if !condition { throw Failure.test(name) }
    }
    private func pauseFor(_ ms: UInt64) async throws { try await Task.sleep(nanoseconds: ms*1_000_000) }
    @MainActor private func until(_ stage: String, attempts: Int = 150, _ check: () -> Bool) async throws {
        for _ in 0..<attempts {
            if check() { return }
            try await pauseFor(120)
        }
        let url = view.url?.absoluteString ?? "(no document)"
        let state = try? await view.evaluateJavaScript("[location.href,typeof window.__sonaCommand,typeof window.sonaStage,window.__sonaDesktop].join('|')")
        throw Failure.test("\(stage) URL \(url) state \(String(describing: state)) \(lastFailure)")
    }
    @MainActor private func js(_ source: String) async throws {
        for _ in 0..<65 {
            if (try await view.evaluateJavaScript(source) as? Bool) == true { return }
            try await pauseFor(140)
        }
        throw Failure.test(source)
    }
    @MainActor private func png(_ target: NSView,_ name: String) throws {
        let bounds = target.bounds
        guard let rep = target.bitmapImageRepForCachingDisplay(in:bounds) else { throw Failure.test(name) }
        target.cacheDisplay(in:bounds,to:rep)
        try save(rep,name)
    }
    private func save(_ bitmap: NSBitmapImageRep,_ name:String) throws {
        guard let data = bitmap.representation(using:.png,properties:[:]) else { throw Failure.test(name) }
        try data.write(to:URL(fileURLWithPath:"visual/\(name).png"))
    }
    @MainActor private func snap(_ name:String) async throws {
        let img = try await view.takeSnapshot(configuration:nil)
        guard let tiff = img.tiffRepresentation, let rep = NSBitmapImageRep(data:tiff) else { throw Failure.test(name) }
        try save(rep,name)
    }
    @MainActor private func findLevel(_ root: NSView) -> PanelLevel? {
        if let slider = root as? PanelLevel { return slider }
        for child in root.subviews {
            if let found = findLevel(child) { return found }
        }
        return nil
    }
    // Route a real down/up pair only to this test process's pinned panel.
    // Exercise SwiftUI hit testing without moving the system pointer.
    @MainActor private func press(_ strip: QuickPanel, x: CGFloat) throws {
        let keyBefore = NSApp.keyWindow
        let start = ProcessInfo.processInfo.systemUptime
        func mouse(_ type: NSEvent.EventType, _ offset: TimeInterval) -> NSEvent? {
            NSEvent.mouseEvent(with:type, location:NSPoint(x:x, y:strip.frame.height / 2),
                modifierFlags:[], timestamp:start + offset, windowNumber:strip.windowNumber,
                context:nil, eventNumber:1, clickCount:1, pressure:offset == 0 ? 1 : 0)
        }
        guard let down = mouse(.leftMouseDown,0), let up = mouse(.leftMouseUp,0.04) else {
            throw Failure.test("widget mouse event")
        }
        try verify(!strip.canBecomeKey && !strip.isKeyWindow, "widget key policy")
        try verify(strip.contentView?.acceptsFirstMouse(for: down) == true,"widget first click")
        NSApp.postEvent(up, atStart:true)
        strip.sendEvent(down)
        try verify(NSApp.keyWindow === keyBefore && !strip.isKeyWindow,"widget took keyboard focus")
    }
    // Pause the handoff after both messages from a real WKWebView.
    // The watchdog must leave the page intact until an explicit restart.
    @MainActor private func slowLaunch(restart: Bool) async throws {
        holdHandoff = true
        begin()
        guard let cover = welcome, let page = view else { throw Failure.test("no loading view") }
        try await until("hold painted web view") { waitingForHandoff }
        let original = window.frame
        if restart {
            window.setContentSize(window.contentMinSize)
            offerRestart()
        } else {
            try await until("startup hint") { cover.message.superview === cover }
            try await pauseFor(400)
            try png(cover,"loading")
        }
        try await until("late reply", attempts:220) { cover.retry.superview === cover }
        try await pauseFor(450)
        try verify(welcome === cover && view === page && !model.ready && !model.fault, "late launch discarded")
        let box = cover.retry.frame
        try verify(cover.bounds.contains(box) && cover.bounds.maxY-box.maxY >= 35, "clipped retry")
        try verify(box.minY-cover.message.frame.maxY >= 15, "crowded retry")
        try png(cover,restart ? "waiting-small" : "waiting")
        // hitTest takes the receiver's superview coordinates. Welcome is
        // flipped, while the window content is in AppKit coordinates.
        guard let host = window.contentView else { throw Failure.test("no content") }
        let point = cover.convert(NSPoint(x:box.midX,y:box.midY),to:host.superview)
        try verify(host.hitTest(point) === cover.retry, "blocked retry button")
        if restart {
            holdHandoff = false
            cover.retry.performClick(nil)
            try verify(view !== page && page.superview == nil, "stale WKWebView retained")
            window.setFrame(original, display:true)
        } else {
            finishHeldLaunch()
        }
        try await until("slow launch completed") { model.ready && !model.playing && welcome == nil }
        try verify((view !== page) == restart, "unexpected WKWebView replacement")
        // A callback from the old layer must not replace a ready player.
        let current = view
        cover.again?()
        try verify(current === view && model.ready && !model.fault, "stale retry")
        try await js("!playing && !!window.sonaStage")
    }
    @MainActor func smoke() async {
        do {
            let start = ProcessInfo.processInfo.systemUptime
            try await until("startup"){ model.ready && welcome == nil }
            let milliseconds = Int(1000*(ProcessInfo.processInfo.systemUptime-start))
            try await js("!document.querySelector('#launch') && typeof selectMode==='function' && !playing")
            try await snap("main")
            try verify(localEntry,"The clean profile did not use the bundled player")
            try await js("!!document.querySelector('#saveSounds') && window.__sonaDesktop==='macos'")
            send("downloads")
            try await js("!!document.querySelector('dialog[open] .soundPack') && !document.querySelector('.getApp')")
            // Read only the manifest. No audio download is needed to check
            // that the bundled entry is controlled by the site's worker.
            try await js("!!navigator.serviceWorker.controller && !!document.querySelector('.soundBytes')?.textContent")
            _ = try await view.evaluateJavaScript("document.querySelector('#close').click();true")
            try await until("offline panel dismissed"){ !model.editing }
            _ = try await view.evaluateJavaScript("selectMode(33,false);resetClock(25,true);true")
            try await until("timer"){ model.remaining == 1500 && model.title.contains("528") }
            act("mini")
            try await js("document.documentElement.hasAttribute('data-mini') && document.querySelector('#miniCaption').innerText.includes('25:00')")
            try await pauseFor(420)
            try await snap("mini")
            try verify(window.level == .floating,"pin")
            act("pin")
            try await js("document.querySelector('#miniPin').getAttribute('aria-pressed')==='false'")
            act("details")
            try await js("!!document.querySelector('dialog[open] .timeInput')")
            try await until("modal"){ model.editing }
            act("mini")
            try verify(!model.compact,"modal lost")
            _ = try await view.evaluateJavaScript("document.querySelector('#close').click();true")
            try await until("dismiss"){ !model.editing }
            act("mute")
            try await until("mute"){ model.muted && model.volume == 0 }
            act("mute")
            try await until("unmute"){ !model.muted && model.volume > 0 }
            model.command("volume:36")
            try await until("panel volume"){ model.volume == 36 }
            try await js("level===0.36 && document.querySelector('#vol').value==='36'")
            _ = try await view.evaluateJavaScript("setVolume(0.62);true")
            try await until("volume return"){ model.volume == 62 }
            act("play")
            try await js("playing && !loading && unit?.current?.hz===528")
            try await until("clock"){model.playing && (model.remaining ?? 1500) < 1500}
            togglePanel()
            try await until("show quick panel"){panel.isVisible}
            try await pauseFor(400)
            guard let content = panel.contentView, let slider = findLevel(content) else { throw Failure.test("missing volume strip") }
            try verify(slider.isEnabled && slider.integerValue == 62 && slider.bounds.width > 140,"volume strip layout")
            try png(content,"quick")
            let stableFrame = panel.frame
            togglePanel()
            try verify(!panel.presented && panel.inside == nil && panel.outside == nil &&
                       (!panel.isVisible || panel.ignoresMouseEvents), "closing menu consumed a click")
            try await pauseFor(50)
            togglePanel()
            try await pauseFor(360)
            try verify(panel.presented && panel.inside != nil && panel.outside != nil &&
                       !panel.ignoresMouseEvents && panel.frame == stableFrame, "interrupted menu dismissal")
            panel.cancelOperation(nil)
            try await until("Escape and release monitors") {
                !panel.isVisible && panel.inside == nil && panel.outside == nil
            }
            togglePanel()
            try await until("menu reappeared"){ panel.presented && !panel.ignoresMouseEvents }
            for step in [0,100,43] {
                slider.doubleValue = Double(step)
                try verify(slider.sendAction(slider.action, to:slider.target),"slider action")
                try await until("live panel volume"){ model.volume == step && model.muted == (step == 0) }
            }
            _ = try await view.evaluateJavaScript("setVolume(0.62);true")
            try await until("external slider update"){ slider.integerValue == 62 }
            act("hold")
            guard let first = widget else { throw Failure.test("missing widget") }
            try verify(model.pinned && first.isVisible && !panel.isVisible, "widget")
            try await pauseFor(320)
            try verify(first.frame.size == NSSize(width:332,height:70) && model.shortTitle.contains("528"),"widget fit")
            if let content = first.contentView { try png(content,"widget") }
            let speaker = NSPoint(x:259,y:35)
            try verify(!first.adjustVolume(at:NSPoint(x:140,y:35),by:1,precise:false),"scroll outside speaker")
            try verify(first.adjustVolume(at:speaker,by:-1,precise:false),"speaker wheel target")
            try await until("widget wheel") { model.volume == 58 }
            for _ in 0..<4 { first.adjustVolume(at:speaker,by:3,precise:true) }
            try await until("widget trackpad fraction") { model.volume == 60 }
            first.adjustVolume(at:speaker,by:8,precise:true)
            try await until("widget trackpad restore") { model.volume == 62 }
            try press(first,x:35)
            try await until("widget pause click") { !model.playing }
            try press(first,x:35)
            try await until("widget resume click") { model.playing }
            try press(first,x:259)
            try await until("widget mute click") { model.muted && model.playing }
            try press(first,x:259)
            try await until("widget sound click") { !model.muted && model.playing }
            guard let screen = first.screen else { throw Failure.test("missing widget display") }
            let position = NSPoint(x:screen.visibleFrame.midX-155, y:screen.visibleFrame.midY)
            first.setFrameOrigin(position)
            let placed = first.frame
            togglePanel()
            try await until("independent volume panel") { panel.isVisible && first.isVisible && slider.isEnabled }
            try verify(panel.frame.size == NSSize(width:326,height:286) && panel.inside != nil, "panel over widget")
            slider.doubleValue = 32
            try verify(slider.sendAction(slider.action, to:slider.target),"slider while pinned")
            try await until("widget volume"){ model.volume == 32 }
            try await js("level===0.32")
            togglePanel()
            try await until("hide menu over widget"){ !panel.isVisible }
            try verify(model.pinned && first.isVisible && first.frame == placed && !panel.isVisible && panel.inside == nil,
                       "menu dismissal displaced widget")
            act("hold")
            try verify(!model.pinned && widget == nil && !first.isVisible,"widget dismissal")
            togglePanel(); act("hold")
            try verify(widget?.frame == placed,"widget lost its saved position")
            togglePanel(); act("hold")
            try verify(panel.isVisible && !model.pinned && widget == nil,"unpin from menu")
            UserDefaults.standard.set(NSStringFromRect(NSRect(x:90000,y:-90000,width:332,height:70)), forKey:"widget.frame")
            act("hold")
            guard let last = widget else { throw Failure.test("missing repinned widget") }
            try verify(NSScreen.screens.contains{ $0.visibleFrame.contains(last.frame) },"widget outside the display")
            window.performClose(nil)
            try await until("window close"){ !window.isVisible }
            let before = model.remaining ?? 0
            try await until("background clock"){ (model.remaining ?? before) < before && model.playing }
            act("play")
            try await until("pause"){ !model.playing }
            let paused = model.remaining
            try await pauseFor(1450)
            try verify(paused == model.remaining,"clock moved on pause")
            act("open")
            try await until("reopen"){window.isVisible && !panel.isVisible}
            try await js("!playing && !document.hidden")
            try verify(widget === last && last.isVisible && model.pinned,"reopen closed the widget")
            act("hold")
            failed("Не удалось загрузить Sona. Проверьте подключение.")
            try verify(!model.ready && model.fault,"recovery")
            guard let problem = welcome else { throw Failure.test("no recovery screen") }
            try await pauseFor(240)
            try png(problem,"recovery")
            problem.retry.performClick(nil)
            try await until("retry"){ model.ready && !model.playing && welcome == nil }
            // The site is normally served by the installed service worker.
            // Exercise an empty cache / provisional network failure as well.
            failed("Нет сети")
            begin()
            try verify(!localEntry, "subsequent launch did not prefer the current site")
            simulateOffline()
            try await until("offline retry"){ model.ready && !model.playing && welcome == nil }
            try verify(localEntry, "network failure should use the bundled player")
            try await js("typeof selectMode==='function' && !playing")
            try await slowLaunch(restart:false)
            try await slowLaunch(restart:true)
            print("PASS WKWebView launch \(milliseconds) ms, timer, mode, volume, 528 Hz, menu reversal, mini, pin, independent widget, click, wheel, trackpad, modal, pause, reopen, retry, position, offline fallback, delayed handoff and manual restart.")
            exit(0)
        } catch {
            print("FAIL \(error)")
            exit(1)
        }
    }
}
#endif
