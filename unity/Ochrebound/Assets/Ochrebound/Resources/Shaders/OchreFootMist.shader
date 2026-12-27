// The only displaced coordinates belong to the two mist sprites over the paving.
// The painted street, legs, type and frame buffer are never sampled.
Shader "Hidden/Ochrebound/FootMist"
{
    Properties { [PerRendererData] _MainTex ("Mist", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_OchreWindTex); SAMPLER(sampler_OchreWindTex);
            float4 _OchreWindWorld;

            struct Attr { float3 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Vary { float4 pos : SV_POSITION; half4 col : COLOR; float3 uv : TEXCOORD0; float3 ray : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Vary Vert(Attr v)
            {
                Vary o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                SetUpSpriteInstanceProperties();
                v.pos = UnityFlipSprite(v.pos, unity_SpriteProps.xy);
                float3 wp = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(wp);
                o.ray = wp - _WorldSpaceCameraPos;
                o.col = v.col * unity_SpriteColor;
                // The CPU samples both ends of the street. Address texel centres.
                float along = (wp.x - _OchreWindWorld.x) * _OchreWindWorld.y;
                float halfCell = _OchreWindWorld.w;
                o.uv = float3(v.uv, lerp(halfCell, 1.0 - halfCell, along));
                return o;
            }

            half2 Pressure(float x)
            {
                return SAMPLE_TEXTURE2D_LOD(_OchreWindTex, sampler_OchreWindTex, float2(x, 0.5), 0).ba;
            }

            half4 Frag(Vary i) : SV_Target
            {
                float2 uv = i.uv.xy;
                float foot = 0.0, lip = 0.0;
                float halfCell = _OchreWindWorld.w;
                // Uniform across the draw. A quiet street needs only the sprite read.
                UNITY_BRANCH if (halfCell > 0.0)
                {
                    // Hold the opening over the stone. As the lip rises it leans a
                    // little downwind and spreads across adjacent samples.
                    float x = i.uv.z;
                    float shift = uv.y * halfCell;
                    half2 centre = Pressure(x + shift);
                    half2 left = Pressure(x + shift * 2.0 - 1.44 * halfCell);
                    half2 right = Pressure(x + shift * 2.0 + 1.44 * halfCell);
                    half2 crown = centre * 0.5 + (left + right) * 0.25;
                    foot = Pressure(x).x * (1.0 - smoothstep(0.26, 0.82, uv.y));
                    lip = 1.0 - crown.y;
                    uv.y += (0.105 * foot - 0.63 * lip) * uv.y * (1.0 - uv.y);
                    foot = max(foot, 0.60 * crown.x);
                }
                half4 mist = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * i.col;
                mist.a = saturate(mist.a * (1.0 - 0.95 * foot) * (1.0 + 0.24 * lip));
                // The menu looks down the street: along the sheet its wisps would be squeezed into upright flames. It thins out there,
                // as mist does with distance. From the street's own camera (never past 58 degrees) the factor is exactly 1.
                mist.a *= smoothstep(0.08, 0.52, abs(i.ray.z) / max(length(i.ray), 1e-3));
                return mist;
            }
            ENDHLSL
        }
    }
}
