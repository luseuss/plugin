#pragma once
#include <cstdint>
#include <cstring>

static_assert((PF_OutFlag_DEEP_COLOR_AWARE
#ifndef CHROMATIC
    | PF_OutFlag_NON_PARAM_VARY
#endif
    ) == FX_FLAGS);
constexpr double tau = 6.283185307179586;
enum { Source, Amount, P2, P3, P4, P5, P6, Count };

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def;
#define KNOB(label,lo,hi,start,id) PF_ADD_FLOAT_SLIDERX(label,lo,hi,lo,hi,start,2,0,0,id)
#if defined(ATMOSPHERE)
    KNOB("Mix (%)",0,100,70,Amount);
    KNOB("Haze (%)",0,100,36,P2);
    KNOB("Dust (%)",0,100,65,P3);
    KNOB("Drift (px/s)",-200,200,32,P4);
    KNOB("Scale (%)",25,400,100,P5);
    AEFX_CLR_STRUCT(def);
    PF_ADD_COLOR("Light Color",255,224,177,P6);
#elif defined(IMPACT)
    KNOB("Strength (px)",0,300,32,Amount);
    KNOB("Hit Time (s)",-3600,3600,0,P2);
    KNOB("Duration (s)",0.05,10,0.65,P3);
    KNOB("Frequency (Hz)",0.1,30,7,P4);
    KNOB("Direction (deg)",-360,360,65,P5);
    KNOB("Rotation (deg)",0,15,1.4,P6);
#else
    KNOB("Separation (px)",-100,100,6,Amount);
    KNOB("Angle (deg)",-360,360,0,P2);
    KNOB("Radial (%)",0,100,40,P3);
    KNOB("Center X (%)",0,100,50,P4);
    KNOB("Center Y (%)",0,100,50,P5);
    KNOB("Mix (%)",0,100,100,P6);
#endif
#undef KNOB
    out_data->num_params = Count;
    return PF_Err_NONE;
}

static double ratio(PF_RationalScale s) {
    return s.num > 0 && s.den > 0 ? double(s.num)/s.den : 1.0;
}
static double saturate(double v) { return std::clamp(v,0.0,1.0); }
static double lerpValue(double a,double b,double t) { return a+(b-a)*t; }
static int rounded(double v) { return int(v+0.5); }

#ifdef ATMOSPHERE
// Stable world-space cells. Rendering out of order uses no shared random state.
static double randomCell(int x,int y,uint32_t salt) {
    uint32_t h = uint32_t(x)*0x9e3779b9u + uint32_t(y)*0x85ebca6bu + salt;
    h ^= h>>16; h *= 0x7feb352du; h ^= h>>15; h *= 0x846ca68bu; h ^= h>>16;
    return h / 4294967296.0;
}
static double noise(double x,double y) {
    const int i=int(std::floor(x)), j=int(std::floor(y));
    const double a=x-i, b=y-j, u=a*a*(3-2*a), v=b*b*(3-2*b);
    return lerpValue(lerpValue(randomCell(i,j,7),randomCell(i+1,j,7),u),
                     lerpValue(randomCell(i,j+1,7),randomCell(i+1,j+1,7),u),v);
}
static double dust(double x,double y) {
    const int i=int(std::floor(x)), j=int(std::floor(y));
    const double dx=x-i-0.12-0.76*randomCell(i,j,19);
    const double dy=y-j-0.12-0.76*randomCell(i,j,31);
    const double r=0.016+0.082*randomCell(i,j,67);
    const double v=saturate(1-(dx*dx+dy*dy)/(r*r));
    return v*v*(0.28+0.72*randomCell(i,j,43));
}
#else
// Mirror at the edges so the shake never inserts a black border.
static double mirror(double x,int size) {
    if (size<2) return 0;
    const double edge=size-1;
    if (x>=0 && x<=edge) return x;
    const double t=std::fmod(std::abs(x),2*edge);
    return t<=edge?t:2*edge-t;
}
template<class Pixel,class Rows>
static Pixel sample(const Rows& row,int w,int h,double x,double y) {
    x=mirror(x,w); y=mirror(y,h);
    const int i=int(x), j=int(y), next=std::min(i+1,w-1);
    const Pixel* a=row(j);
    const Pixel* b=row(std::min(j+1,h-1));
    const auto blend=[&](auto channel){
        return rounded(lerpValue(lerpValue(a[i].*channel,a[next].*channel,x-i),
                                 lerpValue(b[i].*channel,b[next].*channel,x-i),y-j));
    };
    Pixel out{};
    out.alpha=blend(&Pixel::alpha); out.red=blend(&Pixel::red);
    out.green=blend(&Pixel::green); out.blue=blend(&Pixel::blue);
    return out;
}
#endif

