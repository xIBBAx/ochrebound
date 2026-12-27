// Night of the Basin: light that adds (stars, the moon, a shooting star, lit windows, banked embers), faded and tinted by
// the SpriteRenderer's own colour. Unity 6 passes a sprite's colour as unity_SpriteColor, not in the vertex colour, so
// this reads it (SpriteAdditive, the day's shafts and motes, does not, and keeps its look exactly). The stars' material
// sets _MoonHole: no star shines through the moon's disk (_OchreMoonWorld, set by NightOfTheBasin: centre xy, radius z),
// nor through a painted cloud (_StarMask: clear sky 1, cloud 0, baked from the sky plane's own painting by NightBuilder, in
// the sky plane's coordinates; _OchreSkyOrigin is where that plane is in the world now).
Shader "Ochrebound/NightGlow"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} _Intensity ("Intensity", Range(0, 4)) = 1 _MoonHole ("Hidden behind the moon (stars)", Float) = 0
                 _StarMask ("Clear sky (stars)", 2D) = "white" {} _StarMaskRect ("Clear-sky mask rect, sky-plane local (x, y, w, h)", Vector) = (0, 0, 1, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Assets/Ochrebound/Shaders/OchreOrbit.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) half _Intensity; half _MoonHole; float4 _StarMaskRect; CBUFFER_END
            float4 _OchreMoonWorld, _OchreSkyOrigin;
            TEXTURE2D(_StarMask); SAMPLER(sampler_StarMask);
            struct A { float3 positionOS : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float2 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                o.p = TransformObjectToHClip(v.positionOS);
                o.c = v.c * unity_SpriteColor;
                o.uv = v.uv;
                o.w = OchreStreetXY(TransformObjectToWorld(v.positionOS));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.c;
                half hole = 1.0;
                if (_MoonHole > 0.5)
                {
                    if (_OchreMoonWorld.z > 0.0)
                        hole = smoothstep(_OchreMoonWorld.z * 0.97, _OchreMoonWorld.z * 1.05, distance(i.w, _OchreMoonWorld.xy));
                    float2 q = (i.w - _OchreSkyOrigin.xy - _StarMaskRect.xy) / max(_StarMaskRect.zw, 1e-3);
                    hole *= SAMPLE_TEXTURE2D(_StarMask, sampler_StarMask, q).r;      // no star through a cloud
                    hole *= OchreSkyEnd(i.w);
                }
                half3 light = t.rgb * (t.a * _Intensity * hole);
                if (max(light.r, max(light.g, light.b)) <= 0.0) discard;      // it is added: where there is none the picture stays as it is (between the stars, 97 parts in 100)
                return half4(light, 0);
            }
            ENDHLSL
        }
    }
}
