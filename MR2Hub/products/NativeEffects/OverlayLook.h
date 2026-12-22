#pragma once
#include <commdlg.h>
#include <commctrl.h>
#include <string>
#include <memory>
#include <cwchar>
#pragma comment(lib,"user32.lib")
#pragma comment(lib,"gdi32.lib")
#pragma comment(lib,"advapi32.lib")
#pragma comment(lib,"comdlg32.lib")
#pragma comment(lib,"comctl32.lib")

// Modal editor owned by the invoking effect. Never retain AE pointers after the callback.
namespace OverlayEditor {
constexpr int keys[]={Opacity,Size,Lights,Softness,Seed,DriftX,DriftY,DriftSpeed,BreathAmount,BreathSpeed};
constexpr double lo[]={0,1,0,0,0,0,0,-5,0,.01};
constexpr double hi[]={100,1500,300,100,99999,4000,4000,5,100,5};
constexpr double ranges[]={100,300,100,100,999,500,500,1,100,1};
constexpr int precision[]={1,1,0,1,0,1,1,3,1,2};
const wchar_t* const labels[]={L"Opacity (%)",L"Radius (px)",L"Lights",L"Softness (%)",L"Seed",
    L"Horizontal (px)",L"Vertical (px)",L"Orbit (Hz)",L"Amount (%)",L"Speed (Hz)"};
const wchar_t* const factory[]={L"Current",L"Golden Dust",L"Ocean Drift",L"Rose Glow",L"Fireflies",L"City Lights"};
constexpr wchar_t storeKey[]=LR"(Software\MR2\BokehOverlay\LooksV1)";
struct Settings {
    double v[10];
    PF_Pixel8 color;
    int only,engine;
    bool valid() const {
        for(int i=0;i<10;i++) if(!std::isfinite(v[i])||v[i]<lo[i]||v[i]>hi[i])return false;
        return only>=0 && only<=1 && engine>=1 && engine<=3;
    }
    void read(PF_ParamDef* p[]){
        for(int i=0;i<10;i++)v[i]=p[keys[i]]->u.fs_d.value;
        color=p[Tint]->u.cd.value;
        only=p[Only]->u.bd.value!=0;
        engine=p[Engine]->u.pd.value;
    }
    void write(PF_ParamDef* p[]) const {
        for(int i=0;i<10;i++){
            auto d=p[keys[i]];
            if(d->u.fs_d.value!=v[i]){
                d->u.fs_d.value=v[i]; d->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
            }
        }
        auto c=p[Tint]->u.cd.value;
        if(c.red!=color.red||c.green!=color.green||c.blue!=color.blue){
            p[Tint]->u.cd.value=color;p[Tint]->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
        }
        if(p[Only]->u.bd.value!=only){
            p[Only]->u.bd.value=only;p[Only]->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
        }
        if(p[Engine]->u.pd.value!=engine){
            p[Engine]->u.pd.value=engine;p[Engine]->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
        }
    }
};
struct Dialog {
    HWND win=nullptr;
    HFONT font=nullptr;
    HBRUSH bg=CreateSolidBrush(0x202020),edit=CreateSolidBrush(0x141414);
    Settings original{},s{};
    PF_ParamDef defs[Count]{};
    PF_ParamDef* p[Count]{};
    PF_InData input{};
    int width=1920,height=1080;
    double scale=1,seconds=0;
    ULONGLONG last=0;
    bool playing=true,updating=false;
    std::vector<PF_Pixel8> pixels;
    std::vector<DWORD> dib;
    std::vector<Settings> saved;
    std::vector<std::vector<DWORD>> thumbs;
    int thumbSeed=-1;
    static LRESULT CALLBACK previewProc(HWND child,UINT msg,WPARAM wp,LPARAM lp,UINT_PTR,DWORD_PTR){
        // Every preview draw covers the entire client rect, including the matte.
        if(msg==WM_ERASEBKGND)return 1;
        return DefSubclassProc(child,msg,wp,lp);
    }
    ~Dialog(){DeleteObject(font);DeleteObject(bg);DeleteObject(edit);}
    int px(int n)const{return int(n*scale+.5);}
    HWND item(int id)const{return GetDlgItem(win,id);}
    HWND add(int id,const wchar_t* cls,const wchar_t* text,int x,int y,int w,int h,DWORD style=0){
        HWND child=CreateWindowExW(0,cls,text,WS_CHILD|WS_VISIBLE|style,px(x),px(y),px(w),px(h),
            win,(HMENU)(INT_PTR)id,GetModuleHandleW(nullptr),nullptr);
        if(!child)throw 1;
        SendMessageW(child,WM_SETFONT,(WPARAM)font,TRUE);
        return child;
    }
    void label(const wchar_t* text,int x,int y,int w){
        add(-1,L"STATIC",text,x,y,w,21,SS_CENTERIMAGE|SS_NOPREFIX);
    }
    void button(int id,const wchar_t* text,int x,int y,int w){
        add(id,L"BUTTON",text,x,y,w,26,WS_TABSTOP|BS_OWNERDRAW);
    }
    void syncThumbSeed(){
        if(thumbSeed!=int(s.v[4])){
            thumbSeed=int(s.v[4]);
            for(size_t j=1;j<6&&j<thumbs.size();j++)thumbs[j].clear();
            InvalidateRect(item(10),nullptr,FALSE);
        }
    }
    void display(int i){
        if(i==4)syncThumbSeed();
        wchar_t str[40];swprintf_s(str,L"%.*f",precision[i],s.v[i]);
        updating=true;SetDlgItemTextW(win,100+i,str);updating=false;
        InvalidateRect(item(200+i),nullptr,FALSE);
    }
    void refresh(){
        for(int i=0;i<10;i++)display(i);
        SetDlgItemTextW(win,32,s.only?L"Lights Only: On":L"Lights Only: Off");
        SetDlgItemTextW(win,33,s.engine==1?L"Renderer: Auto":s.engine==2?L"Renderer: CPU":L"Renderer: CUDA only");
        InvalidateRect(item(31),nullptr,FALSE);
        InvalidateRect(item(30),nullptr,FALSE);
    }
    Settings presetSettings(int index){
        if(!index)return original;
        if(index>=6)return saved.at(index-6);
        s.write(p);
        p[Preset]->u.pd.value=index+1;
        PF_UserChangedParamExtra event{};event.param_index=Preset;
        applyLook(p,&event);
        Settings data{};data.read(p);return data;
    }
    void select(int index){
        if(index<0)return;
        s=presetSettings(index);
        refresh();
    }
    void loadSaved(){
        HKEY key;
        if(RegOpenKeyExW(HKEY_CURRENT_USER,storeKey,0,KEY_QUERY_VALUE,&key)!=ERROR_SUCCESS)return;
        for(DWORD i=0;i<512;i++){
            wchar_t name[64];DWORD len=64,type=0,size=sizeof(Settings);Settings data{};
            auto result=RegEnumValueW(key,i,name,&len,nullptr,&type,(BYTE*)&data,&size);
            if(result==ERROR_NO_MORE_ITEMS)break;
            if(result==ERROR_SUCCESS&&type==REG_BINARY&&size==sizeof(data)&&data.valid()){
                saved.push_back(data);SendMessageW(item(11),LB_ADDSTRING,0,(LPARAM)name);
            }
        }
        RegCloseKey(key);
    }
    void save(){
        wchar_t name[64]{};GetDlgItemTextW(win,12,name,64);
        if(!*name||saved.size()>=512||SendMessageW(item(11),LB_FINDSTRINGEXACT,-1,(LPARAM)name)!=LB_ERR){
            MessageBoxW(win,L"Enter a new preset name (up to 512 presets).",L"MR2 Bokeh Overlay",MB_OK);return;
        }
        if(RegSetKeyValueW(HKEY_CURRENT_USER,storeKey,name,REG_BINARY,&s,sizeof(s))!=ERROR_SUCCESS){
            MessageBoxW(win,L"Unable to save preset.",L"MR2 Bokeh Overlay",MB_OK);return;
        }
        saved.push_back(s);
        auto pos=SendMessageW(item(11),LB_ADDSTRING,0,(LPARAM)name);
        SendMessageW(item(11),LB_SETCURSEL,pos,0);SendMessageW(item(10),LB_SETCURSEL,-1,0);
        SetDlgItemTextW(win,12,L"");
    }
    static LRESULT CALLBACK drag(HWND h,UINT msg,WPARAM wp,LPARAM lp,UINT_PTR id,DWORD_PTR ref){
        auto self=(Dialog*)ref;
        if(msg==WM_LBUTTONDOWN)SetCapture(h);
        if(msg==WM_LBUTTONDOWN||(msg==WM_MOUSEMOVE&&GetCapture()==h)){
            RECT r;GetClientRect(h,&r);
            double f=std::clamp(double(short(LOWORD(lp)))/std::max(1L,r.right),0.,1.);
            double min=lo[id]<0?-ranges[id]:lo[id],unit=std::pow(10.,precision[id]);
            self->s.v[id]=std::round((min+(ranges[id]-min)*f)*unit)/unit;
            self->display(int(id));InvalidateRect(self->item(30),nullptr,FALSE);
            return 0;
        }
        if(msg==WM_LBUTTONUP&&GetCapture()==h)ReleaseCapture();
        return DefSubclassProc(h,msg,wp,lp);
    }
    void init(){
        RECT work{};MONITORINFO info{sizeof(info)};
        GetMonitorInfoW(MonitorFromWindow(win,MONITOR_DEFAULTTONEAREST),&info);work=info.rcWork;
        HDC dc=GetDC(win);
        scale=std::min({GetDeviceCaps(dc,LOGPIXELSX)/96.,(work.right-work.left-32)/1060.,(work.bottom-work.top-68)/570.});
        ReleaseDC(win,dc);
        RECT rect{0,0,px(1060),px(570)};
        AdjustWindowRectEx(&rect,GetWindowLongW(win,GWL_STYLE),FALSE,GetWindowLongW(win,GWL_EXSTYLE));
        int w=rect.right-rect.left,h=rect.bottom-rect.top;
        SetWindowPos(win,nullptr,(work.left+work.right-w)/2,(work.top+work.bottom-h)/2,w,h,SWP_NOZORDER);
        SetWindowTextW(win,L"MR2 Bokeh Overlay  /  Look");
        font=CreateFontW(-px(14),0,0,0,400,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
        label(L"PRESETS",14,12,160);
        constexpr DWORD listStyle=LBS_NOTIFY|LBS_HASSTRINGS|LBS_OWNERDRAWFIXED|LBS_NOINTEGRALHEIGHT|WS_VSCROLL|WS_TABSTOP;
        add(10,L"LISTBOX",L"",14,42,172,282,listStyle);
        for(auto name:factory)SendMessageW(item(10),LB_ADDSTRING,0,(LPARAM)name);
        SendMessageW(item(10),LB_SETCURSEL,0,0);
        label(L"MY PRESETS",14,326,165);
        add(11,L"LISTBOX",L"",14,352,172,110,listStyle);
        loadSaved();
        add(12,L"EDIT",L"",14,474,172,24,WS_TABSTOP|ES_AUTOHSCROLL|WS_BORDER);
        SendMessageW(item(12),EM_SETLIMITTEXT,42,0);
        button(13,L"Save preset",14,508,172);
        label(L"PREVIEW",204,12,160);
        auto viewer=add(30,L"STATIC",L"",204,42,548,456,SS_OWNERDRAW);
        if(!SetWindowSubclass(viewer,previewProc,1,0))throw 1;
        button(34,L"Pause",204,508,90);button(35,L"Restart",303,508,90);
        label(L"LIGHT & SHAPE",770,12,240);
        label(L"MOTION",770,227,240);label(L"BREATHING",770,351,240);
        for(int i=0;i<10;i++){
            int y=i<5?42+30*i:i<8?254+30*(i-5):378+30*(i-8);
            label(labels[i],770,y,102);
            auto slider=add(200+i,L"STATIC",L"",876,y,98,22,SS_NOTIFY|SS_OWNERDRAW);
            SetWindowSubclass(slider,drag,i,(DWORD_PTR)this);
            add(100+i,L"EDIT",L"",982,y,64,22,WS_TABSTOP|ES_RIGHT|ES_AUTOHSCROLL);
        }
        label(L"Light Color",770,192,100);button(31,L"",876,190,170);
        button(32,L"",770,441,276);button(33,L"",770,474,276);
        button(IDCANCEL,L"Cancel",770,526,132);button(IDOK,L"Apply",914,526,132);
        refresh();last=GetTickCount64();SetTimer(win,1,40,nullptr);
    }
    void renderPixels(const Settings& data,int w,int h,int fullW,int fullH,double time){
        pixels.resize(w*h);
        auto& layer=defs[Source].u.ld;
        layer.width=w;layer.height=h;layer.rowbytes=sizeof(PF_Pixel8)*w;layer.data=pixels.data();
        input.downsample_x.num=w;input.downsample_x.den=fullW;
        input.downsample_y.num=h;input.downsample_y.den=fullH;
        input.time_scale=1000;input.current_time=A_long(time*1000);
        data.write(p);
        defs[Only].u.bd.value=1;
        render<PF_Pixel8>(&input,p,&layer,true);
        defs[Only].u.bd.value=data.only;
    }
    static void blit(HDC dc,RECT target,const DWORD* bits,int w,int h){
        BITMAPINFO bi{};auto& b=bi.bmiHeader;
        b.biSize=sizeof(b);b.biWidth=w;b.biHeight=-h;b.biPlanes=1;b.biBitCount=32;b.biCompression=BI_RGB;
        StretchDIBits(dc,target.left,target.top,target.right-target.left,target.bottom-target.top,
            0,0,w,h,bits,&bi,DIB_RGB_COLORS,SRCCOPY);
    }
    void preview(HDC dc,RECT area){
        // Compose the full frame off screen. Never clear the visible DC between frames.
        const double scaleToBuffer=std::min({1.,640./area.right,520./area.bottom});
        int bw=std::max(1,int(area.right*scaleToBuffer)),bh=std::max(1,int(area.bottom*scaleToBuffer));
        const double q=std::min(double(bw)/width,double(bh)/height);
        int w=std::max(1,int(width*q)),h=std::max(1,int(height*q));
        renderPixels(s,w,h,width,height,seconds);
        dib.assign(bw*bh,0x141414);
        for(int y=0;y<h;y++){
            auto row=dib.data()+((bh-h)/2+y)*bw+(bw-w)/2;
            for(int x=0;x<w;x++){
                auto a=pixels[y*w+x];
                int grid=s.only?(((x/10+y/10)&1)?48:35)*(255-a.alpha)/255:0;
                row[x]=((a.red+grid)<<16)|((a.green+grid)<<8)|(a.blue+grid);
            }
        }
        blit(dc,area,dib.data(),bw,bh);
    }
    void thumbnail(HDC dc,RECT row,int index){
        // Fixed reference composition and time; cache only the visible rows on demand.
        if(index<0||size_t(index)>=6+saved.size())return;
        if(thumbs.size()<=size_t(index))thumbs.resize(index+1);
        auto& bits=thumbs[index];
        constexpr int tw=64,th=36;
        if(bits.empty()){
            auto data=presetSettings(index);
            renderPixels(data,tw*3,th*3,1920,1080,1.25);
            bits.resize(tw*th);
            for(int y=0;y<th;y++)for(int x=0;x<tw;x++){
                unsigned red=0,green=0,blue=0;
                for(int j=0;j<3;j++)for(int k=0;k<3;k++){
                    auto a=pixels[(3*y+j)*3*tw+3*x+k];
                    red+=a.red;green+=a.green;blue+=a.blue;
                }
                bits[y*tw+x]=((red/9)<<16)|((green/9)<<8)|(blue/9);
            }
        }
        int l=row.left+px(5),t=row.top+(row.bottom-row.top-px(th))/2;
        blit(dc,{l,t,l+px(tw),t+px(th)},bits.data(),tw,th);
    }
    void draw(DRAWITEMSTRUCT& d){
        int id=d.CtlID;auto r=d.rcItem;auto dc=d.hDC;
        if(id==30){preview(dc,r);return;}
        auto fill=[&](RECT box,COLORREF c){
            SetDCBrushColor(dc,c);FillRect(dc,&box,(HBRUSH)GetStockObject(DC_BRUSH));
        };
        if(id>=200&&id<210){
            int i=id-200;fill(r,0x202020);
            double min=lo[i]<0?-ranges[i]:lo[i];
            int x=int((r.right-5)*std::clamp((s.v[i]-min)/(ranges[i]-min),0.,1.));
            int y=r.bottom/2;fill({0,y-1,r.right,y+2},0x515151);
            fill({x,y-px(6),x+5,y+px(6)},0xbcbcbc);return;
        }
        if(id==31){fill(r,RGB(s.color.red,s.color.green,s.color.blue));return;}
        wchar_t str[128]{};
        bool list=id==10||id==11;
        fill(r,(d.itemState&ODS_SELECTED)?RGB(56,83,108):list?0x171717:id==IDOK?RGB(47,98,145):0x383838);
        if(list){
            if(d.itemID==UINT(-1))return;
            thumbnail(dc,r,int(d.itemID)+(id==11?6:0));
            SendMessageW(d.hwndItem,LB_GETTEXT,d.itemID,(LPARAM)str);r.left+=px(75);
        }else GetWindowTextW(d.hwndItem,str,128);
        SetBkMode(dc,TRANSPARENT);SetTextColor(dc,0xe4e4e4);
        DrawTextW(dc,str,-1,&r,DT_SINGLELINE|DT_VCENTER|DT_NOPREFIX|DT_END_ELLIPSIS|(list?DT_LEFT:DT_CENTER));
        if(d.itemState&ODS_FOCUS)DrawFocusRect(dc,&r);
    }
    void command(int id,int event){
        if(id==IDOK||id==IDCANCEL){EndDialog(win,id);return;}
        if((id==10||id==11)&&event==LBN_SELCHANGE){
            int index=int(SendMessageW(item(id),LB_GETCURSEL,0,0));
            if(index<0)return;
            SendMessageW(item(id==10?11:10),LB_SETCURSEL,-1,0);
            select(index+(id==11?6:0));
        }else if(id==13)save();
        else if(id==31){
            CHOOSECOLORW cc{};COLORREF custom[16]{};
            cc.lStructSize=sizeof(cc);cc.hwndOwner=win;cc.lpCustColors=custom;
            cc.Flags=CC_RGBINIT|CC_FULLOPEN;cc.rgbResult=RGB(s.color.red,s.color.green,s.color.blue);
            if(ChooseColorW(&cc)){
                s.color={255,GetRValue(cc.rgbResult),GetGValue(cc.rgbResult),GetBValue(cc.rgbResult)};refresh();
            }
        }else if(id==32){s.only=!s.only;refresh();}
        else if(id==33){s.engine=s.engine%3+1;refresh();}
        else if(id==34){playing=!playing;SetDlgItemTextW(win,34,playing?L"Pause":L"Play");}
        else if(id==35){seconds=0;InvalidateRect(item(30),nullptr,FALSE);}
        else if(id>=100&&id<110&&!updating){
            int i=id-100;
            if(event==EN_KILLFOCUS)display(i);
            if(event!=EN_CHANGE)return;
            wchar_t buf[48],*end=nullptr;
            GetDlgItemTextW(win,id,buf,48);
            double v=wcstod(buf,&end);
            if(end==buf||*end||!std::isfinite(v)||v<lo[i]||v>hi[i])return;
            double unit=std::pow(10.,precision[i]);s.v[i]=std::round(v*unit)/unit;
            if(i==4)syncThumbSeed();
            InvalidateRect(item(200+i),nullptr,FALSE);InvalidateRect(item(30),nullptr,FALSE);
        }
    }
    static INT_PTR CALLBACK proc(HWND h,UINT msg,WPARAM wp,LPARAM lp){
        auto self=(Dialog*)GetWindowLongPtrW(h,DWLP_USER);
        try{
            if(msg==WM_INITDIALOG){
                self=(Dialog*)lp;self->win=h;SetWindowLongPtrW(h,DWLP_USER,lp);self->init();return TRUE;
            }
            if(!self)return FALSE;
            switch(msg){
            case WM_CLOSE:EndDialog(h,IDCANCEL);return TRUE;
            case WM_COMMAND:self->command(LOWORD(wp),HIWORD(wp));return TRUE;
            case WM_TIMER:{
                auto now=GetTickCount64();
                if(self->playing){
                    self->seconds+=(now-self->last)*.001;
                    InvalidateRect(self->item(30),nullptr,FALSE);
                }
                self->last=now;return TRUE;
            }
            case WM_MEASUREITEM:((MEASUREITEMSTRUCT*)lp)->itemHeight=self->px(46);return TRUE;
            case WM_DRAWITEM:self->draw(*(DRAWITEMSTRUCT*)lp);return TRUE;
            case WM_CTLCOLORLISTBOX:case WM_CTLCOLOREDIT:case WM_CTLCOLORSTATIC:case WM_CTLCOLORDLG:{
                bool dark=msg==WM_CTLCOLOREDIT||msg==WM_CTLCOLORLISTBOX;
                SetBkColor((HDC)wp,dark?0x141414:0x202020);
                SetTextColor((HDC)wp,msg==WM_CTLCOLOREDIT?RGB(109,183,249):0xd8d8d8);
                return (INT_PTR)(dark?self->edit:self->bg);
            }
            }
        }catch(...){EndDialog(h,-1);return TRUE;}
        return FALSE;
    }
};
}
static PF_Err openOverlayLook(PF_InData* in,PF_ParamDef* params[]){
    if(!in||!params)return PF_Err_BAD_CALLBACK_PARAM;
    try{
        auto d=std::make_unique<OverlayEditor::Dialog>();
        for(int i=0;i<Count;i++)d->p[i]=&d->defs[i];
        d->original.read(params);d->s=d->original;
        if(in->width>0&&in->height>0){d->width=in->width;d->height=in->height;}
        d->seconds=in->time_scale?double(in->current_time)/in->time_scale:0;
        struct alignas(4) { DLGTEMPLATE dlg;WORD menu,cls,title; } layout{};
        layout.dlg.style=WS_POPUP|WS_CLIPCHILDREN|WS_CAPTION|WS_SYSMENU|DS_MODALFRAME|DS_CENTER;
        layout.dlg.cx=400;layout.dlg.cy=250;
        auto result=DialogBoxIndirectParamW(GetModuleHandleW(nullptr),&layout.dlg,GetActiveWindow(),
            OverlayEditor::Dialog::proc,(LPARAM)d.get());
        if(result==-1)return PF_Err_INTERNAL_STRUCT_DAMAGED;
        if(result==IDOK)d->s.write(params);
        return PF_Err_NONE;
    }catch(...){return PF_Err_OUT_OF_MEMORY;}
}
