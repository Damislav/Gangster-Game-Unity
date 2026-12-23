// Section cut for houses that block the view. Everything above _CutHeight dissolves in a narrow dithered band.
// The inside of the walls shows as a dark solid, like an architect's model, and the base darkens towards the cut.
// Shadows ignore the cut, so the light on the street never jumps.
#define GetSurfaceAndBuiltinData LitSurfaceAndBuiltinData
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Lit/LitData.hlsl"
#undef GetSurfaceAndBuiltinData

// One value per house, set with a property block. Outside the material buffer on purpose: the few cut houses do not batch.
float _CutHeight;
float _CutBand;             // metres of dissolve above the cut while it moves, zero at rest

#define CUT_SHADE 1.6       // metres below the cut over which the base darkens

void GetSurfaceAndBuiltinData(FragInputs input, float3 V, inout PositionInputs posInput, out SurfaceData surfaceData, out BuiltinData builtinData RAY_TRACING_OPTIONAL_PARAMETERS)
{
    float height = GetAbsolutePositionWS(input.positionRWS).y;
#if SHADERPASS != SHADERPASS_SHADOWS
    float dither = GenerateHashedRandomFloat(uint3(posInput.positionSS, _TaaFrameInfo.z));
    clip(_CutHeight + dither * _CutBand - height);
#endif
    LitSurfaceAndBuiltinData(input, V, posInput, surfaceData, builtinData);
#if SHADERPASS != SHADERPASS_SHADOWS
    float cut = saturate((60 - _CutHeight) / 40);                                   // a house that is still whole keeps its colours
    float shade = cut * saturate(1 - (_CutHeight - height) / CUT_SHADE) * .75;
#if defined(VARYINGS_NEED_CULLFACE)
    bool inside = !input.isFrontFace;
#else
    bool inside = false;
#endif
    if (inside)
    {
        surfaceData.normalWS = float3(0, 1, 0);
        surfaceData.geomNormalWS = surfaceData.normalWS;
        surfaceData.perceptualSmoothness = .05;
        surfaceData.metallic = 0;
        surfaceData.specularOcclusion = 0;
        surfaceData.ambientOcclusion = .3;
        shade = .94;
    }
    surfaceData.baseColor *= 1 - shade;
    builtinData.emissiveColor *= 1 - shade;
#endif
}
