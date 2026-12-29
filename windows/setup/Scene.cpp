// Inno Setup 6 loads this small x86 drawing helper only for an interactive
// wizard. Installation, file replacement and rollback stay with Inno Setup.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objidl.h>
#include <algorithm>
using std::max;
using std::min;
#include <gdiplus.h>
#include <commctrl.h>
#include <cmath>

using namespace Gdiplus;
namespace {
constexpr int W=544,H=454;
// Every moving pixel must stay inside this band, including the furthest
// wave crests and antialiasing. Frames.cpp verifies this at four DPIs.
constexpr int WaveTop=46,WaveBottom=230;
constexpr int Next=301,Option=302,Cancel=303;
enum Page { Welcome, Installing, Finished };
HWND surface,action,option,closeButton,proceed,cancel;
ULONG_PTR token;
Bitmap* canvas;
ULONGLONG started;
Page page;
bool ru,desktop,existingLink,upgrade,waiting,launch,motion,registered;
int progress;
float s;
wchar_t version[40];
HINSTANCE instance;
const wchar_t cls[]=L"Sona.Setup.Surface";
const wchar_t* tr(const wchar_t* a,const wchar_t* b) { return ru?a:b; }
Color grey(int q) { return Color(255,q,q,q); }
int px(float x) { return (int)std::round(s*x); }
bool running() {
    auto handle=OpenEventW(SYNCHRONIZE,FALSE,L"Local\\Sona.Player.1");
    if(!handle)return false;
    CloseHandle(handle);
    return true;
}
void pill(Graphics& g,Color color,float x,float y,float w,float h) {
    if(w<=0)return;
    GraphicsPath p;
    float d=std::min(w,h);
    p.AddArc(x,y,d,d,90.f,180.f);
    p.AddArc(x+w-d,y,d,d,-90.f,180.f);
    p.CloseFigure();
    SolidBrush b(color);
    g.FillPath(&b,&p);
}
void text(Graphics& g,const wchar_t* str,float x,float y,float w,float h,float size,Color color,bool bold=false,StringAlignment align=StringAlignmentCenter) {
    Font face(bold?L"Segoe UI Semibold":L"Segoe UI",size,FontStyleRegular,UnitPixel);
    SolidBrush brush(color);
    StringFormat format;
    format.SetAlignment(align);
    format.SetLineAlignment(StringAlignmentCenter);
    format.SetFormatFlags(StringFormatFlagsNoWrap);
    g.DrawString(str,-1,&face,RectF(x,y,w,h),&format,&brush);
}
void emblem(Graphics& g,double t){
    auto saved=g.Save();
    g.TranslateTransform(W*.5f,139.f);
    const double pi=3.141592653589793;
    // Continuous time and mirrored phase drift. No bitmap sequence, video
    // decoder, or extra browser is needed for the engraving.
    for(int k=-7;k<=7;k++){
        float layer=k/7.f;
        PointF points[165];
        for(int i=0;i<165;i++){
            double x=double(i-82)/82;
            double envelope=std::pow(std::cos(x*pi*.5),1.7);
            double carrier=std::sin(5.8*x+t*.72+layer*.94)*std::cos(x*1.43-layer*.7);
            double offset=std::sin(11.1*x-t*.45+layer*.78);
            double y=(carrier*63+offset*14+layer*32)*envelope*.89;
            points[i]=PointF(float(x*W*.51),float(y));
        }
        int intensity=k==0?198:int(108-73*std::abs(layer));
        Pen pen(grey(intensity),k==0?1.15f:.85f);
        g.DrawLines(&pen,points,165);
    }
    RectF edge(-W*.51f,-100.f,W*1.02f,200.f);
    LinearGradientBrush edges(edge,Color(255,0,0,0),Color(0,0,0,0),LinearGradientModeHorizontal);
    Color colors[]={Color(255,0,0,0),Color(0,0,0,0),Color(0,0,0,0),Color(255,0,0,0)};
    float stops[]={0.f,.33f,.67f,1.f};
    edges.SetInterpolationColors(colors,stops,4);
    g.FillRectangle(&edges,edge);
    for(int i=0;i<6;i++){
        const double u=t*.18+i*2.399;
        const float x=float((i%2?1:-1)*(90+23*i+12*std::sin(u*2.2)));
        const float y=float((45+8*std::cos(2*u))*std::sin(u));
        SolidBrush dot(grey(int(116+68*std::cos(u))));
        g.FillEllipse(&dot,x-1,y-1,2.f,2.f);
    }
    for(int i=20;i>=1;i--) {
        float radius=47+i*1.1f;
        SolidBrush shadow(Color(21,0,0,0));
        g.FillEllipse(&shadow,-radius,-radius,2*radius,2*radius);
    }
    SolidBrush black(grey(3));
    g.FillEllipse(&black,-47,-47,94,94);
    Pen thin(grey(69),1.f);
    g.DrawEllipse(&thin,-47,-47,94,94);
    if(page==Installing&&progress>0){
        Pen arc(grey(250),1.8f);
        g.DrawArc(&arc,RectF(-47,-47,94,94),-90.f,progress*.36f);
    }
    if(page==Finished) {
        Pen p(grey(244),2.3f);
        p.SetLineCap(LineCapRound,LineCapRound,DashCapRound);
        g.DrawLine(&p,-16.f,0.f,-5.f,11.f);g.DrawLine(&p,-5.f,11.f,17.f,-12.f);
    } else {
        g.TranslateTransform(-29.f,-29.f);
        g.ScaleTransform(.90625f,.90625f);
        Pen p(grey(248),3.45f);
        p.SetLineCap(LineCapRound,LineCapRound,DashCapRound);
        PointF mark[]={{48,14},{27,5},{9,24},{22,32},{29,36},{39,28},{45,33},{56,42},{36,60},{16,50}};
        g.DrawBeziers(&p,mark,10);
        p.SetColor(grey(187));
        g.DrawBezier(&p,12,39,24,50,34,33,42,40);
        g.DrawBezier(&p,22,24,30,31,40,14,52,25);
    }
    g.Restore(saved);
}
const wchar_t* heading(){
    if(page==Finished)return tr(L"Sona готова",L"Sona is ready");
    if(page==Installing)return tr(L"Устанавливаем Sona",L"Installing Sona");
    if(waiting)return tr(L"Sona уже открыта",L"Sona is open");
    return upgrade?tr(L"Обновить Sona",L"Update Sona"):tr(L"Sona для Windows",L"Sona for Windows");
}
const wchar_t* description(){
    if(page==Finished)return tr(L"Запускайте плеер из меню «Пуск».",L"Find the player in your Start menu.");
    if(page==Installing)return tr(L"Копируем файлы и создаём ярлыки.",L"Copying files and creating shortcuts.");
    if(waiting)return tr(L"Выберите «Выйти» в меню Sona рядом с часами.",L"Choose Quit from Sona’s menu in the system tray.");
    return upgrade?tr(L"Ваши настройки и звуки останутся на месте.",L"Your settings and saved sounds will stay in place."):
        tr(L"Звуковые пространства для фокуса, отдыха и сна.",L"Soundscapes for focus, rest and sleep.");
}
void paint(Graphics& g,double t,bool wavesOnly=false) {
    if(wavesOnly){
        // Keep the same pixel origin as a full redraw. Translating a
        // short-lived buffer by the dirty rect subtly changes GDI+ coverage.
        Rect band(0,px(WaveTop),px(W),px(WaveBottom)-px(WaveTop));
        g.SetClip(band);
        SolidBrush black(grey(0));
        g.FillRectangle(&black,band);
    }else g.Clear(grey(0));
    g.ScaleTransform(s,s);
    g.SetSmoothingMode(SmoothingModeAntiAlias);
    g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit);
    if(wavesOnly){emblem(g,t);return;}
    text(g,L"S  O  N  A",25,14,106,32,13,grey(244),true,StringAlignmentNear);
    text(g,version,109,14,136,32,12,grey(161),false,StringAlignmentNear);
    emblem(g,t);
    text(g,heading(),0,222,W,47,29,grey(248),true);
    text(g,description(),10,271,W-20,32,15,grey(182));
    if(page==Welcome && existingLink && !waiting)
        text(g,tr(L"Ярлык на рабочем столе сохранится",L"Your desktop shortcut will stay in place"),
            0,303,W,38,14,grey(183));
    if(page==Installing) {
        pill(g,grey(58),130,363,284,3);
        pill(g,grey(237),130,363,284*progress/1000.f,3);
    } else {
        const wchar_t* tail=page==Finished?
            tr(L"Для загрузки звуков нужен интернет",L"Go online to download sounds"):
            tr(L"Только для вашей учётной записи",L"Installs for your user account only");
        text(g,tail,10,411,W-20,24,12,grey(143));
    }
}
// Animate only the changed control. The engraving, text and neighbouring
// controls never need to be repainted just because the pointer crossed one.
struct Hover {
    float level=0,from=0;
    bool inside=false;
    ULONGLONG start=0;
    void change(HWND h,bool entered){
        if(inside==entered)return;
        inside=entered;
        from=level;
        start=GetTickCount64();
        if(motion)SetTimer(h,41,15,nullptr);
        else {level=entered?1.f:0.f;InvalidateRect(h,nullptr,FALSE);}
    }
    void frame(HWND h){
        float t=std::min(1.f,float(GetTickCount64()-start)/(inside?115.f:155.f));
        float to=inside?1.f:0.f;
        level=to+(from-to)*(1.f-t)*(1.f-t);
        if(t>=1)KillTimer(h,41);
        InvalidateRect(h,nullptr,FALSE);
    }
} feedback[3];
Hover& feedbackFor(HWND h) { return feedback[h==action?0:h==option?1:2]; }
void buttonFace(Graphics& g,int id,const wchar_t* label,float w,float h,float hot,bool pressed,bool focus) {
    if(id==Next) {
        if(focus)pill(g,grey(134),0,0,w,h);
        pill(g,grey(0),1.5f,1.5f,w-3,h-3);
        pill(g,grey(pressed?192:249-int(21*hot)),4,4,w-8,h-8);
        text(g,label,0,-.5f,w,h,16,grey(7),true);
    } else if(id==Cancel) {
        if(hot||focus)pill(g,grey(focus?35:int(35*hot)),0,0,w,h);
        Pen pen(grey(187+int(63*hot)),1.4f);
        g.DrawLine(&pen,w/2-6,h/2-6,w/2+6,h/2+6);
        g.DrawLine(&pen,w/2+6,h/2-6,w/2-6,h/2+6);
    } else {
        if(hot||focus)pill(g,grey(focus?25:int(25*hot)),0,0,w,h);
        float shift=ru?25:39;
        Pen p(grey(172+int(78*hot)),1.15f);
        g.DrawRectangle(&p,shift,h*.5f-7,14.f,14.f);
        if(desktop) {
            p.SetWidth(1.6f);p.SetColor(grey(250));
            g.DrawLine(&p,shift+3,h*.5f,shift+6,h*.5f+3);
            g.DrawLine(&p,shift+6,h*.5f+3,shift+11,h*.5f-3);
        }
        text(g,tr(L"Ярлык на рабочем столе",L"Desktop shortcut"),shift+24,0,w-shift-26,h,14,grey(210),false,StringAlignmentNear);
    }
}
void drawButton(const DRAWITEMSTRUCT& item){
    int width=item.rcItem.right,height=item.rcItem.bottom;
    Bitmap buffer(width,height,PixelFormat32bppPARGB);
    Graphics g(&buffer);
    g.Clear(grey(0));
    g.SetSmoothingMode(SmoothingModeAntiAlias);
    g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit);
    g.ScaleTransform(s,s);
    float w=width/s,h=height/s;
    float hot=feedbackFor(item.hwndItem).level;
    bool pressed=item.itemState&ODS_SELECTED;
    bool focus=(item.itemState&ODS_FOCUS)&&!(item.itemState&ODS_NOFOCUSRECT);
    wchar_t label[160];
    GetWindowTextW(item.hwndItem,label,160);
    buttonFace(g,item.CtlID,label,w,h,hot,pressed,focus);
    Graphics target(item.hDC);
    target.DrawImage(&buffer,0,0,width,height);
}
void shortcutLabel(){
    SetWindowTextW(option,desktop?tr(L"Ярлык на рабочем столе, да",L"Desktop shortcut, on"):
                                  tr(L"Ярлык на рабочем столе, нет",L"Desktop shortcut, off"));
    InvalidateRect(option,nullptr,FALSE);
}
const wchar_t* actionTitle(){
    return page==Finished?tr(L"Открыть Sona",L"Open Sona"):
        waiting?tr(L"Проверить",L"Check again"):upgrade?tr(L"Обновить",L"Update"):tr(L"Установить",L"Install");
}
void labels(){
    SetWindowTextW(surface,heading());
    SetWindowTextW(action,actionTitle());
    shortcutLabel();
    SetWindowTextW(closeButton,tr(L"Закрыть",L"Close"));
    ShowWindow(action,page==Installing?SW_HIDE:SW_SHOWNA);
    ShowWindow(option,page==Welcome&&!waiting&&!existingLink?SW_SHOWNA:SW_HIDE);
    ShowWindow(closeButton,page==Installing?SW_HIDE:SW_SHOWNA);
    RedrawWindow(surface,nullptr,nullptr,RDW_INVALIDATE|RDW_UPDATENOW|RDW_ALLCHILDREN);
}
// Handle only input routed to our own buttons. Normal Windows tab order,
// narrator labels and Escape remain usable in the custom wizard.
LRESULT CALLBACK keyProc(HWND h,UINT m,WPARAM w,LPARAM l,UINT_PTR,DWORD_PTR){
    if(m==WM_GETDLGCODE)return DLGC_WANTALLKEYS|DLGC_BUTTON;
    if(m==WM_KEYDOWN && w==VK_TAB){
        HWND items[]={action,option,closeButton};
        int i=h==option?1:h==closeButton?2:0;
        for(int count=0;count<3 && page!=Installing;count++){
            i=(i+(GetKeyState(VK_SHIFT)<0?2:1))%3;
            if(IsWindowVisible(items[i])){SetFocus(items[i]);break;}
        }
        return 0;
    }
    if(m==WM_KEYDOWN && (w==VK_ESCAPE||w==VK_RETURN)){
        PostMessageW(w==VK_ESCAPE?closeButton:h,BM_CLICK,0,0);
        return 0;
    }
    auto& hover=feedbackFor(h);
    if(m==WM_MOUSEMOVE&&!hover.inside){
        TRACKMOUSEEVENT tracking={sizeof(TRACKMOUSEEVENT),TME_LEAVE,h,0};
        if(TrackMouseEvent(&tracking))hover.change(h,true);
    }
    if(m==WM_MOUSELEAVE)hover.change(h,false);
    if(m==WM_TIMER && w==41){hover.frame(h);return 0;}
    if((m==WM_SHOWWINDOW&&!w)||m==WM_NCDESTROY){
        KillTimer(h,41);
        hover=Hover{};
    }
    if(m==WM_NCDESTROY)RemoveWindowSubclass(h,keyProc,1);
    return DefSubclassProc(h,m,w,l);
}
LRESULT CALLBACK procedure(HWND h,UINT msg,WPARAM w,LPARAM l){
    switch(msg){
        case WM_ERASEBKGND: return 1;
        case WM_LBUTTONDOWN:
            ReleaseCapture();
            SendMessageW(GetParent(h),WM_NCLBUTTONDOWN,HTCAPTION,GetMessagePos());
            return 0;
        case WM_TIMER:
            // A Restart Manager prompt or error gets the standard wizard.
            // Never flash that page for an ordinary fast in-use check.
            if(w==2){KillTimer(h,2);ShowWindow(h,SW_HIDE);return 0;}
            if(w==1 && IsWindowVisible(h) && !IsIconic(GetParent(h))){
                RECT r={0,px(WaveTop),px(W),px(WaveBottom)};
                InvalidateRect(h,&r,FALSE);
            }
            return 0;
        case WM_PAINT:{
            PAINTSTRUCT ps;
            HDC target=BeginPaint(h,&ps);
            int width=ps.rcPaint.right-ps.rcPaint.left,height=ps.rcPaint.bottom-ps.rcPaint.top;
            if(canvas&&width>0&&height>0){
                {
                    Graphics frame(canvas);
                    bool wavesOnly=ps.rcPaint.top>=px(WaveTop)&&ps.rcPaint.bottom<=px(WaveBottom);
                    paint(frame,motion?(GetTickCount64()-started)/1000.:2.,wavesOnly);
                }
                Graphics output(target);
                Rect dirty(ps.rcPaint.left,ps.rcPaint.top,width,height);
                output.DrawImage(canvas,dirty,dirty.X,dirty.Y,width,height,UnitPixel);
            }
            EndPaint(h,&ps);return 0;
        }
        case WM_DRAWITEM:drawButton(*reinterpret_cast<DRAWITEMSTRUCT*>(l));return TRUE;
        case WM_COMMAND:
            if(HIWORD(w)!=BN_CLICKED||page==Installing)return 0;
            if(LOWORD(w)==Option && page==Welcome && !existingLink && !waiting){
                desktop=!desktop;
                shortcutLabel();return 0;
            }
            if(LOWORD(w)==Next){
                if(page==Welcome && (waiting||running())){
                    waiting=running();
                    labels();
                    // A check is never consent to update. First return to the
                    // welcome screen and let the user review the shortcut.
                    return 0;
                }
                launch=page==Finished;
                PostMessageW(proceed,BM_CLICK,0,0);
            }else if(LOWORD(w)==Cancel){
                launch=false;
                PostMessageW(page==Finished?proceed:cancel,BM_CLICK,0,0);
            }
            return 0;
        case WM_DESTROY: KillTimer(h,1);surface=nullptr; return 0;
    }
    return DefWindowProcW(h,msg,w,l);
}
HWND button(int id,int x,int y,int w,int h){
    auto b=CreateWindowExW(0,L"BUTTON",L"",WS_CHILD|BS_OWNERDRAW|WS_TABSTOP,
        px(x),px(y),px(w),px(h),surface,reinterpret_cast<HMENU>(INT_PTR(id)),instance,nullptr);
    if(b)SetWindowSubclass(b,keyProc,1,0);
    return b;
}
} // namespace
// The installer engine is 32-bit. The installed player is always native x64.
#define API extern "C" __declspec(dllexport) int __stdcall
#pragma comment(linker,"/EXPORT:OpenScene=_OpenScene@28")
#pragma comment(linker,"/EXPORT:PageScene=_PageScene@4")
#pragma comment(linker,"/EXPORT:AdvanceScene=_AdvanceScene@4")
#pragma comment(linker,"/EXPORT:ReadScene=_ReadScene@0")
#pragma comment(linker,"/EXPORT:EndScene=_EndScene@0")
API OpenScene(HWND owner,HWND next,HWND back,int russian,int updating,int shortcut,const wchar_t* build){
    HIGHCONTRASTW contrast={sizeof(HIGHCONTRASTW)};
    if(SystemParametersInfoW(SPI_GETHIGHCONTRAST,sizeof(contrast),&contrast,0)&&(contrast.dwFlags&HCF_HIGHCONTRASTON))return 0;
    BOOL animate=TRUE;
    SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION,0,&animate,0);
    motion=animate!=FALSE;
    GdiplusStartupInput input;
    if(GdiplusStartup(&token,&input,nullptr)!=Ok)return 0;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
        reinterpret_cast<LPCWSTR>(cls),&instance);
    WNDCLASSW wc={};
    wc.hInstance=instance;wc.lpszClassName=cls;wc.hCursor=LoadCursor(nullptr,IDC_ARROW);
    wc.lpfnWndProc=procedure;
    registered=RegisterClassW(&wc)!=0;
    if(!registered)return 0;
    RECT r;
    GetClientRect(owner,&r);
    s=std::min(r.right/float(W),r.bottom/float(H));
    canvas=new Bitmap(r.right,r.bottom,PixelFormat32bppPARGB);
    if(!canvas||canvas->GetLastStatus()!=Ok)return 0;
    ru=russian!=0;upgrade=updating!=0;desktop=(shortcut&1)!=0;existingLink=(shortcut&2)!=0;
    proceed=next;cancel=back;started=GetTickCount64();
    waiting=running();
    wcscpy_s(version,build);
    surface=CreateWindowExW(WS_EX_CONTROLPARENT,cls,L"Sona",WS_CHILD|WS_CLIPSIBLINGS|WS_CLIPCHILDREN,
        0,0,r.right,r.bottom,owner,nullptr,instance,nullptr);
    if(!surface)return 0;
    action=button(Next,126,345,292,60);
    option=button(Option,154,303,236,38);
    closeButton=button(Cancel,W-51,11,38,38);
    if(!action||!option||!closeButton)return 0;
    SetWindowRgn(owner,CreateRoundRectRgn(0,0,r.right+1,r.bottom+1,px(36),px(36)),TRUE);
    if(motion)SetTimer(surface,1,30,nullptr);
    return 1;
}
API PageScene(int number) {
    if(!surface)return 0;
    KillTimer(surface,2);
    if(number==-2){SetTimer(surface,2,450,nullptr);return 1;}
    page=static_cast<Page>(number);
    SetWindowPos(surface,HWND_TOP,0,0,0,0,SWP_NOACTIVATE|SWP_NOMOVE|SWP_NOSIZE|SWP_SHOWWINDOW);
    labels();
    if(page!=Installing)SetFocus(action);
    return 1;
}
API AdvanceScene(int value){
    if(surface && page==Installing && value!=progress){
        progress=std::clamp(value,0,1000);
        RedrawWindow(surface,nullptr,nullptr,RDW_INVALIDATE|RDW_UPDATENOW);
    }
    return 1;
}
API ReadScene(){return (desktop?1:0)|(launch?2:0);}
API EndScene(){
    if(surface){SetWindowRgn(GetParent(surface),nullptr,TRUE);DestroyWindow(surface);}
    delete canvas;canvas=nullptr;
    if(registered)UnregisterClassW(cls,instance);
    registered=false;
    if(token){GdiplusShutdown(token);token=0;}
    return 1;
}