template<class Pixel>
static PF_Err render(PF_InData* in_data, PF_ParamDef* p[], PF_LayerDef* out) {
    const auto& src=p[Source]->u.ld;
    const int w=std::min(src.width,out->width), h=std::min(src.height,out->height);
    if(w<=0 || h<=0) return PF_Err_NONE;
    const auto row=[&](int y){return reinterpret_cast<const Pixel*>(
        reinterpret_cast<const char*>(src.data)+std::ptrdiff_t(y)*src.rowbytes);};
    const auto target=[&](int y){return reinterpret_cast<Pixel*>(
        reinterpret_cast<char*>(out->data)+std::ptrdiff_t(y)*out->rowbytes);};
    const auto copy=[&](){
        for(int y=0;y<h;++y) std::memmove(target(y),row(y),w*sizeof(Pixel));
        return PF_Err_NONE;
    };
    const auto get=[p](int id){return double(p[id]->u.fs_d.value);};
    const double amount=get(Amount);
    if(amount==0) return copy();
    const double sx=ratio(in_data->downsample_x), sy=ratio(in_data->downsample_y);
#ifndef CHROMATIC
    const double time=in_data->time_scale ? double(in_data->current_time)/in_data->time_scale : 0;
#endif
#if defined(ATMOSPHERE)
    const double haze=get(P2)*0.01, particles=get(P3)*0.01;
    if(haze==0 && particles==0) return copy();
    const double travel=time*get(P4), scale=get(P5)*0.01;
    const auto tint=p[P6]->u.cd.value;
#elif defined(IMPACT)
    const double t=time-get(P2), duration=get(P3);
    if(t<0 || t>=duration) return copy();
    const double falloff=1-t/duration, phase=t*tau*get(P4), direction=get(P5)*tau/360;
    const double envelope=falloff*falloff*std::exp(-1.7*t/duration);
    const double kick=amount*envelope*std::cos(phase);
    const double side=amount*envelope*0.42*std::sin(phase*1.41);
    const double dx=kick*std::cos(direction)-side*std::sin(direction);
    const double dy=kick*std::sin(direction)+side*std::cos(direction);
    const double roll=get(P6)*tau/360*envelope*std::min(1.0,amount/32)*std::sin(phase*0.83);
    const double c=std::cos(roll), s=std::sin(roll), cx=(w-1)*0.5, cy=(h-1)*0.5;
#else
    const double mix=get(P6)*0.01;
    if(mix==0) return copy();
    const double angle=get(P2)*tau/360, radial=get(P3)*0.01;
    const double ax=std::cos(angle)*(1-radial), ay=std::sin(angle)*(1-radial);
    const double cx=(w-1)*get(P4)*0.01, cy=(h-1)*get(P5)*0.01;
    const double radius=0.5*std::hypot(w/sx,h/sy);
#endif
    for(int y=0;y<h;++y) {
        Pixel* dst=target(y);
        for(int x=0;x<w;++x) {
#if defined(ATMOSPHERE)
            Pixel a=row(y)[x];
            if(a.alpha){
                const double u=x/(sx*scale), v=y/(sy*scale);
                const double cloud=haze*(0.68*noise((u-0.35*travel)/365,(v+0.22*travel)/205)
                    +0.32*noise((u-0.62*travel)/121,(v+travel*0.29)/100));
                const double mote=particles*(dust((u-0.4*travel)/46,(v+travel)/46)
                    +0.56*dust((u+0.27*travel)/85,(v+travel*1.48)/85));
                const double k=saturate((cloud+mote)*amount*0.01)/255;
                const auto light=[&](int value,int color){
                    return value+rounded(std::max(0,int(a.alpha)-value)*color*k);
                };
                a.red=light(a.red,tint.red);
                a.green=light(a.green,tint.green);
                a.blue=light(a.blue,tint.blue);
            }
            dst[x]=a;
#elif defined(IMPACT)
            const double u=(x-cx)/sx-dx, v=(y-cy)/sy-dy;
            dst[x]=sample<Pixel>(row,w,h,cx+(u*c+v*s)*sx,cy+(v*c-u*s)*sy);
#else
            Pixel a=row(y)[x];
            if(a.alpha) {
                const double dx=amount*(sx*ax+radial*(x-cx)/radius);
                const double dy=amount*(sy*ay+radial*(y-cy)/radius);
                const Pixel r=sample<Pixel>(row,w,h,x-dx,y-dy);
                const Pixel b=sample<Pixel>(row,w,h,x+dx,y+dy);
                // Keep the original matte. Re-premultiply displaced channels.
                if(r.alpha) a.red=rounded(lerpValue(a.red,a.alpha*saturate(double(r.red)/r.alpha),mix));
                if(b.alpha) a.blue=rounded(lerpValue(a.blue,a.alpha*saturate(double(b.blue)/b.alpha),mix));
            }
            dst[x]=a;
#endif
        }
    }
    return PF_Err_NONE;
}
