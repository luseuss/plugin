#pragma once
#include "OverlayCuda.h"
// Index order follows the UI. Disk IDs 1..9 stay compatible with 0.1.1.
enum { Source, Preset, OpenLook, LookGroup, Opacity, Size, Lights, Softness, Seed, Tint, LookEnd,
    MotionGroup, DriftX, DriftY, DriftSpeed, MotionEnd, PulseGroup, BreathAmount,
    BreathSpeed, PulseEnd, OutputGroup, Only, Engine, OutputEnd, Count };

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def{};
    PF_ADD_POPUPX("Load Preset",6,1,"Custom|Golden Dust|Ocean Drift|Rose Glow|Fireflies|City Lights",
        PF_ParamFlag_SUPERVISE | PF_ParamFlag_CANNOT_TIME_VARY,10);
    PF_ADD_BUTTON("Look","Look...",0,PF_ParamFlag_SUPERVISE | PF_ParamFlag_CANNOT_TIME_VARY,23);
    AEFX_CLR_STRUCT(def);
    PF_ADD_TOPIC("Light & Shape",11);
    PF_ADD_FLOAT_SLIDERX("Opacity (%)",0,100,0,100,45,1,0,0,1);
    PF_ADD_FLOAT_SLIDERX("Radius (px)",1,1500,1,300,95,1,0,0,2);
    PF_ADD_FLOAT_SLIDERX("Lights",0,300,0,100,28,0,0,0,3);
    PF_ADD_FLOAT_SLIDERX("Softness (%)",0,100,0,100,35,1,0,0,4);
    PF_ADD_FLOAT_SLIDERX("Seed",0,99999,0,999,12,0,0,0,5);
    PF_ADD_COLOR("Light Color",255,222,170,6);
    AEFX_CLR_STRUCT(def);
    PF_END_TOPIC(12);
    PF_ADD_TOPIC("Motion",13);
    PF_ADD_FLOAT_SLIDERX("Horizontal (px)",0,4000,0,500,0,1,0,0,14);
    PF_ADD_FLOAT_SLIDERX("Vertical (px)",0,4000,0,500,0,1,0,0,15);
    PF_ADD_FLOAT_SLIDERX("Orbit Speed (Hz)",-5,5,-1,1,0.1,3,0,0,16);
    AEFX_CLR_STRUCT(def);
    PF_END_TOPIC(17);
    PF_ADD_TOPIC("Breathing",18);
    PF_ADD_FLOAT_SLIDERX("Breathing (%)",0,100,0,100,0,1,0,0,8);
    PF_ADD_FLOAT_SLIDERX("Breath Speed (Hz)",0.01,5,0.01,1,0.25,2,0,0,9);
    AEFX_CLR_STRUCT(def);
    PF_END_TOPIC(19);
    PF_ADD_TOPIC("Output",20);
    PF_ADD_CHECKBOX("Lights Only","Transparent Background",0,0,7);
    PF_ADD_POPUPX("Renderer",3,1,"Auto (CUDA / CPU)|CPU|CUDA only",PF_ParamFlag_CANNOT_TIME_VARY,21);
    AEFX_CLR_STRUCT(def);
    PF_END_TOPIC(22);
    out_data->num_params = Count;
    return PF_Err_NONE;
}

static PF_Err applyLook(PF_ParamDef* p[], const PF_UserChangedParamExtra* change) {
    if (!change || change->param_index!=Preset) return PF_Err_NONE;
    struct Look { double values[9]; PF_Pixel8 tint; };
    static constexpr Look looks[] = {
        {{55,36,100,54, 65,100,.06, 45,.22},{255,255,197,102}},
        {{46,145,32,72, 220,45,.045, 32,.14},{255,98,205,255}},
        {{38,205,18,90, 45,62,.035, 55,.18},{255,255,145,181}},
        {{88,15,85,32, 90,145,.16, 95,.55},{255,208,255,99}},
        {{66,85,48,12, 160,12,-.08, 18,.32},{255,255,154,66}}
    };
    const int index=p[Preset]->u.pd.value-2;
    if (index<0 || index>=5) return PF_Err_NONE;
    constexpr int ids[]={Opacity,Size,Lights,Softness,DriftX,DriftY,DriftSpeed,BreathAmount,BreathSpeed};
    for (int j=0;j<9;j++) {
        auto* d=p[ids[j]];
        d->u.fs_d.value=looks[index].values[j];
        d->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
    }
    p[Tint]->u.cd.value=looks[index].tint;
    p[Tint]->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
    // Momentary loader: allow reapplying the same look after edits.
    p[Preset]->u.pd.value=1;
    p[Preset]->uu.change_flags=PF_ChangeFlag_CHANGED_VALUE;
    return PF_Err_NONE;
}

