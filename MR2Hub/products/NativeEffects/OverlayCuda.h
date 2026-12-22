#pragma once
#define NOMINMAX
#include <windows.h>
#include <vector>

// CUDA Driver API. PTX is compiled by the installed NVIDIA driver.
// A launch covers only one disc's clipped rectangle. Stream order preserves
// the original screen blend order and per-disc integer rounding.
static const char overlayPTX[]=R"ptx(
.version 6.4
.target sm_52
.address_size 64
.visible .entry disc(
 .param .u64 pixels, .param .u32 width, .param .u32 stride,
 .param .u32 x0, .param .u32 y0, .param .u32 x1, .param .u32 y1,
 .param .f64 cx, .param .f64 cy, .param .f64 rx, .param .f64 ry,
 .param .f64 edge, .param .f64 strength, .param .f64 rimWidth,
 .param .u32 tint)
{
 .reg .pred p,q;
 .reg .u32 r<20>;
 .reg .u64 addr,off;
 .reg .f64 d<24>;
 mov.u32 r0,%ctaid.x;
 mov.u32 r1,%tid.x;
 ld.param.u32 r2,[x0];
 mad.lo.u32 r0,r0,16,r1;
 add.u32 r0,r0,r2;
 mov.u32 r1,%ctaid.y;
 mov.u32 r2,%tid.y;
 ld.param.u32 r3,[y0];
 mad.lo.u32 r1,r1,16,r2;
 add.u32 r1,r1,r3;
 ld.param.u32 r2,[x1];
 ld.param.u32 r3,[y1];
 setp.ge.u32 p,r0,r2;
 setp.ge.u32 q,r1,r3;
 @p ret;
 @q ret;
 mov.f64 d0,0d3ff0000000000000;
 mov.f64 d1,0d3fe0000000000000;
 ld.param.f64 d2,[cx];
 ld.param.f64 d3,[cy];
 ld.param.f64 d4,[rx];
 ld.param.f64 d5,[ry];
 ld.param.f64 d6,[edge];
 cvt.rn.f64.u32 d7,r0;
 cvt.rn.f64.u32 d8,r1;
 add.rn.f64 d7,d7,d1;
 add.rn.f64 d8,d8,d1;
 sub.rn.f64 d7,d7,d2;
 sub.rn.f64 d8,d8,d3;
 div.rn.f64 d7,d7,d4;
 div.rn.f64 d8,d8,d5;
 mul.rn.f64 d7,d7,d7;
 mul.rn.f64 d8,d8,d8;
 add.rn.f64 d7,d7,d8;
 sqrt.rn.f64 d7,d7;
 add.rn.f64 d8,d0,d6;
 setp.ge.f64 p,d7,d8;
 @p ret;
 // smoothstep on feather
 sub.rn.f64 d8,d8,d7;
 add.rn.f64 d6,d6,d6;
 div.rn.f64 d8,d8,d6;
 min.f64 d8,d8,d0;
 add.rn.f64 d9,d8,d8;
 sub.rn.f64 d9,0d4008000000000000,d9;
 ld.param.f64 d10,[strength];
 mul.rn.f64 d10,d10,d8;
 mul.rn.f64 d10,d10,d8;
 mul.rn.f64 d10,d10,d9;
 // rim = (distance - .84) / rimWidth
 sub.rn.f64 d7,d7,0d3feae147ae147ae1;
 ld.param.f64 d11,[rimWidth];
 div.rn.f64 d7,d7,d11;
 mul.rn.f64 d7,d7,d7;
 add.rn.f64 d7,d7,d0;
 div.rn.f64 d7,0d3fd47ae147ae147b,d7;
 add.rn.f64 d7,d7,0d3fe5c28f5c28f5c3;
 mul.rn.f64 d10,d10,d7;
 ld.param.u32 r4,[width];
 ld.param.u32 r5,[stride];
 ld.param.u64 addr,[pixels];
 mad.lo.u32 r6,r1,r4,r0;
 mul.wide.u32 off,r6,r5;
 shl.b64 off,off,2;
 add.u64 addr,addr,off;
 ld.param.u32 r7,[tint];
 setp.eq.u32 p,r5,1;
 selp.u32 r8,255,32768,p;
 cvt.rn.f64.u32 d12,r8;
 mov.u32 r9,4;
 cvt.u64.u32 off,r5;
channel:
 @p ld.global.u8 r10,[addr];
 @!p ld.global.u16 r10,[addr];
 and.b32 r11,r7,255;
 cvt.rn.f64.u32 d13,r10;
 cvt.rn.f64.u32 d14,r11;
 sub.rn.f64 d15,d12,d13;
 mul.rn.f64 d15,d15,d10;
 mul.rn.f64 d15,d15,d14;
 div.rn.f64 d15,d15,0d406fe00000000000;
 add.rn.f64 d15,d15,d13;
 add.rn.f64 d15,d15,d1;
 cvt.rzi.u32.f64 r10,d15;
 @p st.global.u8 [addr],r10;
 @!p st.global.u16 [addr],r10;
 add.u64 addr,addr,off;
 shr.u32 r7,r7,8;
 sub.u32 r9,r9,1;
 setp.ne.u32 q,r9,0;
 @q bra channel;
 ret;
}
)ptx";

