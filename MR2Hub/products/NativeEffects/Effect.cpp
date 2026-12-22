#include "AEConfig.h"
#include "entry.h"
#include "AE_Effect.h"
#include "AE_EffectCB.h"
#include "AE_Macros.h"
#include "Param_Utils.h"
#include <algorithm>
#include <cmath>
#include <cstddef>
#include "Identity.h"

#if defined(BOKEH_OVERLAY)
static_assert(PF_VERSION(0, 3, 1, PF_Stage_DEVELOP, 1) == FX_VERSION);
#else
static_assert(PF_VERSION(0, 1, 0, PF_Stage_DEVELOP, 1) == FX_VERSION);
#endif
static_assert(PF_OutFlag2_SUPPORTS_THREADED_RENDERING == FX_FLAGS2);
#if defined(BOKEH_OVERLAY)
#include "BokehOverlay.h"
#elif defined(BOKEH)
#include "Bokeh.h"
#elif defined(VIGNETTE)
#include "Vignette.h"
#elif defined(ATMOSPHERE) || defined(IMPACT) || defined(CHROMATIC)
#include "Spatial.h"
#else
static_assert((PF_OutFlag_DEEP_COLOR_AWARE | PF_OutFlag_PIX_INDEPENDENT
#ifdef PULSE
    | PF_OutFlag_NON_PARAM_VARY
#endif
    ) == FX_FLAGS);

#ifdef PULSE
enum { Source, Strength, BPM, Width, Phase, Tint, Count };
#else
enum { Source, Mix, Dark, Light, Balance, Contrast, Count };
#endif

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def;
#ifdef PULSE
    PF_ADD_FLOAT_SLIDERX("Strength", 0, 100, 0, 100, 40, 1, PF_ValueDisplayFlag_PERCENT, 0, 1);
    PF_ADD_FLOAT_SLIDERX("Tempo (BPM)", 0, 240, 0, 180, 60, 1, 0, 0, 2);
    PF_ADD_FLOAT_SLIDERX("Pulse Width", 1, 100, 1, 100, 65, 1, PF_ValueDisplayFlag_PERCENT, 0, 3);
    PF_ADD_FLOAT_SLIDERX("Phase", -1000, 1000, 0, 100, 0, 1, PF_ValueDisplayFlag_PERCENT, 0, 4);
    AEFX_CLR_STRUCT(def);
    PF_ADD_COLOR("Light Color", 255, 217, 160, 5);
#else
    PF_ADD_FLOAT_SLIDERX("Mix", 0, 100, 0, 100, 100, 1, PF_ValueDisplayFlag_PERCENT, 0, 1);
    AEFX_CLR_STRUCT(def);
    PF_ADD_COLOR("Shadows", 19, 29, 64, 2);
    AEFX_CLR_STRUCT(def);
    PF_ADD_COLOR("Highlights", 255, 191, 124, 3);
    PF_ADD_FLOAT_SLIDERX("Balance", -100, 100, -100, 100, 0, 1, 0, 0, 4);
    PF_ADD_FLOAT_SLIDERX("Contrast", -100, 100, -100, 100, 0, 1, 0, 0, 5);
#endif
    out_data->num_params = Count;
    return PF_Err_NONE;
}

