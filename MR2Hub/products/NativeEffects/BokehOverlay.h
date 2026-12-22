#pragma once
enum { Source, Opacity, Size, Lights, Softness, Seed, Tint, Only, BreathAmount, BreathSpeed, Count };

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def;
    PF_ADD_FLOAT_SLIDERX("Opacity (%)",0,100,0,100,45,1,0,0,Opacity);
    PF_ADD_FLOAT_SLIDERX("Radius (px)",1,1500,1,300,95,1,0,0,Size);
    PF_ADD_FLOAT_SLIDERX("Lights",0,300,0,100,28,0,0,0,Lights);
    PF_ADD_FLOAT_SLIDERX("Softness (%)",0,100,0,100,35,1,0,0,Softness);
    PF_ADD_FLOAT_SLIDERX("Seed",0,99999,0,999,12,0,0,0,Seed);
    PF_ADD_COLOR("Light Color",255,222,170,Tint);
    PF_ADD_CHECKBOX("Lights Only","Transparent Background",0,0,Only);
    PF_ADD_FLOAT_SLIDERX("Breathing (%)",0,100,0,100,0,1,0,0,BreathAmount);
    PF_ADD_FLOAT_SLIDERX("Breath Speed (Hz)",0.01,5,0.01,1,0.25,2,0,0,BreathSpeed);
    out_data->num_params = Count;
    return PF_Err_NONE;
}

template<class Pixel>
static PF_Err render(PF_InData* in_data, PF_ParamDef* params[], PF_LayerDef* output) {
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
    // Draw each disc only inside its feathered bounds. No time-dependent noise.
    for (int i=0; i<int(value(Lights)+.5); ++i) {
        const double cx=random01()*w, cy=random01()*h;
        // Offset each light without consuming extra seeded random values.
        const double wave=amount ? amount*std::sin(phase+i*2.399963229728653) : 0.;
        const double radius=value(Size)*(.25+.95*random01())*(1.+.25*wave);
        const double rx=radius*scale(in_data->downsample_x), ry=radius*scale(in_data->downsample_y);
        const double edge=std::max(.65/std::min(rx,ry),value(Softness)*.008);
        const double strength=std::min(1.,value(Opacity)*.01*(.28+.68*random01())*(1.+.5*wave));
        const int left=std::max(0,int(cx-rx*(1+edge)));
        const int right=std::min(w,int(std::ceil(cx+rx*(1+edge))));
        const int bottom=std::min(h,int(std::ceil(cy+ry*(1+edge))));
        for (int y=std::max(0,int(cy-ry*(1+edge))); y<bottom; ++y) {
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
    return PF_Err_NONE;
}
