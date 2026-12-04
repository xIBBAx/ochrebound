// The stitch's ink (4 Dec 2026, World.StitchInk): the seam (a lightning-jagged filament from where a child stood to
// where it stands), the impact frame's burst, and a husk's threads. A ribbon: u runs along it from where the child left,
// v -1..1 across. A core and a rim, hard-edged (anti-aliased by the derivative of v): ink on paper. Nothing here fades:
//   a seam snaps shut by cutting away everything behind _InkShape.x (it closes toward the child);
//   threads (_InkShape.w = 1) run out to their end and are then pulled through after it, each on its own beat
//   (TEXCOORD1.x), by the husk's age _InkShape.z.
Shader "Ochrebound/StitchInk"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float2 beat : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float beat : TEXCOORD1; };

            float4 _InkCore, _InkRim;   // linear colours
            float4 _InkShape;           // x: closed up to this u, y: the core's share of the half-width, z: threads' age, w: 1 = threads

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS);
                o.uv = i.uv;
                o.beat = i.beat.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float v = abs(i.uv.y);
                float aa = max(fwidth(i.uv.y), 1e-4) * 1.2;
                float edge = 1.0 - smoothstep(1.0 - aa, 1.0, v);
                float coreM = 1.0 - smoothstep(_InkShape.y - aa, _InkShape.y + aa, v);
                // a seam: open from _InkShape.x on; threads: out to `grow`, gone up to `gone`
                float q = saturate((_InkShape.z - i.beat) / max(1.0 - i.beat, 1e-3));
                float grow = smoothstep(0.0, 0.45, q) * 1.002;
                float gone = pow(smoothstep(0.3, 1.0, q), 1.3) * 1.002;
                float isThread = step(0.5, _InkShape.w);
                float lo = lerp(_InkShape.x, gone, isThread);
                float hi = lerp(2.0, grow, isThread);
                float open = step(lo, i.uv.x) * step(i.uv.x, hi);
                half3 col = lerp(_InkRim.rgb, _InkCore.rgb, coreM);
                return half4(col, edge * open);
            }
            ENDHLSL
        }
    }
}
