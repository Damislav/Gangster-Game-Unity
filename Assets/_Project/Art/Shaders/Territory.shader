// Full screen pass for the zoomed out city. It rebuilds the world position of every pixel from depth and paints the buildings of
// each family in its colour. Streets and pavements stay neutral, and a building under attack shows the colours of both sides. It runs before post processing, so borders bloom and edges are anti-aliased.
Shader "Hidden/Rossi/Territory"
{
    HLSLINCLUDE
    #pragma vertex Vert
    #pragma target 4.5
    #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch

    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/NormalBuffer.hlsl"

    #define SEATS 64
    static const float3 Gold = float3(.85, .58, .22);

    int _Count;
    float _Blend, _Clock;
    float4 _District;
    float4 _Seats[SEATS];       // x, z of the building, spread of the new colour, highlight
    float4 _Halves[SEATS];      // half width and half depth of the building
    float4 _Now[SEATS];         // colour, family + 1
    float4 _Old[SEATS];
    float4 _Rival[SEATS];       // colour of the attacker, strength

    float3 WorldAt(uint2 pixel, out bool sky)
    {
        pixel = min(pixel, (uint2)_ScreenSize.xy - 1);
        float depth = LoadCameraDepth(pixel);
        sky = depth == UNITY_RAW_FAR_CLIP_VALUE;
        PositionInputs at = GetPositionInput(pixel, _ScreenSize.zw, depth, UNITY_MATRIX_I_VP, UNITY_MATRIX_V);
        return GetAbsolutePositionWS(at.positionWS);
    }

    // Dark pencil line where a roof ends above the street.
    float Pencil(uint2 pixel, float height)
    {
        bool none;
        uint reach = max(1, (uint)(_ScreenSize.y / 1080 + .5));
        float step = max(abs(WorldAt(pixel + uint2(reach, 0), none).y - height), abs(WorldAt(pixel + uint2(0, reach), none).y - height));
        return smoothstep(1.2, 4, step);
    }

    // Metres to the walls of a building, negative inside.
    float Walls(float2 ground, int i)
    {
        float2 d = abs(ground - _Seats[i].xy) - _Halves[i].xy;
        return length(max(d, 0)) + min(max(d.x, d.y), 0);
    }

    float Edge(float metres, float from, float to) { return 1 - smoothstep(from, to, metres); }

    float4 Paint(Varyings input) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
        uint2 pixel = (uint2)input.positionCS.xy;
        float3 scene = CustomPassLoadCameraColor(pixel, 0);
        bool sky;
        float3 at = WorldAt(pixel, sky);
        float2 ground = at.xz;

        // ------------------------------------------------ whose ground is this
        // Every pixel knows the closest building and the metres to its walls.
        int own = 0;
        float near = 1e6, next = 1e6, outline = 0, inner = 0;
        for (int i = 0; i < _Count; i++)
        {
            float metres = Walls(ground, i);
            outline = max(outline, _Seats[i].w * Edge(abs(metres - .1), .28, .55));
            inner = max(inner, _Seats[i].w * step(metres, .1));
            if (metres < near) { next = near; near = metres; own = i; }
            else next = min(next, metres);
        }
        float lot = (next - near) * .5;             // 0 on the line between two addresses

        // Only the building itself takes a colour: its walls and roof, and what hangs over the pavement above head height.
        // Cars, lamps and people in front of it stay part of the street.
        float roof = max(Edge(near, .35, .55) * smoothstep(.35, .8, at.y), Edge(near, 1.6, 1.9) * smoothstep(2.7, 3.2, at.y));

        // ------------------------------------------------ light and structure
        NormalData surface;
        DecodeFromNormalBuffer(pixel, surface);
        float lit = .30 + .78 * saturate(dot(surface.normalWS, normalize(float3(-.5, .72, .48))));
        float grey = dot(scene, float3(.2126, .7152, .0722));
        grey = grey / (grey + .22);                 // the same range at noon and at midnight
        float shade = lit * (.50 + .95 * grey);
        float pencil = Pencil(pixel, at.y);

        // ------------------------------------------------ the district
        float4 seat = _Seats[own];
        float centre = distance(ground, seat.xy);
        float spread = seat.z * 26;
        float flooded = smoothstep(spread, spread - 3, centre);
        float wave = seat.z < 1 ? exp(-abs(centre - spread + 1.5) * .8) * (1 - seat.z) : 0;
        float3 family = lerp(_Old[own].rgb, _Now[own].rgb, flooded);
        float taken = _Now[own].w > 0 ? 1 : 0;

        // Two families fight over this building: both colours share it in broad bands, and the attacker's bands breathe.
        float bands = smoothstep(.46, .54, abs(frac((ground.x + ground.y) * .11 - _Clock * .10) - .5) * 2);
        float fight = _Rival[own].w;
        family = lerp(family, _Rival[own].rgb * (1.05 + .22 * sin(_Clock * 4)), bands * fight);
        taken = max(taken, bands * fight);

        // The ground is a plain city map in ink on dark paper. It belongs to nobody.
        float3 street = float3(.052, .055, .062) * (.70 + 1.1 * grey);
        float3 free = float3(.27, .26, .235) * shade;                               // a house that pays nobody
        float3 dye = lerp(dot(family, float3(.2126, .7152, .0722)), family, .80);   // period inks are never pure
        float3 held = dye * (.16 + shade * 1.6) + .035 * shade;                                // paint on brick: strong, with the drawing of the roof in it
        float3 map = lerp(street, lerp(free, held, taken), roof);
        map *= 1 - .72 * pencil;
        map *= 1 - .45 * Edge(lot, .05, .16) * roof;                                // a dark joint between two neighbours

        // The foot of a held building glows a little, so its colour is easy to find between dark streets.
        map += family * taken * (1 - roof) * exp(-max(near, 0) * 1.7) * .16;
        map += (family + .12) * wave * roof * 1.6;

        // The chosen building glows as a whole, with a line of gold along its edge. Walls seen from the side stay darker than the line.
        map *= 1 + .8 * inner;
        map += Gold * (outline * (roof > .5 && surface.normalWS.y < .5 ? .35 : 1.7) + inner * .06);

        // ------------------------------------------------ the rest of the city
        float2 outside = abs(ground) - _District.xy;
        float beyond = length(max(outside, 0)) + min(max(outside.x, outside.y), 0);
        float inside = Edge(beyond, -.05, .05);
        float3 city = float3(.150, .172, .215) * shade * (1 - .6 * pencil) * lerp(.26, 1, exp(-max(beyond, 0) * .020)) * .55;
        if (sky) city = float3(.012, .014, .019);
        map = lerp(city, map, inside);
        map += Gold * (Edge(abs(beyond + .2), .18, .42) * .22 + exp(-abs(beyond) * .5) * .05) * (1 - roof);

        // ------------------------------------------------ the colour grows out of every address while the camera rises
        float front = _Blend * 46;
        float grown = lerp(smoothstep(0, 1, _Blend), smoothstep(front, front - 9, centre), inside);
        float crest = inside * exp(-abs(centre - front + 4) * .5) * (1 - _Blend) * saturate(_Blend * 5);
        float3 result = lerp(scene, map, grown) + lerp(float3(.10, .10, .11), family * taken, roof) * crest * .9;
        return float4(max(result, 0), 1);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" }
        Pass
        {
            Name "Territory"
            ZWrite Off
            ZTest Always
            Blend Off
            Cull Off
            HLSLPROGRAM
            #pragma fragment Paint
            ENDHLSL
        }
    }
    Fallback Off
}
