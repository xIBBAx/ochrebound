// The street's shadows, laid once (OchreShadowSystem, owner 29 Nov 2026): a quad at the contact shadows' sorting place
// (over the paving, under the children and every occluder) multiplies the painting by a gouache shadow tint, as deep as the
// merged coverage says. Never black: a cool indigo-ochre in the afternoon street, a warm burnt umber near the forge and the
// oven (their warm light rims the shade). Coverage from the single-channel target (_OchreShTex, by world rect), or, on the
// Eco tier (no target at all), evaluated here from up to 8 merged contact ovals (_OchreShEll: centre xy, half-size xy).
Shader "Hidden/Ochrebound/ShadowComposite"
{
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _OCHRE_SH_TARGET
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Unused; CBUFFER_END
            // globals (one composite; OchreShadowSystem sets them every frame)
            TEXTURE2D(_OchreShTex); SAMPLER(sampler_OchreShTex); float4 _OchreShRect;   // the coverage's world rect: min xy, 1/size
            float4 _OchreShEll[8]; float4 _OchreShEllA[2]; float _OchreShEllN;
            float4 _OchreShWarm[3]; half4 _OchreShCool; half4 _OchreShHot;
            float4 _OchreStand;             // the menu's street as it is built (MenuStreet): y how far it wears these shadows itself (OchreStreetShade.hlsl)
            struct A { float3 p : POSITION; };
            struct V { float4 p : SV_POSITION; float2 w : TEXCOORD0; };
            V vert(A v)
            {
                V o; float3 wp = TransformObjectToWorld(v.p); o.p = TransformWorldToHClip(wp); o.w = wp.xy;
                if (_OchreStand.y >= 0.999) o.p = float4(2.0, 2.0, 2.0, 1.0);    // the street stands and wears them itself: no triangle at all
                return o;
            }
            half Ovals(float2 w)
            {
                half c = 0;
                [loop] for (int k = 0; k < 8; k++)
                {
                    if (k >= (int)_OchreShEllN) break;
                    float4 e = _OchreShEll[k];
                    float r = length((w - e.xy) / max(e.zw, 1e-4));
                    half a = (k < 4 ? _OchreShEllA[0][k] : _OchreShEllA[1][k - 4]);
                    c = max(c, saturate((1.0 - r) / 0.14) * a);
                }
                return c;
            }
            half4 frag(V i) : SV_Target
            {
            #if defined(_OCHRE_SH_TARGET)
                // by world position, through the rect the coverage was drawn with (no screen-space flip to differ by API)
                half cover = SAMPLE_TEXTURE2D(_OchreShTex, sampler_OchreShTex, (i.w - _OchreShRect.xy) * _OchreShRect.zw).r;
            #else
                half cover = Ovals(i.w);
            #endif
                half warm = 0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float4 h = _OchreShWarm[k];                    // xy light, z radius, w strength (0 = none)
                    warm = max(warm, h.w * saturate(1.0 - length(i.w - h.xy) / max(h.z, 1e-3)));
                }
                half3 tint = lerp(_OchreShCool.rgb, _OchreShHot.rgb, warm);
                return half4(lerp(half3(1, 1, 1), tint, saturate(cover) * (1.0 - (half)_OchreStand.y)), 1);
            }
            ENDHLSL
        }
    }
}
