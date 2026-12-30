Shader "Sierpien80/Plasko"
{
    // Napisy, znaki i poświaty: barwa bez światła sceny.
    Properties
    {
        [NoScaleOffset] _Map ("Obraz", 2D) = "white" {}
        _Tint ("Barwa", Color) = (1, 1, 1, 1)
        _Strength ("Siła", Float) = 1
        _Kind ("0 gładkie, 1 obraz, 2 okrągła poświata, 3 łuna pasma", Float) = 0
        _FogShare ("Udział mgły", Float) = 0
        _FadeNear ("Znika bliżej niż", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _From ("Mieszanie źródła", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _To ("Mieszanie tła", Float) = 0
        [Enum(Off, 0, On, 1)] _Writes ("Zapis głębi", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _Test ("Test głębi", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Ukrywane ściany", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite [_Writes]
            ZTest [_Test]
            Blend [_From] [_To]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Wspolne.hlsl"

            TEXTURE2D(_Map);
            SAMPLER(sampler_Map);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Strength;
                half _Kind;
                half _FogShare;
                half _FadeNear;
                half _From;
                half _To;
                half _Writes;
                half _Test;
                half _Cull;
            CBUFFER_END

            struct Wierzcholek
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 place : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(i.position.xyz);
                o.screen = TransformWorldToHClip(o.place);
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = _Tint;
                if (_Kind > 0.5h && _Kind < 1.5h)
                {
                    color *= SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                }
                else if (_Kind > 1.5h && _Kind < 2.5h)
                {
                    // Jasny środek i coraz słabszy krąg aż do zera na brzegu.
                    half r = length(i.uv * 2.0 - 1.0);
                    half inside = saturate(1.0h - r);
                    color.a *= inside * inside * (0.28h + 0.72h * inside * inside * inside) + smoothstep(0.16h, 0.05h, r) * 0.5h;
                }
                else if (_Kind > 2.5h)
                {
                    half across = 1.0h - abs(i.uv.x * 2.0h - 1.0h);
                    color.a *= across * across * i.uv.y * i.uv.y;
                }
                color.a *= _Strength;
                if (_FadeNear > 0.0h)
                {
                    color.a *= saturate(length(GetCameraPositionWS() - i.place) / _FadeNear - 0.4h);
                }
                half4 fog = FogTowards(i.place);
                color.rgb = lerp(color.rgb, _To > 0.5h && _To < 1.5h ? color.rgb : fog.rgb, fog.a * _FogShare);
                color.a *= _To > 0.5h && _To < 1.5h ? 1.0h - fog.a * _FogShare : 1.0h;
                return color;
            }
            ENDHLSL
        }
    }
}
