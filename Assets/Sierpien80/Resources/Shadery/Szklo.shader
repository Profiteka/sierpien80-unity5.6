Shader "Sierpien80/Szklo"
{
    // Szyby kabiny: kurz widać pod słońce, a niebo odbija się tym mocniej, im bardziej z boku patrzymy.
    Properties
    {
        _Dust ("Kurz", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Wspolne.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Dust;
            CBUFFER_END

            struct Wierzcholek
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 place : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(i.position.xyz);
                o.screen = TransformWorldToHClip(o.place);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 toEye = GetWorldSpaceNormalizeViewDir(i.place);
                half3 normal = normalize(i.normal);
                normal = dot(normal, toEye) < 0.0h ? -normal : normal;
                half edge = 1.0h - saturate(dot(normal, toEye));
                half fresnel = 0.025h + 0.6h * edge * edge * edge * edge * edge;
                half3 bounce = reflect(-toEye, normal);
                // W szybie odbija się wnętrze kabiny, dlatego odbicie jest ciemne i ciepłe.
                half3 mirror = SkyReflection(bounce) * 0.35h;
                half4 smear = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * float2(0.9, 0.35));
                half4 spots = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 2.7);
                float2 toEdge = min(i.uv, 1.0 - i.uv);
                half corner = smoothstep(0.22h, 0.0h, min(toEdge.x, toEdge.y));
                half dust = saturate(smoothstep(0.45h, 0.85h, smear.r) * 0.35h + smoothstep(0.62h, 0.9h, spots.g) * 0.3h + corner * (0.35h + 0.5h * smear.g)) * _Dust;
                half towardsSun = saturate(dot(-toEye, _SunDir.xyz));
                half3 dustColor = _SkyLight.rgb * 0.35h + _SunColor.rgb * (0.12h + 0.5h * towardsSun * towardsSun * towardsSun);
                half cover = saturate(dust * 0.2h);
                return half4(SoftClip(dustColor * dust * 0.2h + mirror * fresnel), saturate(cover + fresnel * 0.6h));
            }
            ENDHLSL
        }
    }
}
