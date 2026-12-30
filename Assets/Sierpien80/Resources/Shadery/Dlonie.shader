Shader "Sierpien80/Dlonie"
{
    // Dłonie gracza: skóra przepuszcza trochę światła, więc cień na niej jest miękki i ciepły, a krawędź lekko świeci.
    Properties
    {
        _Skin ("Skóra", Color) = (0.77, 0.58, 0.48, 1)
        _Sleeve ("Rękaw", Color) = (0.13, 0.18, 0.28, 1)
        _InCab ("W kabinie", Float) = 0
        _Glow ("Podświetlenie", Float) = 0
        _LightScale ("Moc światła", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Wspolne.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Skin;
                half4 _Sleeve;
                half _InCab;
                half _Glow;
                half _LightScale;
            CBUFFER_END

            struct Wierzcholek
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
                half4 color : COLOR; // x cień w zagłębieniach, y rękaw, z paznokieć, w grubość
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 place : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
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
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 plain = normalize(i.normal);
                half4 pores = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 9.0);
                half4 blotch = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 1.1);
                half3 normal = Bumped(i.place, plain, i.uv, (half2(pores.a, pores.g) - 0.5h) * 0.28h);
                half3 toEye = GetWorldSpaceNormalizeViewDir(i.place);
                half sleeve = i.color.y;
                half3 skin = _Skin.rgb * (0.86h + 0.28h * blotch.r);
                // Knykcie i opuszki są bardziej różowe, a w zagłębieniach zostaje smar po pracy.
                skin = lerp(skin, skin * half3(1.06h, 0.86h, 0.83h), smoothstep(0.35h, 0.75h, blotch.g) * 0.6h);
                skin *= lerp(half3(0.42h, 0.36h, 0.34h), 1.0h, saturate(i.color.x * 1.35h));
                half3 cloth = _Sleeve.rgb * (0.7h + 0.6h * pores.g) * (0.55h + 0.45h * i.color.x);
                half3 albedo = lerp(skin, cloth, sleeve);

                half open = 1.0h;
                half facing = dot(normal, _SunDir.xyz);
                if (_InCab > 0.5h)
                {
                    open = SunInCab(i.place, plain);
                }
                // Światło pod skórą: czerwień sięga dalej w cień niż zieleń i błękit.
                half3 wrap = lerp(half3(0.38h, 0.24h, 0.2h), half3(0.1h, 0.1h, 0.1h), sleeve);
                half3 soft = saturate((facing + wrap) / (1.0h + wrap));
                half3 light = AmbientOn(normal) * (0.55h + 0.45h * i.color.x) * _LightScale;
                // Skóra nie bierze całej pomarańczy z lamp, bo sama jest ciepła.
                half3 lamps = LampsOn(i.place, normal);
                light += lerp(lamps, dot(lamps, half3(0.3h, 0.59h, 0.11h)) * half3(1.12h, 0.98h, 0.86h), 0.6h * (1.0h - sleeve));
                light += _SunColor.rgb * soft * open * _LightScale;
                // Cienkie palce prześwitują pod słońce.
                half through = saturate(dot(-toEye, _SunDir.xyz)) * saturate(-facing) * (1.0h - sleeve) * i.color.w;
                light += _SunColor.rgb * half3(0.9h, 0.22h, 0.1h) * through * 0.5h * open;

                half3 color = albedo * light;
                half edge = 1.0h - saturate(dot(normal, toEye));
                edge *= edge * edge;
                color += SkyReflection(reflect(-toEye, normal)) * edge * 0.22h;
                half gloss = lerp(0.028h, 0.0h, sleeve);
                color += _SunColor.rgb * gloss * Glint(normal, _SunDir.xyz, toEye, 0.42h) * saturate(facing) * open;
                color += half3(1.0h, 0.62h, 0.25h) * (edge * 1.4h + 0.05h) * _Glow;
                return Finish(color, i.screen.xy);
            }
            ENDHLSL
        }
    }
}
