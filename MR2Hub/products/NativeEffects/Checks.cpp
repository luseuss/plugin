#include "AEConfig.h"
#include "entry.h"
#include "AE_Effect.h"
#include <windows.h>
#include <cassert>
#include <cstdio>
#include <cstring>
#include <filesystem>
#include <vector>

using Entry = PF_Err(*)(PF_Cmd, PF_InData*, PF_OutData*, PF_ParamDef*[], PF_LayerDef*, void*);
static PF_ParamDef params[24];
static int added;
static PF_Err add(PF_ProgPtr, PF_ParamIndex index, PF_ParamDefPtr def) {
    assert(index == -1 && added < 23);
    ++added;
    assert(def->uu.id>0 && def->uu.id<=23);
    params[def->uu.id] = *def;
    if (def->param_type == PF_Param_FLOAT_SLIDER)
        params[def->uu.id].u.fs_d.value = def->u.fs_d.dephault;
    return PF_Err_NONE;
}

template<typename Pixel, int peak>
static void check(const char* file, bool pulse) {
    const auto path = std::filesystem::absolute(file);
    auto dll = LoadLibraryW(path.c_str());
    assert(dll && FindResourceW(dll, MAKEINTRESOURCEW(16000), L"PiPL"));
    assert(GetProcAddress(dll, "PluginDataEntryFunction2"));
    auto fx = reinterpret_cast<Entry>(GetProcAddress(dll, "EffectMain"));
    assert(fx);
    PF_InData in{};
    PF_OutData out{};
    in.inter.add_param = add;
    in.time_scale = 1000;
    PF_ParamDef* p[6];
    for (int i=0; i<6; ++i) p[i] = &params[i];
    added = 0;
    assert(!fx(PF_Cmd_GLOBAL_SETUP,&in,&out,p,nullptr,nullptr));
    assert(out.my_version == 32769 && (out.out_flags & PF_OutFlag_DEEP_COLOR_AWARE));
    assert(bool(out.out_flags & PF_OutFlag_NON_PARAM_VARY) == pulse);
    assert(!fx(PF_Cmd_PARAMS_SETUP,&in,&out,p,nullptr,nullptr) && added == 5 && out.num_params == 6);
    Pixel src[2][5]{}, dst[2][6]{};
    src[0][0].alpha = peak;
    src[0][1] = {peak,peak,peak,peak};
    src[0][2] = {0,3,2,1};
    src[1][0] = {peak/2,peak/4,0,0};
    src[1][1] = {peak,peak/3,peak/4,peak/5};
    dst[0][4].alpha = 7;
    auto& input = params[0].u.ld;
    input.width = 4; input.height = 2;
    input.rowbytes = sizeof(src[0]);
    input.data = reinterpret_cast<PF_PixelPtr>(src);
    input.world_flags = peak == 255 ? 0 : PF_WorldFlag_DEEP;
    PF_LayerDef output = input;
    output.rowbytes = sizeof(dst[0]);
    output.data = reinterpret_cast<PF_PixelPtr>(dst);
    auto render = [&](int time){
        in.current_time = time;
        assert(!fx(PF_Cmd_RENDER,&in,&out,p,&output,nullptr));
        assert(dst[0][4].alpha == 7);
        assert(!memcmp(&src[0][2], &dst[0][2],sizeof(Pixel)));
        assert(dst[1][0].alpha == peak/2 && dst[1][0].red <= peak/2);
    };
    auto unchanged = [&](){
        for(int y=0; y<2; ++y) assert(!memcmp(src[y],dst[y],sizeof(Pixel)*4));
    };
    render(0);
    if(pulse){
        assert(dst[0][0].red == int(peak*0.4+0.5));
        assert(dst[0][1].green == peak);
        render(500); unchanged();
        render(-1000); assert(dst[0][0].red > 0);
        params[2].u.fs_d.value=120;
        render(250); unchanged();
        params[4].u.fs_d.value=50;
        render(250); assert(dst[0][0].red > 0);
    }else{
        assert(dst[0][0].red == int(peak*19.0/255+0.5));
        assert(dst[0][1].blue == int(peak*124.0/255+0.5));
        params[4].u.fs_d.value=100;
        render(0); assert(dst[0][0].red > peak/2);
    }
    params[1].u.fs_d.value=0;
    render(0); unchanged();
    FreeLibrary(dll);
    printf("PASS %s %d bpc\n",file,peak==255?8:16);
}

