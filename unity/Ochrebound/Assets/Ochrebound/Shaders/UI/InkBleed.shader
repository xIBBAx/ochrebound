// The way from the title's ink drawing into the game (28 Nov 2026, Gemini's "capillary" spec, the owner's ink folio):
// the watercolour twin of the drawing (_MainTex) arrives in the order of the bleed map (_Bleed: 0 first .. 1 last): the
// drawing's busiest ink first, spreading in soft blooms, a slightly darker pigment rim at the wet front, as wash pools
// at its edge on thirsty paper. _T runs 0 -> 1. UI shader (UGUI RawImage), one pass, WebGL 2 safe.
Shader "Ochrebound/UI/InkBleed"
{
    Properties
    {
        [PerRendererData] _MainTex("Colour", 2D) = "white" {}
        _Bleed("Bleed order", 2D) = "gray" {}
        _T("Progress", Range(0, 1)) = 0
        _Soft("Softness", Range(0.01, 0.5)) = 0.12
        _Rim("Pigment rim", Range(0, 1)) = 0.3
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
            sampler2D _MainTex, _Bleed; float4 _MainTex_ST; float _T, _Soft, _Rim; fixed4 _Color;
            struct a2v { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(a2v v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color * _Color; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float b = tex2D(_Bleed, i.uv).r;
                float t = _T * (1.0 + _Soft);
                float a = smoothstep(b - _Soft, b, t);
                float front = saturate(a * (1.0 - a) * 4.0);
                c.rgb *= 1.0 - _Rim * 0.35 * front;
                c.a *= a * i.color.a;
                c.rgb *= i.color.rgb;
                return c;
            }
            ENDCG
        }
    }
}
