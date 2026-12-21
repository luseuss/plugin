#include "AEConfig.h"
#include "AE_EffectVers.h"
#include "Identity.h"
resource 'PiPL' (16000) {
    {
        Kind { AEEffect },
        Name { FX_NAME },
        Category { "MR2 Effects" },
        CodeWin64X86 { "EffectMain" },
        AE_PiPL_Version { 2, 0 },
        AE_Effect_Spec_Version { PF_PLUG_IN_VERSION, PF_PLUG_IN_SUBVERS },
        AE_Effect_Version { FX_VERSION },
        AE_Effect_Info_Flags { 0 },
        AE_Effect_Global_OutFlags { FX_FLAGS },
        AE_Effect_Global_OutFlags_2 { FX_FLAGS2 },
        AE_Effect_Match_Name { FX_NAME },
        AE_Reserved_Info { 0 },
        AE_Effect_Support_URL { "https://github.com/luseuss/plugin" }
    }
};