#pragma comment(lib,"user32.lib")
#pragma comment(lib,"gdi32.lib")

static int lookAction;
static void CALLBACK exerciseLook(HWND,UINT,UINT_PTR timer,DWORD){
    HWND h=FindWindowW(nullptr,L"MR2 Bokeh Overlay  /  Look");
    if(!h||GetWindowThreadProcessId(h,nullptr)!=GetCurrentThreadId()) return;
    KillTimer(nullptr,timer);
    assert(GetDlgItem(h,30) && GetDlgItem(h,109));
    // Draw each actual owner-drawn row to a memory DC, independently of desktop visibility.
    HWND list=GetDlgItem(h,10),view=GetDlgItem(h,30);
    assert(SendMessageW(list,LB_GETCOUNT,0,0)==6);
    RECT row{};SendMessageW(list,LB_GETITEMRECT,0,(LPARAM)&row);
    auto screen=GetDC(h),mem=CreateCompatibleDC(screen);
    auto bitmap=CreateCompatibleBitmap(screen,row.right,row.bottom);
    auto old=SelectObject(mem,bitmap);
    DRAWITEMSTRUCT d{};d.CtlType=ODT_LISTBOX;d.CtlID=10;d.hwndItem=list;d.rcItem=row;d.hDC=mem;
    unsigned signatures[6]{};
    for(int repeat=0;repeat<2;repeat++)for(UINT i=0;i<6;i++){
        d.itemID=i;
        SendMessageW(h,WM_DRAWITEM,10,(LPARAM)&d);
        unsigned hash=0,lit=0;
        for(int y=row.bottom/6;y<row.bottom*5/6;y++)for(int x=row.bottom/5;x<row.bottom*7/5;x++){
            auto c=GetPixel(mem,x,y);
            assert(c!=CLR_INVALID);
            if(c!=0 && c!=0x171717)lit++;
            hash=hash*31+c;
        }
        assert(lit>0);
        for(UINT j=0;j<i;j++)assert(signatures[j]!=hash);
        if(repeat)assert(signatures[i]==hash);
        signatures[i]=hash;
    }
    PatBlt(mem,0,0,row.right,row.bottom,WHITENESS);
    assert(SendMessageW(view,WM_ERASEBKGND,(WPARAM)mem,0));
    assert(GetPixel(mem,1,1)==RGB(255,255,255));
    SelectObject(mem,old);DeleteObject(bitmap);DeleteDC(mem);ReleaseDC(h,screen);
    printf("PASS Look six distinct cached thumbnails and no background erase\n");
    SendDlgItemMessageW(h,10,LB_SETCURSEL,2,0);
    SendMessageW(h,WM_COMMAND,MAKEWPARAM(10,LBN_SELCHANGE),(LPARAM)GetDlgItem(h,10));
    wchar_t v[32]{};
    GetDlgItemTextW(h,101,v,32);
    assert(wcstod(v,nullptr)==145);
    SetDlgItemTextW(h,101,L"174.5");
    RedrawWindow(h,nullptr,nullptr,RDW_INVALIDATE|RDW_ALLCHILDREN|RDW_UPDATENOW);
    SendMessageW(h,WM_COMMAND,lookAction,0);
}

enum class Kind { Atmosphere, Impact, Chromatic, Vignette, Overlay, Bokeh };

