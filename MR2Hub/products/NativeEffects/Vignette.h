#pragma once

static_assert(PF_OutFlag_DEEP_COLOR_AWARE == FX_FLAGS);
enum { Source, Strength, Radius, Feather, Aspect, CenterX, CenterY, Tint, Count };

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def;
    PF_ADD_FLOAT_SLIDERX("Strength", 0, 100, 0, 100, 65, 1, PF_ValueDisplayFlag_PERCENT, 0, Strength);
    PF_ADD_FLOAT_SLIDERX("Radius", 1, 250, 1, 150, 55, 1, PF_ValueDisplayFlag_PERCENT, 0, Radius);
    PF_ADD_FLOAT_SLIDERX("Feather", 0, 200, 0, 150, 65, 1, PF_ValueDisplayFlag_PERCENT, 0, Feather);
    PF_ADD_FLOAT_SLIDERX("Width / Height", 10, 400, 25, 200, 100, 1, PF_ValueDisplayFlag_PERCENT, 0, Aspect);
    PF_ADD_FLOAT_SLIDERX("Center X", 0, 100, 0, 100, 50, 1, PF_ValueDisplayFlag_PERCENT, 0, CenterX);
    PF_ADD_FLOAT_SLIDERX("Center Y", 0, 100, 0, 100, 50, 1, PF_ValueDisplayFlag_PERCENT, 0, CenterY);
    AEFX_CLR_STRUCT(def);
    PF_ADD_COLOR("Edge Color", 0, 0, 0, Tint);
    out_data->num_params = Count;
    return PF_Err_NONE;
}

template<class Pixel>
static PF_Err render(PF_InData*, PF_ParamDef* params[], PF_LayerDef* output) {
    const auto& source = params[Source]->u.ld;
    const auto width = std::min(source.width, output->width);
    const auto height = std::min(source.height, output->height);
    const auto percent = [params](int id) { return double(params[id]->u.fs_d.value) * 0.01; };
    const double strength = percent(Strength);
    const double radius = percent(Radius);
    const double feather = percent(Feather);
    const double centerX = source.width * percent(CenterX);
    const double centerY = source.height * percent(CenterY);
    const double scaleX = 2.0 / (source.width * percent(Aspect));
    const double scaleY = 2.0 / source.height;
    const auto tint = params[Tint]->u.cd.value;

    for (A_long y = 0; y < height; ++y) {
        const auto* input = reinterpret_cast<const Pixel*>(
            reinterpret_cast<const char*>(source.data) + std::ptrdiff_t(y) * source.rowbytes);
        auto* target = reinterpret_cast<Pixel*>(
            reinterpret_cast<char*>(output->data) + std::ptrdiff_t(y) * output->rowbytes);
        const double dy = (y + 0.5 - centerY) * scaleY;
        for (A_long x = 0; x < width; ++x) {
            Pixel pixel = input[x];
            if (strength > 0 && pixel.alpha) {
                const double dx = (x + 0.5 - centerX) * scaleX;
                const double distance = std::sqrt(dx * dx + dy * dy);
                const double edge = feather > 0
                    ? std::clamp((distance - radius) / feather, 0.0, 1.0)
                    : double(distance > radius);
                const double mix = strength * edge * edge * (3.0 - 2.0 * edge);
                const auto blend = [&](int channel, int color) {
                    return int(0.5 + channel + mix * (pixel.alpha * color / 255.0 - channel));
                };
                pixel.red = blend(pixel.red, tint.red);
                pixel.green = blend(pixel.green, tint.green);
                pixel.blue = blend(pixel.blue, tint.blue);
            }
            target[x] = pixel;
        }
    }
    return PF_Err_NONE;
}
