#if defined(BOKEH_OVERLAY)
#define FX_VERSION 100353
#else
#define FX_VERSION 32769
#endif
#define FX_FLAGS2 0x08000000
#if defined(ATMOSPHERE)
#define FX_NAME "MR2 Atmosphere"
#define FX_FLAGS 0x02000004
#elif defined(IMPACT)
#define FX_NAME "MR2 Impact Shake"
#define FX_FLAGS 0x02000004
#elif defined(CHROMATIC)
#define FX_NAME "MR2 Chromatic"
#define FX_FLAGS 0x02000000
#elif defined(BOKEH_OVERLAY)
#define FX_NAME "MR2 Bokeh Overlay"
#define FX_FLAGS 0x02000004
#elif defined(BOKEH)
#define FX_NAME "MR2 Bokeh"
#define FX_FLAGS 0x02000000
#elif defined(VIGNETTE)
#define FX_NAME "MR2 Vignette"
#define FX_FLAGS 0x02000000
#elif defined(PULSE)
#define FX_NAME "MR2 Pulse"
#define FX_FLAGS 0x02000404
#else
#define FX_NAME "MR2 Duotone"
#define FX_FLAGS 0x02000400
#endif