template<typename Pixel,int peak>
static void spatial(const char* file,Kind kind) {
    auto dll=LoadLibraryW(std::filesystem::absolute(file).c_str());
    assert(dll && FindResourceW(dll, MAKEINTRESOURCEW(16000), L"PiPL"));
    assert(GetProcAddress(dll,"PluginDataEntryFunction2"));
    auto fx=reinterpret_cast<Entry>(GetProcAddress(dll,"EffectMain"));
    assert(fx);
    PF_InData in{};
    PF_OutData out{};
    PF_ParamDef* p[24];
    const int order[]={0,10,23,11,1,2,3,4,5,6,12,13,14,15,16,17,18,8,9,19,20,7,21,22};
    for(int i=0;i<24;++i) p[i]=&params[kind==Kind::Overlay ? order[i] : i];
    added=0;
    in.inter.add_param=add;
    in.time_scale=1000;
    assert(!fx(PF_Cmd_GLOBAL_SETUP,&in,&out,p,nullptr,nullptr));
    assert(out.my_version==(kind==Kind::Overlay ? 100353 : 32769) && (out.out_flags & PF_OutFlag_DEEP_COLOR_AWARE));
    assert(!(out.out_flags & PF_OutFlag_PIX_INDEPENDENT));
    assert(bool(out.out_flags & PF_OutFlag_NON_PARAM_VARY)==(kind==Kind::Atmosphere || kind==Kind::Impact || kind==Kind::Overlay));
    const int knobCount = kind == Kind::Overlay ? 23 : kind == Kind::Vignette ? 7 : 6;
    assert(!fx(PF_Cmd_PARAMS_SETUP,&in,&out,p,nullptr,nullptr) && added==knobCount && out.num_params==knobCount+1);
    constexpr int W=129,H=73;
    Pixel src[H][W+2]{}, dst[H][W+3]{};
    for(int y=0;y<H;y++) for(int x=0;x<W;x++){
        auto& a=src[y][x];
        a.alpha=peak;
        a.red=a.green=a.blue=peak*x/(W-1);
    }
    src[0][0]={0,0,0,0};
    src[1][1]={peak/2,peak/4,peak/4,peak/4};
    auto& input=params[0].u.ld;
    input.width=W; input.height=H; input.rowbytes=sizeof(src[0]);
    input.world_flags=peak==255?0:PF_WorldFlag_DEEP;
    input.data=reinterpret_cast<PF_PixelPtr>(src);
    PF_LayerDef output=input;
    output.rowbytes=sizeof(dst[0]);
    output.data=reinterpret_cast<PF_PixelPtr>(dst);
    dst[0][W].alpha=17;
    auto render=[&](int ms){
        in.current_time=ms;
        assert(!fx(PF_Cmd_RENDER,&in,&out,p,&output,nullptr));
        assert(dst[0][W].alpha==17);
        for(int y=0;y<H;y++) for(int x=0;x<W;x++){
            const auto a=dst[y][x];
            if(kind!=Kind::Impact && kind!=Kind::Overlay) assert(a.alpha==src[y][x].alpha);
            assert(a.red<=a.alpha && a.green<=a.alpha && a.blue<=a.alpha);
        }
    };
    const auto same=[&](){
        for(int y=0;y<H;y++) if(memcmp(src[y],dst[y],W*sizeof(Pixel))) return false;
        return true;
    };
    auto set=[&](int id,double v){params[id].u.fs_d.value=v;};
    if (kind == Kind::Overlay) {
        for (int i=1;i<=23;i++) assert(p[i]->uu.id==order[i]);
        params[6].u.cd.value=params[6].u.cd.dephault;
        params[21].u.pd.value=2;
        if(getenv("MR2_TEST_LOOK")){
            PF_UserChangedParamExtra change{};
            change.param_index=2;
            assert(p[2]->param_type==PF_Param_BUTTON);
            for(int action:{IDCANCEL,IDOK}){
                lookAction=action;
                assert(SetTimer(nullptr,0,250,exerciseLook));
                assert(!fx(PF_Cmd_USER_CHANGED_PARAM,&in,&out,p,nullptr,&change));
                assert(params[2].u.fs_d.value==(action==IDCANCEL?95.:174.5));
            }
            printf("PASS Look cancel/apply %d bpc\n",peak==255?8:16);
            added=0;
            assert(!fx(PF_Cmd_PARAMS_SETUP,&in,&out,p,nullptr,nullptr));
            params[6].u.cd.value=params[6].u.cd.dephault;
            params[21].u.pd.value=2;
        }
    }
    render(0); assert(!same());
    if (kind == Kind::Overlay) {
        set(2,9);
        params[6].u.cd.value={255,255,180,0};
        render(0);
        bool brighter=false;
        for(int y=0;y<H;y++) for(int x=0;x<W;x++){
            assert(dst[y][x].blue==src[y][x].blue);
            brighter |= dst[y][x].red>src[y][x].red;
        }
        assert(brighter);
        params[7].u.bd.value=1;
        render(0);
        int lit=0;
        for(auto& row:dst) for(int x=0;x<W;x++) lit+=row[x].alpha>0;
        assert(lit>0 && lit<W*H);
        Pixel copy[H][W+3];
        memcpy(copy,dst,sizeof(dst));
        render(1000);
        assert(!memcmp(copy,dst,sizeof(dst)));
        assert(params[8].u.fs_d.value==0 && params[9].u.fs_d.value==.25);
        set(8,100);
        render(1000); assert(memcmp(copy,dst,sizeof(dst)));
        memcpy(copy,dst,sizeof(dst));
        render(2000); assert(memcmp(copy,dst,sizeof(dst)));
        render(5000); assert(!memcmp(copy,dst,sizeof(dst)));
        set(9,.5);
        render(500); assert(!memcmp(copy,dst,sizeof(dst)));
        render(-1500); assert(!memcmp(copy,dst,sizeof(dst)));
        set(8,0); render(0);
        memcpy(copy,dst,sizeof(dst));
        set(5,17); render(0);
        assert(memcmp(copy,dst,sizeof(dst)));
        params[7].u.bd.value=0;
        set(3,0); render(0); assert(same());
        set(3,28);
        set(14,28); set(15,15); set(16,.25);
        render(0); memcpy(copy,dst,sizeof(dst));
        render(1000); assert(memcmp(copy,dst,sizeof(dst)));
        render(4000); assert(!memcmp(copy,dst,sizeof(dst)));
        PF_UserChangedParamExtra change{};
        change.param_index=1;
        for(int preset=2;preset<=6;++preset){
            params[10].u.pd.value=preset;
            assert(!fx(PF_Cmd_USER_CHANGED_PARAM,&in,&out,p,nullptr,&change));
            assert(params[10].u.pd.value==1 && params[14].u.fs_d.value>0);
            assert(params[5].u.fs_d.value==17 && params[21].u.pd.value==2);
            for(int only=0;only<=1;++only){
                params[7].u.bd.value=only;
                render(731); memcpy(copy,dst,sizeof(dst));
                params[21].u.pd.value=3;
                in.current_time=731;
                const auto err=fx(PF_Cmd_RENDER,&in,&out,p,&output,nullptr);
                if(err){
                    fprintf(stderr,"CUDA unavailable: %d\n",int(err));
                    assert(!getenv("MR2_REQUIRE_CUDA"));
                    params[21].u.pd.value=1;
                    render(731);
                }
                assert(!memcmp(copy,dst,sizeof(dst)));
                params[21].u.pd.value=2;
            }
        }
        params[7].u.bd.value=0;
        if(getenv("MR2_REQUIRE_CUDA")){
            constexpr int frame=1920*1080;
            std::vector<Pixel> black(frame),cpu(frame),gpu(frame);
            auto big=input;
            big.width=1920; big.height=1080; big.rowbytes=1920*sizeof(Pixel);
            big.data=reinterpret_cast<PF_PixelPtr>(black.data());
            auto saved=input;
            input=big;
            big.data=reinterpret_cast<PF_PixelPtr>(cpu.data());
            assert(!fx(PF_Cmd_RENDER,&in,&out,p,&big,nullptr));
            params[21].u.pd.value=3;
            big.data=reinterpret_cast<PF_PixelPtr>(gpu.data());
            assert(!fx(PF_Cmd_RENDER,&in,&out,p,&big,nullptr));
            assert(!memcmp(cpu.data(),gpu.data(),frame*sizeof(Pixel)));
            assert(memcmp(cpu.data(),black.data(),frame*sizeof(Pixel)));
            printf("PASS CUDA only vs CPU 1920x1080 %d bpc\n",peak==255?8:16);
            input=saved;
            params[21].u.pd.value=2;
        }
    }else if (kind == Kind::Bokeh) {
        set(2, 0);
        render(0);
        assert(same());
        for (auto& row : src)
            for (auto& pixel : row) pixel = {peak, 0, 0, 0};
        src[36][64].red = peak;
        set(2, 8);
        render(0);
        const int center = dst[36][64].red;
        assert(center > peak / 5 && dst[36][72].red == center);
        assert(dst[44][64].red == center && dst[45][64].red == 0);
        assert(dst[36][73].red == 0 && dst[36][64].blue == 0);
        set(6, 100);
        render(0);
        assert(dst[36][72].red == 0 && dst[36][70].red > 0);
        set(6, 0);
        set(5, 200);
        render(0);
        assert(dst[36][80].red > 0 && dst[36][81].red == 0);
        set(4, 0);
        render(0);
        assert(dst[36][64].red < center);
    }else if(kind==Kind::Atmosphere){
        assert(dst[30][40].red>src[30][40].red);
        Pixel held[H][W+3];
        memcpy(held,dst,sizeof(dst));
        render(1200); assert(memcmp(held,dst,sizeof(dst)));
        render(0); assert(!memcmp(held,dst,sizeof(dst)));
        set(2,0); render(0); assert(!same());
        set(3,0); render(0); assert(same());
    }else if(kind==Kind::Impact){
        set(2,0.5); set(3,1); set(5,0);
        render(499); assert(same());
        render(500); assert(dst[32][64].red==src[32][32].red);
        assert(dst[32][0].red==src[32][32].red);
        render(1499); assert(std::abs(int(dst[32][64].red)-int(src[32][64].red))<=1);
        render(1500); assert(same());
        set(2,0);
    }else if(kind==Kind::Chromatic){
        set(3,0); render(0);
        assert(dst[32][64].red==src[32][58].red && dst[32][64].blue==src[32][70].blue);
        assert(dst[32][64].green==src[32][64].green);
        set(3,100); render(0);
        assert(!memcmp(&dst[36][64],&src[36][64],sizeof(Pixel)));
        set(6,0); render(0); assert(same()); set(6,100);
    }else{
        assert(dst[36][64].red == src[36][64].red);
        assert(dst[36][128].red < src[36][128].red);
        set(1,100); set(3,0); set(5,100);
        params[7].u.cd.value = {255,255,0,0};
        render(0);
        assert(dst[36][128].blue == peak);
        assert(dst[36][64].red == peak && dst[36][64].green == 0);
        assert(dst[1][1].red == peak/2);
        set(4,400);
        render(0);
        assert(dst[36][64].red == src[36][64].red);
    }
    set(1,0); render(0); assert(same());
    input.width=input.height=output.width=output.height=1;
    set(1,70); in.current_time=0;
    assert(!fx(PF_Cmd_RENDER,&in,&out,p,&output,nullptr));
    FreeLibrary(dll);
    printf("PASS %s %d bpc\n",file,peak==255?8:16);
}

