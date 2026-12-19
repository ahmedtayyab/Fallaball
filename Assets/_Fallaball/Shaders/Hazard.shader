// Hazards are always warm striped surfaces. Stripes use WORLD position so every hazard shares one batched material
// regardless of its scale. Shape + pattern (not colour alone) marks danger for colour-blind players.
Shader "Fallaball/Hazard"
{
    Properties
    {
        _ColorA("Stripe A", Color) = (1,0.42,0.34,1)
        _ColorB("Stripe B", Color) = (1,0.82,0.78,1)
        _Scale("Stripe Scale", Float) = 0.9
        _Flash("Warning Flash", Range(0,1)) = 0
        _Round("Corner Radius", Float) = 0.2
        _Bevel("Bevel Width", Float) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA; half4 _ColorB; half _Scale; half _Flash; float _Round; float _Bevel;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 ps : TEXCOORD2; float3 nOS : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.ps = i.positionOS.xyz * sc; o.nOS = i.normalOS;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half edge = 1.0h;
                if (_Round > 0.0)
                {
                    float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                    float2 h = 0.5 * sc.xy;
                    float r = min(_Round, min(h.x, h.y) - 0.001);
                    float2 p = i.ps.xy;
                    float2 q = abs(p) - (h - r);
                    float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
                    clip(-d + 0.003);
                    if (abs(i.nOS.z) > 0.5)
                    {
                        half band = saturate(1.0 - (-d) / max(0.001, _Bevel)); band *= band;
                        float2 dir = (q.x > 0.0 && q.y > 0.0) ? normalize(q) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
                        dir *= sign(p);
                        n = normalize(n + TransformObjectToWorldDir(float3(dir, 0.0)) * band * 1.25h);
                        edge = lerp(1.0h, 0.92h, band);
                    }
                }
                half s = frac((i.positionWS.x + i.positionWS.y) * _Scale * 0.5h);
                half band = step(0.5h, s);
                half3 albedo = lerp(_ColorA.rgb, _ColorB.rgb, band);
                Light l = GetMainLight();
                half wrap = saturate(dot(n, l.direction)) * 0.45h + 0.55h;
                half3 col = edge * albedo * max(l.color * wrap * 0.6h + SampleSH(n) * 0.8h, half3(0.7h, 0.7h, 0.7h)); // hazards stay vivid in every atmosphere
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                col += _ColorA.rgb * pow(1.0h - saturate(dot(n, v)), 2.5h) * 0.45h; // warm rim keeps hazards readable in every atmosphere
                col = lerp(col, half3(1, 0.95, 0.8), _Flash);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
