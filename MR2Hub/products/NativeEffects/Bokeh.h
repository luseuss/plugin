#pragma once
#include <vector>

static_assert(PF_OutFlag_DEEP_COLOR_AWARE == FX_FLAGS);
enum { Source, Mix, Radius, Threshold, Boost, Aspect, Hexagon, Count };

static PF_Err setup(PF_InData* in_data, PF_OutData* out_data) {
    PF_ParamDef def;
    PF_ADD_FLOAT_SLIDERX("Mix (%)", 0, 100, 0, 100, 100, 1, 0, 0, Mix);
    PF_ADD_FLOAT_SLIDERX("Radius (px)", 0, 120, 0, 60, 16, 1, 0, 0, Radius);
    PF_ADD_FLOAT_SLIDERX("Threshold (%)", 0, 100, 0, 100, 75, 1, 0, 0, Threshold);
    PF_ADD_FLOAT_SLIDERX("Highlight Boost", 0, 12, 0, 10, 6, 1, 0, 0, Boost);
    PF_ADD_FLOAT_SLIDERX("Width (%)", 25, 300, 50, 200, 100, 1, 0, 0, Aspect);
    PF_ADD_FLOAT_SLIDERX("Hexagon (%)", 0, 100, 0, 100, 0, 1, 0, 0, Hexagon);
    out_data->num_params = Count;
    return PF_Err_NONE;
}

struct LightSum {
    double weight, red, green, blue;
};

// Cache horizontal prefix sums only for rows inside the aperture.
template<class Pixel>
static PF_Err render(PF_InData* in_data, PF_ParamDef* params[], PF_LayerDef* output) try {
    const auto& src = params[Source]->u.ld;
    const int width = std::min(src.width, output->width);
    const int height = std::min(src.height, output->height);
    if (width <= 0 || height <= 0) return PF_Err_NONE;
    const auto value = [&](int id) { return double(params[id]->u.fs_d.value); };
    const auto scale = [](PF_RationalScale s) {
        return s.num > 0 && s.den > 0 ? double(s.num) / s.den : 1.0;
    };
    const auto inputRow = [&](int y) {
        return reinterpret_cast<const Pixel*>(reinterpret_cast<const char*>(src.data)
            + std::ptrdiff_t(y) * src.rowbytes);
    };
    const auto outputRow = [&](int y) {
        return reinterpret_cast<Pixel*>(reinterpret_cast<char*>(output->data)
            + std::ptrdiff_t(y) * output->rowbytes);
    };
    const double mix = value(Mix) / 100;
    if (mix == 0 || value(Radius) == 0) {
        for (int y = 0; y < height; ++y)
            std::copy_n(inputRow(y), width, outputRow(y));
        return PF_Err_NONE;
    }
    const double rx = value(Radius) * scale(in_data->downsample_x) * value(Aspect) / 100;
    const double ry = value(Radius) * scale(in_data->downsample_y);
    const double threshold = value(Threshold) / 100;
    const double gain = std::exp2(value(Boost)) - 1;
    const int reach = std::min(height - 1, int(ry));
    std::vector<int> spans(reach + 1);
    for (int offset = 0; offset <= reach; ++offset) {
        const double v = offset / ry;
        const double circle = std::sqrt(std::max(0.0, 1 - v * v));
        const double hex = (v <= 0.5 ? 1 : 2 * (1 - v)) * 0.866025403784;
        spans[offset] = int(rx * (circle + (hex - circle) * value(Hexagon) / 100));
    }
    const int rows = std::min(height, 2 * reach + 1);
    std::vector<LightSum> cache(size_t(rows) * (width + 1));
    std::vector<LightSum> sums(width);
    const auto prefix = [&](int y) { return cache.data() + size_t(y % rows) * (width + 1); };
    int next = 0;
    for (int y = 0; y < height; ++y) {
        const int last = std::min(height - 1, y + reach);
        for (; next <= last; ++next) {
            auto* line = prefix(next);
            const auto* pixels = inputRow(next);
            for (int x = 0; x < width; ++x) {
                const auto a = pixels[x];
                line[x + 1] = line[x];
                if (!a.alpha) continue;
                const double brightness = double(std::max({a.red, a.green, a.blue})) / a.alpha;
                const double highlight = std::clamp((brightness - threshold) /
                    std::max(0.001, 1 - threshold), 0.0, 1.0);
                const double weight = 1 + gain * highlight * highlight;
                line[x + 1].weight += a.alpha * weight;
                line[x + 1].red += a.red * weight;
                line[x + 1].green += a.green * weight;
                line[x + 1].blue += a.blue * weight;
            }
        }
        std::fill(sums.begin(), sums.end(), LightSum{});
        for (int row = std::max(0, y - reach); row <= last; ++row) {
            const auto* line = prefix(row);
            const int span = spans[std::abs(y - row)];
            for (int x = 0; x < width; ++x) {
                const auto& left = line[std::max(0, x - span)];
                const auto& right = line[std::min(width, x + span + 1)];
                sums[x].weight += right.weight - left.weight;
                sums[x].red += right.red - left.red;
                sums[x].green += right.green - left.green;
                sums[x].blue += right.blue - left.blue;
            }
        }
        auto* dst = outputRow(y);
        for (int x = 0; x < width; ++x) {
            auto a = inputRow(y)[x];
            const auto& sum = sums[x];
            if (a.alpha && sum.weight > 0) {
                const auto blend = [&](int original, double channel) {
                    const double blurred = a.alpha * std::clamp(channel / sum.weight, 0.0, 1.0);
                    return int(original + mix * (blurred - original) + 0.5);
                };
                a.red = blend(a.red, sum.red);
                a.green = blend(a.green, sum.green);
                a.blue = blend(a.blue, sum.blue);
            }
            dst[x] = a;
        }
    }
    return PF_Err_NONE;
} catch (const std::bad_alloc&) {
    return PF_Err_OUT_OF_MEMORY;
}
