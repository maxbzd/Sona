// Render the production drawing routines at known instants. CI machines
// frequently have Windows animations disabled. Don't change user settings.
#include "Scene.cpp"
#include <cstdio>

int wmain() {
    GdiplusStartupInput input;
    if (GdiplusStartup(&token,&input,nullptr)!=Ok) return 1;
    const CLSID png={0x557cf406,0x1a04,0x11d3,{0x9a,0x73,0x00,0x00,0xf8,0x1e,0xf3,0x2e}};
    s=1.0f;
    ru=true;
    page=Installing;
    wcscpy_s(version,L"Sona");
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
    GdiplusShutdown(token);
    printf("Setup frames: 61 at 30 fps, mean pixel delta %d / largest %d, rendered in %llu ms\n",
        total/60,maximum,GetTickCount64()-began);
    return maximum>total/20?5:0;
}
