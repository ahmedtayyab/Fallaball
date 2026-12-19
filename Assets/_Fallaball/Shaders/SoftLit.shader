// Soft, matte "diorama" lighting: half-Lambert + SH ambient + rim light. No shadows, one pass: cheap on mobile.
Shader "Fallaball/SoftLit"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _RimColor("Rim Color", Color) = (1,1,1,1)
        _RimPower("Rim Power", Range(0.5, 8)) = 3
        _RimStrength("Rim Strength", Range(0, 2)) = 0.35
        _EmissionColor("Emission", Color) = (0,0,0,0)
        _MainTex("Texture", 2D) = "white" {}
        _TexMix("Texture Mix", Range(0, 1)) = 0
        _Shade("Shade Softness", Range(0, 1)) = 0.55
        _UseVertexColor("Use Vertex Color", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _Round("Corner Radius (object space, world units)", Float) = 0
        _Bevel("Bevel Width", Float) = 0.2
        _TexScale("Texture Scale", Float) = 0.5
        _VGrad("Vertical Gradient", Range(0, 1)) = 0
        _Spec("Specular", Range(0, 2)) = 0
        _Gloss("Gloss", Range(4, 256)) = 48
        _Glint("Fixed Glint", Range(0, 1.5)) = 0
        _Env("Sky Reflection", Range(0, 1.5)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half4 _EmissionColor;
                half _TexMix;
                half _Shade;
                half _UseVertexColor;
                float _Round; float _Bevel; float _TexScale; half _VGrad; half _Spec; half _Gloss; half _Glint; half _Env;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float3 positionWS : TEXCOORD2; half4 color : COLOR; float3 ps : TEXCOORD3; float3 nOS : TEXCOORD4; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                o.color = i.color;
                float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.ps = i.positionOS.xyz * sc;
                o.nOS = i.normalOS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                float2 texUV = i.uv;
                half edgeShade = 1.0h;
                if (_Round > 0.0)
                {
                    float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                    float2 h = 0.5 * sc.xy;
                    float r = min(_Round, min(h.x, h.y) - 0.001);
                    float2 p = i.ps.xy;
                    float2 q = abs(p) - (h - r);
                    float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
                    clip(-d + 0.003);
                    bool front = abs(i.nOS.z) > 0.5;
                    if (front)
                    {
                        half band = saturate(1.0 - (-d) / max(0.001, _Bevel));
                        band = band * band;
                        float2 dir = (q.x > 0.0 && q.y > 0.0) ? normalize(q) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
                        dir *= sign(p);
                        float3 dirWS = TransformObjectToWorldDir(float3(dir, 0.0));
                        n = normalize(n + dirWS * band * 1.25h);
                        edgeShade = lerp(1.0h, 0.93h, band);
                    }
                    texUV = front ? i.ps.xy : (abs(i.nOS.x) > 0.5 ? float2(i.ps.z, i.ps.y) : float2(i.ps.x, i.ps.z));
                    texUV *= _TexScale;
                    edgeShade *= lerp(1.0h - _VGrad * 0.5h, 1.0h + _VGrad * 0.15h, saturate(i.ps.y / max(0.01, h.y * 2.0) + 0.5));
                }
                Light l = GetMainLight();
                half ndl = saturate(dot(n, l.direction));
                half wrap = lerp(ndl, ndl * 0.5h + 0.5h, _Shade);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, texUV);
                half3 albedo = lerp(_BaseColor.rgb, tex.rgb * _BaseColor.rgb, _TexMix);
                albedo *= lerp(half3(1, 1, 1), i.color.rgb, _UseVertexColor);
                half3 ambient = SampleSH(n);
                half3 lightTerm = max(l.color * wrap + ambient, half3(0.55h, 0.55h, 0.6h)); // floor keeps the ball/coins readable at night
                half3 col = albedo * lightTerm * edgeShade;
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim + _EmissionColor.rgb;
                if (_Spec > 0.0h || _Glint > 0.0h || _Env > 0.0h)
                {
                    half3 hv = normalize(l.direction + v);
                    half spec = pow(saturate(dot(n, hv)), _Gloss) * _Spec;
                    half3 g = normalize(half3(-0.35h, 0.65h, -0.7h));
                    half glint = smoothstep(0.90h, 0.965h, dot(n, normalize(g + v * 0.0h))) * _Glint;
                    half3 rv = reflect(-v, n);
                    half fres = 0.25h + 0.75h * pow(1.0h - saturate(dot(n, v)), 3.0h);
                    half3 env = lerp(half3(0.25h, 0.28h, 0.4h), half3(1.0h, 1.0h, 1.0h), saturate(rv.y * 0.5h + 0.5h)) * lerp(half3(1,1,1), l.color, 0.4h);
                    col = lerp(col, col * 0.7h + env * 0.55h, fres * _Env * 0.5h);
                    col += (spec + glint) * half3(1, 1, 1);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
