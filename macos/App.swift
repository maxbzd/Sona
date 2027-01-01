import AppKit
import WebKit
import QuartzCore

private let home = URL(string:"https://maxbzd.github.io/Sona/")!

// Keep WebKit's message handler from retaining the window at shutdown.
private final class Messages: NSObject, WKScriptMessageHandler {
    weak var owner: Sona?
    init(_ app: Sona) { owner = app }
    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        let frame = message.frameInfo
        guard frame.isMainFrame, frame.securityOrigin.protocol == "https",
              frame.securityOrigin.host == home.host,
              let owner = owner, message.webView === owner.view, owner.view.url == home,
              let value = message.body as? String, value.utf16.count <= 60 else { return }
        owner.receive(value)
    }
}

final class Sona: NSObject, NSApplicationDelegate, NSWindowDelegate, WKNavigationDelegate {
    let model = Playback()
    let status = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    lazy var panel = QuickPanel(model: model)
    private(set) var widget: QuickPanel?
    let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1080, height: 760),
        styleMask: [.titled,.closable,.resizable,.miniaturizable], backing: .buffered, defer: false)
    var view: WKWebView!
    var welcome: Welcome?
    private var watchdog: DispatchWorkItem?
    private var opening = 0
    private var installed = false
    private var painted = false
    private var showTime: TimeInterval = 0
    private var navigating: WKNavigation?
    private var backup = NSRect.zero
    private var compactPinned = UserDefaults.standard.object(forKey: "mini.pin") as? Bool ?? true
    private var changingFull = false
    private var triedBundle = false
    private var triedSite = false
    private var closing = false
    var localEntry = false
    var lastFailure = ""

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.regular)
        NSApp.appearance = NSAppearance(named: .darkAqua)
        menus()
        window.title = "Sona"
        window.delegate = self
        window.titlebarAppearsTransparent = true
        window.titleVisibility = .hidden
        window.titlebarSeparatorStyle = .none
        window.isReleasedWhenClosed = false
        window.backgroundColor = .black
        window.contentMinSize = .init(width: 324, height: 280)
        window.collectionBehavior = [.fullScreenPrimary]
        window.isRestorable = false
        if let screen = window.screen ?? NSScreen.main {
            var f = window.frame
            f.size.width = min(f.width, screen.visibleFrame.width)
            f.size.height = min(f.height, screen.visibleFrame.height)
            window.setFrame(f, display:false)
            window.center()
        }
        restoreFrame("main.frame")
        if let button = status.button {
            button.image = Identity.mark()
            button.imagePosition = .imageLeading
            button.font = .monospacedDigitSystemFont(ofSize: 12, weight: .medium)
            button.target = self
            button.action = #selector(togglePanel)
            button.sendAction(on: [.leftMouseUp,.rightMouseUp])
            button.setAccessibilityLabel("Управление Sona")
        }
        model.command = { [weak self] command in self?.act(command) }
        NSApp.activate(ignoringOtherApps: true)
        begin()
#if SONA_SMOKE
        Task { @MainActor in await self.smoke() }