class OverlayCuda {
    using Ptr=unsigned long long;
    using Handle=void*;
    HMODULE dll=nullptr;
    Handle ctx=nullptr,module=nullptr,kernel=nullptr,stream=nullptr;
    Ptr pixels=0;
    int width=0,height=0,stride=0;
    unsigned tint=0;
    std::vector<unsigned char> host;
    bool retained=false,pushed=false;
    int device=0;
    int (*release)(int)=nullptr;
    int (*pop)(Handle*)=nullptr;
    int (*unload)(Handle)=nullptr;
    int (*destroy)(Handle)=nullptr;
    int (*freeMem)(Ptr)=nullptr;
    int (*download)(void*,Ptr,size_t)=nullptr;
    int (*sync)(Handle)=nullptr;
    int (*launch)(Handle,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,unsigned,Handle,void**,void**)=nullptr;
    template<class F> bool bind(F& fn,const char* name){
        fn=reinterpret_cast<F>(GetProcAddress(dll,name));
        return fn!=nullptr;
    }
public:
    OverlayCuda()=default;
    OverlayCuda(const OverlayCuda&)=delete;
    ~OverlayCuda(){
        if(stream) sync(stream);
        if(pixels) freeMem(pixels);
        if(stream) destroy(stream);
        if(module) unload(module);
        if(pushed) pop(&ctx);
        if(retained) release(device);
        if(dll) FreeLibrary(dll);
    }
    bool start(const void* data,int w,int h,int pitch,int bytes,PF_Pixel8 color){
        dll=LoadLibraryExW(L"nvcuda.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
        if(!dll) return false;
        int (*init)(unsigned),(*get)(int*,int),(*retain)(Handle*,int),(*push)(Handle),
            (*load)(Handle*,const void*),(*lookup)(Handle*,Handle,const char*),
            (*create)(Handle*,unsigned),(*alloc)(Ptr*,size_t),(*upload)(Ptr,const void*,size_t);
        if(!bind(init,"cuInit") || !bind(get,"cuDeviceGet") ||
           !bind(retain,"cuDevicePrimaryCtxRetain") || !bind(release,"cuDevicePrimaryCtxRelease_v2") ||
           !bind(push,"cuCtxPushCurrent_v2") || !bind(pop,"cuCtxPopCurrent_v2") ||
           !bind(load,"cuModuleLoadData") || !bind(unload,"cuModuleUnload") ||
           !bind(lookup,"cuModuleGetFunction") || !bind(launch,"cuLaunchKernel") ||
           !bind(create,"cuStreamCreate") || !bind(destroy,"cuStreamDestroy_v2") ||
           !bind(sync,"cuStreamSynchronize") || !bind(alloc,"cuMemAlloc_v2") ||
           !bind(freeMem,"cuMemFree_v2") || !bind(upload,"cuMemcpyHtoD_v2") ||
           !bind(download,"cuMemcpyDtoH_v2")) return false;
        if(init(0) || get(&device,0) || retain(&ctx,device)) return false;
        retained=true;
        if(push(ctx)) return false;
        pushed=true;
        if(load(&module,overlayPTX) || lookup(&kernel,module,"disc") || create(&stream,1)) return false;
        width=w; height=h; stride=bytes/4;
        tint=255u | (unsigned(color.red)<<8) | (unsigned(color.green)<<16) | (unsigned(color.blue)<<24);
        const size_t row=size_t(w)*bytes;
        try { host.resize(row*h); } catch (...) { return false; }
        for(int y=0;y<h;y++) memcpy(host.data()+row*y,static_cast<const char*>(data)+std::ptrdiff_t(y)*pitch,row);
        // Complete the upload before work on the non-blocking stream starts.
        if(alloc(&pixels,host.size()) || upload(pixels,host.data(),host.size()) || sync(nullptr)) return false;
        return true;
    }
    bool draw(int l,int t,int r,int b,double x,double y,double rx,double ry,double edge,double a){
        double rim=.07+.45*edge;
        void* args[]={&pixels,&width,&stride,&l,&t,&r,&b,&x,&y,&rx,&ry,&edge,&a,&rim,&tint};
        return !launch(kernel,(r-l+15)/16,(b-t+15)/16,1,16,16,1,0,stream,args,nullptr);
    }
    bool finish(void* data,int pitch){
        if(sync(stream) || download(host.data(),pixels,host.size())) return false;
        const size_t row=size_t(width)*stride*4;
        for(int y=0;y<height;y++) memcpy(static_cast<char*>(data)+std::ptrdiff_t(y)*pitch,host.data()+row*y,row);
        return true;
    }
};
