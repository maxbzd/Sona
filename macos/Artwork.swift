// Packaging tool only. Render the same paths as the menu bar and welcome
// screen directly at each resolution, including Retina and the 16px icon.
import AppKit
import CoreText
import ImageIO

@main struct Artwork {
    static let output = URL(fileURLWithPath:CommandLine.arguments[1],isDirectory:true)
    static let space = CGColorSpace(name: CGColorSpace.sRGB)!
    static func grey(_ v: CGFloat, _ a: CGFloat = 1) -> CGColor {
        CGColor(red:v,green:v,blue:v,alpha:a)
    }
    static func png(_ name: String,_ w: Int,_ h: Int,_ scale: Int, draw: (CGContext)->Void) {
        guard let g = CGContext(data:nil, width:w*scale, height:h*scale, bitsPerComponent:8,
                 bytesPerRow:0,space:space,bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue) else {
            fatalError("Image context")
        }
        let file = output.appendingPathComponent(name+".png")
        g.translateBy(x:0,y:CGFloat(h*scale))
        g.scaleBy(x:CGFloat(scale),y:CGFloat(-scale))
        g.setLineJoin(.round)
        g.setLineCap(.round)
        draw(g)
        guard let image = g.makeImage(),
              let target = CGImageDestinationCreateWithURL(file as CFURL,"public.png" as CFString,1,nil) else {
            fatalError(name)
        }
        CGImageDestinationAddImage(target,image,nil)
        precondition(CGImageDestinationFinalize(target))
    }
    static func icon(_ g: CGContext,_ n: Int) {
        let factor = CGFloat(n)/64
        g.scaleBy(x:factor,y:factor)
        let body = CGMutablePath()
        // Continuous corners and clear space around the dock icon.
        let size: CGFloat = n <= 32 ? 27.5 : 26
        for i in 0..<200 {
            let angle = CGFloat(i) * .pi / 100
            let x = cos(angle), y = sin(angle)
            let r = size / pow(pow(abs(x),4.4) + pow(abs(y),4.4),1 / 4.4)
            let point = CGPoint(x:32+r*x,y:32+r*y)
            if i==0 { body.move(to:point) } else { body.addLine(to:point) }
        }
        body.closeSubpath()
        g.addPath(body)
        g.setFillColor(grey(0))
        g.fillPath()
        // Catch light on the rim while keeping the face OLED black.
        g.saveGState()
        g.addPath(body)
        g.setLineWidth(n<=32 ? 1.1 : 0.48)
        g.replacePathWithStrokedPath()
        g.clip()
        let rim = CGGradient(colorsSpace:space,colors:[grey(0.4),grey(0.21)] as CFArray,locations:[0,1])!
        g.drawLinearGradient(rim,start:CGPoint(x:32,y:3),end:CGPoint(x:32,y:61),options:[])
        g.restoreGState()
        g.translateBy(x:32,y:32)
        let markScale: CGFloat = n <= 32 ? 0.93 : 0.82
        g.scaleBy(x:markScale,y:markScale)
        g.translateBy(x:-32,y:-32)
        for (i,path) in [Identity.main,Identity.lower,Identity.upper].enumerated() {
            g.addPath(path)
            g.setLineWidth(n<=32 ? 4.4 : 3.65)
            g.setStrokeColor(grey(i == 0 ? 1 : 0.77))
            g.strokePath()
        }
    }
    static func background(_ g: CGContext) {
        g.setFillColor(grey(0))
        g.fill(CGRect(x:0,y:0,width:600,height:362))
        // Finder supplies both labels, in black or white according to the
        // system appearance. Keep the neutral backing local to the text.
        let neutral = CGColor(colorSpace:space,components:[0.46,0.46,0.46,1])!
        let backing = CGGradient(colorsSpace:space,colors:[neutral,neutral,grey(0,0)] as CFArray,locations:[0,0.62,1])!
        for x: CGFloat in [156,444] {
            g.saveGState()
            let span: CGFloat = x == 156 ? 92 : 123
            g.translateBy(x:x,y:239)
            g.scaleBy(x:span,y:29)
            g.drawRadialGradient(backing,startCenter:.zero,startRadius:0,endCenter:.zero,endRadius:1,options:[])
            g.restoreGState()
        }
        g.saveGState()
        g.translateBy(x:300,y:60)
        g.scaleBy(x:1,y:-1)
        g.textMatrix = .identity
        let name = NSAttributedString(string:"SONA",attributes:[
            .font:NSFont.systemFont(ofSize:16,weight:.semibold),.kern:8,
            .foregroundColor:NSColor.white
        ])
        let line = CTLineCreateWithAttributedString(name)
        g.textPosition=CGPoint(x:-CTLineGetTypographicBounds(line,nil,nil,nil)/2+4,y:0)
        CTLineDraw(line,g)
        g.restoreGState()
        g.setLineWidth(1.8)
        g.setStrokeColor(grey(0.94))
        g.move(to:CGPoint(x:270,y:174))
        g.addLine(to:CGPoint(x:330,y:174))
        g.move(to:CGPoint(x:319,y:163))
        g.addLine(to:CGPoint(x:330,y:174))
        g.addLine(to:CGPoint(x:319,y:185))
        g.strokePath()
        for k in -7...7 {
            let layer = CGFloat(k)/7
            g.setStrokeColor(grey(k==0 ? 0.8 : 0.46-0.31*abs(layer)))
            g.setLineWidth(k==0 ? 1.05 : 0.73)
            for i in 0...300 {
                let x = CGFloat(i)/150-1
                let flow = sin(6*x+layer*1.75) * cos(x*1.47-layer*0.45)
                let offset = sin(13*x-layer*0.82)
                let point = CGPoint(x:CGFloat(2*i),y:319+22*flow+7*offset+layer*16)
                if i == 0 { g.move(to:point) } else { g.addLine(to:point) }
            }
            g.strokePath()
        }
    }
    static func main() {
        for scale in [1,2] {
            let suffix = scale == 2 ? "@2x" : ""
            for n in [16,32,128,256,512] {
                png("Sona.iconset/icon_\(n)x\(n)"+suffix,n,n,scale){ icon($0,n) }
            }
            png("Finder"+suffix,600,362,scale,draw:background)
        }
        png("visual/dock",128,128,1){icon($0,128)}
        png("visual/finder-background",600,362,1,draw:background)
    }
}
