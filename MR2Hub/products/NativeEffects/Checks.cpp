#include "AEConfig.h"
#include "entry.h"
#include "AE_Effect.h"
#include <windows.h>
#include <cassert>
#include <cstdio>
#include <cstring>
#include <filesystem>

using Entry = PF_Err(*)(PF_Cmd, PF_InData*, PF_OutData*, PF_ParamDef*[], PF_LayerDef*, void*);
static PF_ParamDef params[6];
static int added;
static PF_Err add(PF_ProgPtr, PF_ParamIndex index, PF_ParamDefPtr def) {
    assert(index == -1 && added < 5);
    ++added;
    assert(def->uu.id == added);
    params[added] = *def;
    if (def->param_type == PF_Param_FLOAT_SLIDER)
        params[added].u.fs_d.value = def->u.fs_d.dephault;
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

int main(){
    for (bool pulse : {true,false}) {
        auto file = pulse ? "bin/MR2Pulse.aex" : "bin/MR2Duotone.aex";
        check<PF_Pixel8,255>(file,pulse);
        check<PF_Pixel16,32768>(file,pulse);
    }
}
