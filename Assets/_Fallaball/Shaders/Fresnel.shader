// Translucent bubble used for the Shield: bright rim, faint body.
Shader "Fallaball/Fresnel"
{
    Properties
    {
        _Color("Color", Color) = (0.2,0.9,0.8,1)
        _Power("Power", Range(0.5, 6)) = 2.2
        _Body("Body Alpha", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Power; half _Body;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndv = saturate(dot(n, v));
                half f = pow(1.0h - ndv, _Power);
                // energy-shield look: triangular lattice lines, a travelling highlight band and a bright rim
                float2 p = n.xy * 5.5;
                float s1 = abs(frac(dot(p, float2(1, 0))) - 0.5);
                float s2 = abs(frac(dot(p, float2(0.5, 0.866))) - 0.5);
                float s3 = abs(frac(dot(p, float2(-0.5, 0.866))) - 0.5);
                half lines = 1.0h - smoothstep(0.0h, 0.07h, min(s1, min(s2, s3)));
                half band = smoothstep(0.82h, 1.0h, sin(n.y * 3.2 - _Time.y * 2.4) * 0.5h + 0.5h);
                half3 col = lerp(_Color.rgb, half3(1, 1, 1), saturate(f * 0.9h + lines * 0.5h + band * 0.6h));
                half a = saturate(_Body + f * 0.85h + lines * 0.22h * ndv + band * 0.18h);
                return half4(col, a * _Color.a);
            }
            ENDHLSL
        }
    }
}