template<class Pixel>
static PF_Err render(PF_InData* in_data, PF_ParamDef* p[], PF_LayerDef* out) {
    const auto& src = p[Source]->u.ld;
    const auto value = [p](int id) { return static_cast<double>(p[id]->u.fs_d.value); };
    const double mix = std::clamp(value(1) * 0.01, 0.0, 1.0);
#ifdef PULSE
    const double t = in_data->time_scale ? double(in_data->current_time) / in_data->time_scale : 0;
    const double beat = t * value(BPM) / 60.0 + value(Phase) * 0.01;
    // Center a raised cosine on each beat, including negative layer times.
    const double distance = std::abs(beat - std::round(beat));
    const double u = std::min(1.0, 200.0 * distance / std::max(1.0, value(Width)));
    const double amount = mix * (0.5 + 0.5 * std::cos(3.141592653589793 * u)) / 255.0;
    const auto color = p[Tint]->u.cd.value;
#else
    const auto low = p[Dark]->u.cd.value;
    const auto high = p[Light]->u.cd.value;
    const double offset = value(Balance) * 0.005;
    const double slope = std::exp2(value(Contrast) * 0.02);
#endif
    const auto height = std::min(src.height, out->height);
    const auto width = std::min(src.width, out->width);
    for (A_long row = 0; row < height; ++row) {
        const auto* input = reinterpret_cast<const Pixel*>(
            reinterpret_cast<const char*>(src.data) + std::ptrdiff_t(row) * src.rowbytes);
        auto* output = reinterpret_cast<Pixel*>(
            reinterpret_cast<char*>(out->data) + std::ptrdiff_t(row) * out->rowbytes);
        for (A_long x = 0; x < width; ++x) {
            const Pixel a = input[x];
            Pixel b = a;
            if (a.alpha && mix > 0) {
                // RGB is premultiplied. Do not color empty pixels or change alpha.
#ifdef PULSE
                const auto channel = [=](int c, int light) {
                    return c + int(0.5 + std::max(0, int(a.alpha) - c) * amount * light);
                };
                b.red = channel(a.red, color.red);
                b.green = channel(a.green, color.green);
                b.blue = channel(a.blue, color.blue);
#else
                const double luma = (0.2126*a.red + 0.7152*a.green + 0.0722*a.blue) / a.alpha;
                const double f = std::clamp((luma - 0.5 + offset) * slope + 0.5, 0.0, 1.0);
                const auto channel = [=](int c, int lo, int hi) {
                    const double target = (lo + (hi - lo) * f) * a.alpha / 255.0;
                    return int(0.5 + c + mix * (target - c));
                };
                b.red = channel(a.red, low.red, high.red);
                b.green = channel(a.green, low.green, high.green);
                b.blue = channel(a.blue, low.blue, high.blue);
#endif
            }
            output[x] = b;
        }
    }
    return PF_Err_NONE;
}

#endif

extern "C" DllExport PF_Err PluginDataEntryFunction2(
    PF_PluginDataPtr inPtr, PF_PluginDataCB2 callback, SPBasicSuite*, const char*, const char*) {
    PF_Err result = PF_Err_INVALID_CALLBACK;
    result = PF_REGISTER_EFFECT_EXT2(inPtr, callback, FX_NAME, FX_NAME, "MR2 Effects",
        AE_RESERVED_INFO, "EffectMain", "https://github.com/luseuss/plugin");
    return result;
}

extern "C" DllExport PF_Err EffectMain(PF_Cmd cmd, PF_InData* in_data, PF_OutData* out_data,
    PF_ParamDef* params[], PF_LayerDef* output, void* extra) {
    switch (cmd) {
    case PF_Cmd_ABOUT:
#if defined(BOKEH_OVERLAY)
        PF_SPRINTF(out_data->return_msg, "%s 0.3.1 - CUDA / CPU (8/16 bpc)", FX_NAME);
#else
        PF_SPRINTF(out_data->return_msg, "%s 0.1.0 - MR2 Effects (8/16 bpc)", FX_NAME);
#endif
        break;
    case PF_Cmd_GLOBAL_SETUP:
        out_data->my_version = FX_VERSION;
        out_data->out_flags = FX_FLAGS;
        out_data->out_flags2 = FX_FLAGS2;
        break;
#if defined(BOKEH_OVERLAY)
    case PF_Cmd_USER_CHANGED_PARAM:
        if (extra && static_cast<PF_UserChangedParamExtra*>(extra)->param_index==OpenLook)
            return openOverlayLook(in_data,params);
        return applyLook(params,static_cast<PF_UserChangedParamExtra*>(extra));
#endif
    case PF_Cmd_PARAMS_SETUP:
        return setup(in_data, out_data);
    case PF_Cmd_RENDER:
        if (!in_data || !params || !params[Source] || !output ||
            PF_WORLD_IS_DEEP(output) != PF_WORLD_IS_DEEP(&params[Source]->u.ld))
            return PF_Err_BAD_CALLBACK_PARAM;
        if (!output->width || !output->height) return PF_Err_NONE;
        if (!params[Source]->u.ld.data || !output->data) return PF_Err_BAD_CALLBACK_PARAM;
        {
        const PF_Err result=PF_WORLD_IS_DEEP(output) ? render<PF_Pixel16>(in_data, params, output)
                                        : render<PF_Pixel8>(in_data, params, output);
#if defined(BOKEH_OVERLAY)
        if (result && params[Engine]->u.pd.value==3 && out_data) {
            out_data->out_flags |= PF_OutFlag_DISPLAY_ERROR_MESSAGE;
            PF_SPRINTF(out_data->return_msg, "CUDA rendering failed. Set Output > Renderer to Auto or CPU.");
        }
#endif
        return result;
        }
    default: break;
    }
    return PF_Err_NONE;
}