int main(){
    spatial<PF_Pixel8,255>("bin/MR2BokehOverlay.aex", Kind::Overlay);
    spatial<PF_Pixel16,32768>("bin/MR2BokehOverlay.aex", Kind::Overlay);
    for(auto kind:{Kind::Atmosphere,Kind::Impact,Kind::Chromatic}){
        const char* file=kind==Kind::Atmosphere?"bin/MR2Atmosphere.aex":
            kind==Kind::Impact?"bin/MR2ImpactShake.aex":"bin/MR2Chromatic.aex";
        spatial<PF_Pixel8,255>(file,kind);
        spatial<PF_Pixel16,32768>(file,kind);
    }
    for (bool pulse : {true,false}) {
        auto file = pulse ? "bin/MR2Pulse.aex" : "bin/MR2Duotone.aex";
        check<PF_Pixel8,255>(file,pulse);
        check<PF_Pixel16,32768>(file,pulse);
    }
    spatial<PF_Pixel8,255>("bin/MR2Vignette.aex", Kind::Vignette);
    spatial<PF_Pixel16,32768>("bin/MR2Vignette.aex", Kind::Vignette);
    spatial<PF_Pixel8,255>("bin/MR2Bokeh.aex", Kind::Bokeh);
    spatial<PF_Pixel16,32768>("bin/MR2Bokeh.aex", Kind::Bokeh);
}