#endif
    }

    private func menus() {
        let menu = NSMenu()
        func group(_ text: String) -> NSMenu {
            let item = NSMenuItem()
            let m = NSMenu(title: text)
            item.submenu = m
            menu.addItem(item)
            return m
        }
        func add(_ m: NSMenu, _ name: String, _ action: Selector, _ key: String = "") {
            m.addItem(withTitle: name, action: action, keyEquivalent: key)
        }
        let app = group("Sona")
        add(app,"О программе Sona",#selector(NSApplication.orderFrontStandardAboutPanel(_:)))
        app.addItem(.separator())
        add(app,"Скрыть Sona",#selector(NSApplication.hide(_:)),"h")
        add(app,"Завершить Sona",#selector(NSApplication.terminate(_:)),"q")
        let edit = group("Правка")
        add(edit,"Отменить",Selector(("undo:")),"z")
        edit.addItem(.separator())
        add(edit,"Вырезать",#selector(NSText.cut(_:)),"x")
        add(edit,"Копировать",#selector(NSText.copy(_:)),"c")
        add(edit,"Вставить",#selector(NSText.paste(_:)),"v")
        add(edit,"Выделить всё",#selector(NSText.selectAll(_:)),"a")
        let windows = group("Окно")
        add(windows,"Открыть Sona",#selector(reopen))
        add(windows,"Свернуть",#selector(NSWindow.performMiniaturize(_:)),"m")
        add(windows,"Закрыть окно",#selector(NSWindow.performClose(_:)),"w")
        NSApp.windowsMenu = windows
        NSApp.mainMenu = menu
    }

    private func startCover(_ message: String? = nil) {
        guard let content = window.contentView else { return }
        welcome?.removeFromSuperview()
        let cover = Welcome(frame: content.bounds, error: message)
        cover.again = { [weak self, weak cover] in
            guard let self, let cover, self.welcome === cover, !self.model.ready, !self.closing else { return }
            self.begin()
        }
        welcome = cover
        content.addSubview(cover, positioned: .above, relativeTo: nil)
        showTime = ProcessInfo.processInfo.systemUptime
    }
    func begin() {
        opening += 1
        let ticket = opening
        watchdog?.cancel()
        installed = false
        painted = false
        model.reset()
        lastFailure = ""
        localEntry = false
        triedBundle = false
        triedSite = false
        refreshItem()
        startCover()
        // Give Core Animation the first frame before constructing WebKit.
        if ticket == 1 { window.makeKeyAndOrderFront(nil) }
        window.displayIfNeeded()
        CATransaction.flush()
        guard let host = window.contentView else { return }
        if let old = view {
            old.navigationDelegate = nil
            old.configuration.userContentController.removeScriptMessageHandler(forName: "sona")
            old.stopLoading()
            old.removeFromSuperview()
        }
        let config = WKWebViewConfiguration()
        config.mediaTypesRequiringUserActionForPlayback = []
        config.limitsNavigationsToAppBoundDomains = true
        config.userContentController.add(Messages(self), name: "sona")
        config.userContentController.addUserScript(WKUserScript(
            source: "if(window===top && location.href==='https://maxbzd.github.io/Sona/')window.__sonaDesktop='macos'",
            injectionTime: .atDocumentStart, forMainFrameOnly: true))
        let web = WKWebView(frame: host.bounds, configuration: config)
        web.autoresizingMask = [.width,.height]
        web.underPageBackgroundColor = .black
        web.navigationDelegate = self
        web.allowsMagnification = false
        web.allowsBackForwardNavigationGestures = false
        view = web
        host.addSubview(web, positioned: .below, relativeTo: welcome)
        DispatchQueue.main.asyncAfter(deadline:.now()+3.1) { [weak self] in
            self?.showProgress(ticket, restart:false)
        }
        let guardLoad = DispatchWorkItem { [weak self] in self?.showProgress(ticket, restart:true) }
        watchdog = guardLoad
        DispatchQueue.main.asyncAfter(deadline: .now()+20, execute: guardLoad)
        // A single packaged document covers first launch, including offline.
        // Normal loads then use the same HTTPS service worker as the website.
        if UserDefaults.standard.string(forKey:"shell") != build && loadBundle() { return }
        loadSite()
    }
    // Elapsed time alone cannot distinguish a slow WebKit profile from
    // a failed load. The original web view can still present its first paint.
    private func showProgress(_ ticket: Int, restart: Bool) {
        guard !closing, opening == ticket, !model.ready, lastFailure.isEmpty else { return }
        welcome?.waiting(restart:restart)
    }
    private func loadBundle() -> Bool {
        guard !triedBundle, let url = Bundle.main.url(forResource: "player", withExtension: "html"),
              let html = try? Data(contentsOf: url) else { return false }
        triedBundle = true
        localEntry = true
        navigating = view.load(html, mimeType:"text/html", characterEncodingName:"utf-8", baseURL:home)
        return true
    }
    // If the first run ended before WebKit installed the worker, a second
    // launch in airplane mode still has an interface and the local tones.
    private func fallback(_ message: String) {
        guard !closing, lastFailure.isEmpty else { return }
        if !installed {
            if !triedBundle && loadBundle() { return }
            if !triedSite { loadSite(); return }
        }
        failed(message)
    }
    private var build: String { Bundle.main.object(forInfoDictionaryKey:"CFBundleShortVersionString") as? String ?? "1" }
    private func loadSite() {
        localEntry = false
        triedSite = true
        var request = URLRequest(url: home, timeoutInterval: 4)
        request.setValue("1", forHTTPHeaderField:"X-Sona-Window")
        navigating = view.load(request)
    }
    func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy)->Void) {
        let allowed = webView === view && navigationAction.targetFrame?.isMainFrame == true &&
                      navigationAction.request.url == home
        decisionHandler(allowed ? .allow : .cancel)
    }
    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        guard webView === view, navigation === navigating, lastFailure.isEmpty else { return }
        guard webView.url == home, let url = Bundle.main.url(forResource: "bridge", withExtension: "js"),
              let source = try? String(contentsOf: url, encoding: .utf8) else {
            failed("Не удалось открыть плеер."); return
        }
        let ticket = opening
        webView.evaluateJavaScript(source){ [weak self,weak webView] result,error in
            guard let self, self.view === webView, self.opening == ticket, navigation === self.navigating,
                  self.lastFailure.isEmpty else { return }
            guard (result as? Bool) == true && error == nil else {
                self.fallback("Не удалось запустить плеер. Попробуйте ещё раз.")
                return
            }
            self.installed = true
            self.send(self.model.full ? "full" : "window")
            self.send(self.model.compact ? "mini" : "normal")
            if self.model.compact { self.send(self.compactPinned ? "pinned" : "unpinned") }
            self.handoff()
        }
    }
    func webView(_ webView: WKWebView, didFail navigation: WKNavigation!, withError error: Error) {
        if webView === view && navigation === navigating { fallback("Не удалось загрузить Sona. Проверьте подключение.") }
    }
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
        self.webView(webView,didFail:navigation,withError:error)
    }
#if SONA_SMOKE
    var holdHandoff = false
    var waitingForHandoff: Bool { installed && painted && !model.ready }
    func offerRestart() { showProgress(opening,restart:true) }
    func finishHeldLaunch() { holdHandoff = false; handoff() }
    func simulateOffline() {
        webView(view, didFailProvisionalNavigation: navigating, withError: URLError(.notConnectedToInternet))
    }
#endif
    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        if view === webView && !closing { failed("Плеер остановился. Откройте его заново в этом окне.") }
    }
    func failed(_ reason: String) {
        if closing || !lastFailure.isEmpty { return }
        lastFailure = reason
        opening += 1
        watchdog?.cancel()
        model.reset()
        model.fault = true
        installed = false
        view.stopLoading()
        view.isHidden = true
        startCover(reason)
        refreshItem()
    }
    private func handoff() {
        guard installed, painted, !model.ready else { return }
#if SONA_SMOKE
        if holdHandoff { return }
#endif
        model.ready = true
        welcome?.again = nil
        watchdog?.cancel()
        UserDefaults.standard.set(build,forKey:"shell")
        refreshItem()
        let stamp = opening
        let elapsed = ProcessInfo.processInfo.systemUptime-showTime
        let delay = Identity.motion ? max(0,0.74-elapsed) : 0
        DispatchQueue.main.asyncAfter(deadline:.now()+delay) { [weak self] in
            guard let self, let cover = self.welcome, self.opening == stamp else { return }
            NSAnimationContext.runAnimationGroup({ context in
                context.duration = Identity.motion ? 0.24 : 0
                cover.animator().alphaValue = 0
            }, completionHandler: { [weak self] in
                guard let self, self.welcome === cover else { return }
                cover.removeFromSuperview()
                self.welcome = nil
                self.window.makeFirstResponder(self.view)
            })
        }
    }
    func send(_ command: String) {
        guard installed && view.url == home else { return }
        // Only fixed commands from native actions are accepted in the page.
        view.callAsyncJavaScript("window.__sonaCommand(command)", arguments: ["command":command], in: nil, in: .page, completionHandler: nil)
    }
    func receive(_ value: String) {
        guard !closing, lastFailure.isEmpty else { return }
        switch value {
        case "painted": painted = true; handoff()
        case "mini","pin","details","fullscreen": act(value)
        case "leaveFull": if model.full { act("fullscreen") }
        case "restoreWindow": reopen()
        default: model.accept(value);refreshItem()
        }
    }
    private func refreshItem() {
        let digits = model.clock
        if let button = status.button {
            let text = digits.isEmpty ? "" : " "+digits
            if button.title != text { button.title = text }
            button.setAccessibilityLabel("Sona · "+model.title+" · "+model.status+" "+digits)
        }
        let title = "Sona · "+model.title+" · "+model.status
        if window.title != title { window.title = title }
    }
    @objc func togglePanel() {
        guard let button = status.button else { return }
        if panel.presented { panel.foldMenu() } else { panel.show(from: button) }
    }
    func act(_ command: String) {
        switch command {
        case "quit": NSApp.terminate(nil)
        case "open": panel.dismiss(); reopen()
        case "hold":
            // The menu remains available for volume and timers while pinned.
            // There is still just one clock, WebView and playback session.
            if let pinned = widget {
                pinned.dismiss()
                widget = nil
                model.pinned = false
            } else {
                let pinned = QuickPanel(model:model, isWidget:true)
                let source = panel.frame
                panel.dismiss()
                widget = pinned
                model.pinned = true
                pinned.showWidget(from:source)
            }
        case "details":
            guard model.ready, !model.editing else { return }
            panel.dismiss();reopen();send("details")
        case "mini":
            guard model.ready, !model.full, !changingFull, !model.editing else { return }
            panel.dismiss();showWindow();compact(!model.compact)
        case "pin":
            guard model.compact else { return }
            compactPinned.toggle()
            UserDefaults.standard.set(compactPinned,forKey:"mini.pin")
            window.level = compactPinned ? .floating : .normal
            send(compactPinned ? "pinned" : "unpinned")
        case "fullscreen":
            if !model.compact && !model.editing && !changingFull {
                changingFull = true
                window.toggleFullScreen(nil)
            }
        case "play","mute": if model.ready { send(command) }
        case "previousMode","followingMode":
            if model.ready && !model.locked && !model.editing { send(command) }
        default:
            if model.ready, command.hasPrefix("volume:"), let n = Int(command.dropFirst(7)),
               (0...100).contains(n) { send("volume:"+String(n)) }
            else if model.ready, command.hasPrefix("volumeBy:"), let n = Int(command.dropFirst(9)),
                    (-12...12).contains(n), n != 0 { send("volumeBy:"+String(n)) }
        }
    }
    private func fit(_ rect: NSRect) -> NSRect {
        let screens = NSScreen.screens
        guard let screen = screens.first(where: { $0.frame.contains(NSPoint(x: rect.midX,y: rect.midY)) }) ??
              window.screen ?? NSScreen.main else { return rect }
        let area = screen.visibleFrame
        let w = min(area.width,max(324,rect.width)), h = min(area.height,max(310,rect.height))
        return NSRect(x: max(area.minX,min(rect.minX,area.maxX-w)), y: max(area.minY,min(rect.minY,area.maxY-h)), width: w,height: h)
    }
    @discardableResult private func restoreFrame(_ key: String) -> Bool {
        guard let text = UserDefaults.standard.string(forKey:key) else { return false }
        let rect = NSRectFromString(text)
        guard !rect.isEmpty, rect.width.isFinite, rect.height.isFinite, rect.origin.x.isFinite, rect.origin.y.isFinite else { return false }
        window.setFrame(fit(rect),display: false)
        return true
    }
    private func saveFrame() {
        if !model.full && !changingFull && !window.isMiniaturized {
            UserDefaults.standard.set(NSStringFromRect(window.frame),forKey: model.compact ? "mini.frame" : "main.frame")
        }
    }
    private func compact(_ value: Bool) {
        guard value != model.compact else { return }
        saveFrame()
        model.compact = value
        if value {
            backup = window.frame
            window.collectionBehavior = [.fullScreenNone]
            if !restoreFrame("mini.frame") {
                let area = window.screen?.visibleFrame ?? backup
                window.setFrame(fit(NSRect(x: area.maxX-398,y: area.minY+18,width: 380,height:338)),display:true)
            }
        } else {
            window.collectionBehavior = [.fullScreenPrimary]
            window.setFrame(fit(backup),display:true)
        }
        window.level = value && compactPinned ? .floating : .normal
        send(value ? "mini" : "normal")
        if value { send(compactPinned ? "pinned" : "unpinned") }
    }
    private func showWindow() {
        if window.isMiniaturized { window.deminiaturize(nil) }
        NSApp.activate(ignoringOtherApps:true)
        window.makeKeyAndOrderFront(nil)
    }
    @objc func reopen() {
        showWindow()
        if model.compact { compact(false) }
    }
    func windowWillEnterFullScreen(_ notification: Notification) { changingFull = true }
    func windowDidEnterFullScreen(_ notification: Notification) { changingFull = false; model.full = true;send("full") }
    func windowWillExitFullScreen(_ notification: Notification) { changingFull = true }
    func windowDidExitFullScreen(_ notification: Notification) { changingFull = false; model.full = false;send("window") }
    func windowDidFailToEnterFullScreen(_ window: NSWindow) { changingFull = false }
    func windowDidFailToExitFullScreen(_ window: NSWindow) { changingFull = false }
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        saveFrame()
        window.orderOut(nil)
        return false
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        reopen()
        return true
    }
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }
    func applicationWillTerminate(_ notification: Notification) {
        closing = true
        saveFrame()
        watchdog?.cancel()
        widget?.dismiss()
        panel.dismiss()
        view.configuration.userContentController.removeScriptMessageHandler(forName:"sona")
        NSStatusBar.system.removeStatusItem(status)
    }
}
