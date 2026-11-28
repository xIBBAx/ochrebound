// The pause page (28 Nov 2026, Gemini's spec): the frozen frame is drawn into the manuscript: its values mapped from
// iron-gall ink (#2A1B12) to parchment (#F3E9DC), its edges inked (luminance Sobel), mixed in by _Amount (0 -> 1).
Shader "Ochrebound/UI/SepiaSketch"
{
    Properties
    {
        [PerRendererData] _MainTex("Frame", 2D) = "white" {}
        _Amount("Amount", Range(0, 1)) = 0
        _Edge("Ink edges", Range(0, 2)) = 0.9
        _Color("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST, _MainTex_TexelSize; float _Amount, _Edge; fixed4 _Color;
            struct a2v { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(a2v v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color * _Color; return o; }
            float L(float2 uv) { return dot(tex2D(_MainTex, uv).rgb, float3(0.299, 0.587, 0.114)); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float2 d = _MainTex_TexelSize.xy * 1.5;
                float gx = L(i.uv + float2(d.x, 0)) - L(i.uv - float2(d.x, 0));
                float gy = L(i.uv + float2(0, d.y)) - L(i.uv - float2(0, d.y));
                float edge = saturate(sqrt(gx * gx + gy * gy) * 3.0 * _Edge);
                float l = pow(saturate(dot(c, float3(0.299, 0.587, 0.114))), 0.8);
                float3 ink = float3(0.165, 0.106, 0.071), paper = float3(0.953, 0.914, 0.863);
                float3 sepia = lerp(ink, paper, l) * (1.0 - 0.55 * edge);
                float3 o = lerp(c, sepia, _Amount);
                return fixed4(o, i.color.a);
            }
            ENDCG
        }
    }
}
