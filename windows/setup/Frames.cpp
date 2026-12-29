// Render the production drawing routines at known instants. CI machines
// frequently have Windows animations disabled. Don't change user settings.
#include "Scene.cpp"
#include <cstdio>
#include <vector>

// Compare the same full redraw and timer repaint that the user would see.
// The start and the late crests are deliberate: the first two seconds alone
// are not sufficient to exercise all the extrema of the superposed waves.
bool verifyBand(float scale) {
    s=scale;
    const int width=px(W),height=px(H),top=px(WaveTop),bottom=px(WaveBottom);
    const int stride=4*width;
    std::vector<BYTE> actual(stride*height),expected(stride*height);
    auto render=[&](std::vector<BYTE>& pixels,double seconds,bool part){
        const int offset=part?top:0;
        Bitmap bmp(width,part?bottom-top:height,stride,PixelFormat32bppPARGB,pixels.data()+offset*stride);
        Graphics g(&bmp);
        g.TranslateTransform(0.f,-float(offset));
        paint(g,seconds,part);
    };
    for(bool language:{true,false}){
        ru=language;
        for(auto stage:{Welcome,Installing,Finished}){
            page=stage;
            render(actual,0.,false);
            for(double t:{3.,26.4,43.44}) {
                render(actual,t,true);
                render(expected,t,false);
                for(int i=0;i<stride*height;i+=4) {
                    const int row=i/stride;
                    const bool outside=row<top||row>=bottom;
                    // A translated GDI+ path may round edge coverage slightly
                    // differently. Static rows must always match exactly.
                    if(std::abs(int(actual[i])-expected[i])>(outside?0:4)){
                        printf("Repaint mismatch at %.2fx, y=%d, t=%.2f, %d vs %d\n",s,row,t,actual[i],expected[i]);
                        return false;
                    }
                }
            }
        }
    }
    return true;
}

// Only CI draws this fixed-time sequence. It is never shipped as a movie
// and the actual installation advances solely on Inno Setup progress.
bool preview(const CLSID& png){
    s=2.f;
    ru=true;
    for(int i=0;i<180;i++){
        page=i<66?Welcome:i<126?Installing:Finished;
        progress=std::clamp((i-66)*1000/59,0,1000);
        desktop=i>=33;
        Bitmap bmp(px(W),px(H),PixelFormat32bppPARGB);
        {
            Graphics g(&bmp);
            paint(g,i/30.);
            auto button=[&](int id,float x,float y,float w,float h,int enter,int leave,bool pressed) {
                auto state=g.Save();
                g.TranslateTransform(x,y);
                float hover=std::clamp(std::min((i-enter)/4.f,(leave-i)/5.f),0.f,1.f);
                buttonFace(g,id,actionTitle(),w,h,1-(1-hover)*(1-hover),pressed,false);
                g.Restore(state);
            };
            if(page!=Installing){
                button(Cancel,W-51,11,38,38,200,200,false);
                button(Next,126,345,292,60,page==Welcome?51:163,183,i==64||i==65);
                if(page==Welcome)button(Option,154,303,236,38,18,42,false);
            }
        }
        wchar_t name[80];
        swprintf_s(name,L"bin\\frames\\preview-%03d.png",i);
        if(bmp.Save(name,&png,nullptr)!=Ok)return false;
    }
    return true;
}

int wmain(int argc,wchar_t** argv) {
    GdiplusStartupInput input;
    if (GdiplusStartup(&token,&input,nullptr)!=Ok) return 1;
    const CLSID png={0x557cf406,0x1a04,0x11d3,{0x9a,0x73,0x00,0x00,0xf8,0x1e,0xf3,0x2e}};
    s=1.0f;
    ru=true;
    page=Installing;
    wcscpy_s(version,argc>1?argv[1]:L"Sona");
    const auto began=GetTickCount64();
    int maximum=0,total=0;
    BYTE previous[108*272]={};
    for(int i=0;i<=60;i++) {
        Bitmap bmp(W,H,PixelFormat32bppPARGB);
        {
            Graphics frame(&bmp);
            progress=1000*i/60;
            paint(frame,i/30.);
        }
        Rect area(0,39,W,216);
        BitmapData data{};
        if(bmp.LockBits(&area,ImageLockModeRead,PixelFormat32bppPARGB,&data)!=Ok)return 2;
        int amount=0;
        for(int y=0;y<108;y++) {
            auto row=static_cast<BYTE*>(data.Scan0)+2*y*data.Stride;
            for(int x=0;x<272;x++) {
                if (x>109&&x<163)continue; // omit the changing progress arc
                auto idx=y*272+x;
                amount+=std::abs(int(row[x*8])-previous[idx]);
                previous[idx]=row[x*8];
            }
        }
        bmp.UnlockBits(&data);
        if(i>0) {
            if (amount<100)return 3;
            maximum=std::max(amount,maximum);total+=amount;
        }
        if (i%15==0) {
            wchar_t name[64];
            swprintf_s(name,L"bin\\frames\\progress-%02d.png",i);
            if (bmp.Save(name,&png,nullptr)!=Ok) return 4;
        }
    }
    const auto elapsed=GetTickCount64()-began;
    for(float scale:{1.f,1.25f,1.5f,2.f})if(!verifyBand(scale))return 6;
    puts("Setup: partial and full repaints agree in both languages at 100, 125, 150 and 200 percent.");
    if(!preview(png))return 7;
    GdiplusShutdown(token);
    printf("Setup frames: 61 at 30 fps, mean pixel delta %d / largest %d, rendered in %llu ms\n",
        total/60,maximum,elapsed);
    return maximum>total/20?5:0;
}
