// Full-screen 3-colour sky with optional stars (night) and aurora ribbon. One cheap draw, no textures.
Shader "Fallaball/SkyGradient"
{
    Properties
    {
        _Top("Top", Color) = (0.3,0.6,1,1)
        _Mid("Mid", Color) = (0.6,0.85,1,1)
        _Bottom("Bottom", Color) = (0.9,0.97,1,1)
        _Night("Night", Range(0,1)) = 0
        _Aurora("Aurora", Range(0,1)) = 0
        _Scroll("Scroll", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top; half4 _Mid; half4 _Bottom; half _Night; half _Aurora; float _Scroll;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = float4(i.positionOS.x * 2.0, i.positionOS.y * 2.0 * _ProjectionParams.x, UNITY_RAW_FAR_CLIP_VALUE, 1.0);
                o.uv = i.uv;
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half4 frag(Varyings i) : SV_Target
            {
                float y = i.uv.y;
                half3 col = y > 0.5 ? lerp(_Mid.rgb, _Top.rgb, (y - 0.5) * 2.0) : lerp(_Bottom.rgb, _Mid.rgb, y * 2.0);
                // stars
                float2 g = float2(i.uv.x * 40.0, (i.uv.y + _Scroll * 0.02) * 90.0);
                float2 cell = floor(g);
                float h = Hash(cell);
                float2 f = frac(g) - 0.5;
                float star = step(0.965, h) * smoothstep(0.28, 0.0, length(f)) * (0.5 + 0.5 * sin(_Time.y * 2.0 + h * 50.0));
                col += star * _Night * saturate((y - 0.25) * 2.0);
                // aurora ribbon
                float band = smoothstep(0.22, 0.0, abs(y - 0.72 - sin(i.uv.x * 6.0 + _Time.y * 0.25) * 0.05));
                half3 aur = lerp(half3(0.25, 1.0, 0.7), half3(0.5, 0.35, 1.0), saturate(i.uv.x + sin(_Time.y * 0.2) * 0.2));
                col += aur * band * _Aurora * 0.75;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