template<class Pixel>
static PF_Err render(PF_InData* in_data, PF_ParamDef* params[], PF_LayerDef* output, bool cpuOnly=false) {
    const auto& src = params[Source]->u.ld;
    const int w = std::min(src.width, output->width), h = std::min(src.height, output->height);
    const auto value = [&](int i){ return double(params[i]->u.fs_d.value); };
    const auto scale = [](PF_RationalScale s){ return s.den && s.num ? double(s.num)/s.den : 1.; };
    const auto row = [&](int y){ return reinterpret_cast<Pixel*>(
        reinterpret_cast<char*>(output->data) + std::ptrdiff_t(y)*output->rowbytes); };
    const bool only = params[Only]->u.bd.value != 0;
    for (int y=0; y<h; ++y) {
        const auto* line = reinterpret_cast<const Pixel*>(
            reinterpret_cast<const char*>(src.data) + std::ptrdiff_t(y)*src.rowbytes);
        if (only) std::fill_n(row(y),w,Pixel{});
        else if (line != row(y)) std::copy_n(line,w,row(y));
    }
    if (!value(Opacity)) return PF_Err_NONE;
    constexpr int peak = sizeof(Pixel)==sizeof(PF_Pixel8) ? 255 : 32768;
    const auto tint = params[Tint]->u.cd.value;
    unsigned state = unsigned(value(Seed)) + 1;
    const auto random01 = [&](){
        state = state*1664525u + 1013904223u;
        return (state >> 8) / 16777216.;
    };
    const double seconds = in_data->time_scale ? double(in_data->current_time)/in_data->time_scale : 0.;
    const double phase = 6.283185307179586 * std::remainder(seconds*value(BreathSpeed),1.);
    const double amount = value(BreathAmount)*.01;
    const double orbit=6.283185307179586*std::remainder(seconds*value(DriftSpeed),1.);
    const int engine=params[Engine]->u.pd.value;
    OverlayCuda gpu;
    bool accelerated=!cpuOnly && engine!=2 && gpu.start(row(0),w,h,output->rowbytes,sizeof(Pixel),tint);
    if (!accelerated && engine==3) return PF_Err_INTERNAL_STRUCT_DAMAGED;
    const bool attempted=accelerated;
    // Draw each disc only inside its feathered bounds. No time-dependent noise.
    for (int i=0; i<int(value(Lights)+.5); ++i) {
        const double theta=orbit+i*2.399963229728653;
        const double cx=random01()*w + scale(in_data->downsample_x)*value(DriftX)*std::cos(theta);
        const double cy=random01()*h + scale(in_data->downsample_y)*value(DriftY)*std::sin(theta);
        // Offset each light without consuming extra seeded random values.
        const double wave=amount ? amount*std::sin(phase+i*2.399963229728653) : 0.;
        const double radius=value(Size)*(.25+.95*random01())*(1.+.25*wave);
        const double rx=radius*scale(in_data->downsample_x), ry=radius*scale(in_data->downsample_y);
        const double edge=std::max(.65/std::min(rx,ry),value(Softness)*.008);
        const double strength=std::min(1.,value(Opacity)*.01*(.28+.68*random01())*(1.+.5*wave));
        const int left=std::max(0,int(cx-rx*(1+edge)));
        const int right=std::min(w,int(std::ceil(cx+rx*(1+edge))));
        const int bottom=std::min(h,int(std::ceil(cy+ry*(1+edge))));
        const int top=std::max(0,int(cy-ry*(1+edge)));
        if (right<=left || bottom<=top) continue;
        if (accelerated) {
            if (!gpu.draw(left,top,right,bottom,cx,cy,rx,ry,edge,strength)) {
                accelerated=false;
                break;
            }
            continue;
        }
        for (int y=top; y<bottom; ++y) {
            auto* dst=row(y);
            const double dy=(y+.5-cy)/ry;
            for (int x=left; x<right; ++x) {
                const double dx=(x+.5-cx)/rx;
                const double d=std::sqrt(dx*dx+dy*dy);
                if (d>=1+edge) continue;
                const double t=std::min(1.,(1+edge-d)/(2*edge));
                const double rim=(d-.84)/(.07+.45*edge);
                const double a=strength*t*t*(3-2*t)*(.68+.32/(1+rim*rim));
                auto& p=dst[x];
                // Screen in premultiplied space, including transparent input.
                const auto screen=[&](int v,int c){return int(v+(peak-v)*a*c/255.+.5);};
                p.red=screen(p.red,tint.red);
                p.green=screen(p.green,tint.green);
                p.blue=screen(p.blue,tint.blue);
                p.alpha=screen(p.alpha,255);
            }
        }
    }
    if (attempted && (!accelerated || !gpu.finish(row(0),output->rowbytes))) {
        if (engine==3) return PF_Err_INTERNAL_STRUCT_DAMAGED;
        // The host output is unchanged until a complete device readback succeeds.
        return render<Pixel>(in_data,params,output,true);
    }
    return PF_Err_NONE;
}

#include "OverlayLook.h"
