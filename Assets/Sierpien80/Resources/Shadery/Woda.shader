Shader "Sierpien80/Woda"
{
    // Morze: fale z szumu, odbite niebo i statki, ścieżka słońca i jaśniejsza woda tam, gdzie światło wpada w falę.
    Properties
    {
        _Deep ("Głęboka woda", Color) = (0.05, 0.1, 0.16, 1)
        _Lit ("Woda pod słońce", Color) = (0.12, 0.2, 0.22, 1)
        _Glitter ("Barwa ścieżki słońca", Color) = (1, 0.85, 0.6, 1)
        _Swell ("Wysokość fal", Float) = 1
        _FogShare ("Udział mgły", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+3" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Wspolne.hlsl"

            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);
            TEXTURE2D(_SeaMirrorTex);
            float4x4 _SeaMirrorView;
            half _SeaMirrorShare;
            float4 _SunSeen; // strona, w której widać tarczę słońca

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Lit;
                half4 _Glitter;
                half _Swell;
                half _FogShare;
            CBUFFER_END

            struct Wierzcholek
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 place : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(i.position.xyz);
                o.screen = TransformWorldToHClip(o.place);
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 way = GetCameraPositionWS() - i.place;
                float away = length(way);
                float3 toEye = way / away;
                float2 p = i.place.xz;
                float t = _Time.y;
                // Długa fala, średnia i drobna zmarszczka. Każda płynie w trochę inną stronę.
                half4 big = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p / 210.0 + float2(0.0042, 0.0025) * t);
                half4 mid = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, float2(p.x * 0.88 - p.y * 0.47, p.x * 0.47 + p.y * 0.88) / 71.0 - float2(0.009, 0.004) * t);
                half4 small = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, float2(p.x * 0.42 + p.y * 0.91, p.y * 0.42 - p.x * 0.91) / 23.0 + float2(0.017, -0.021) * t);
                half2 slope = (big.xy * 2.0h - 1.0h) * 0.5h + (mid.xy * 2.0h - 1.0h) * 0.55h + (small.xy * 2.0h - 1.0h) * 0.4h;
                float3 normal = normalize(float3(slope.x * 0.16 * _Swell, 1.0, slope.y * 0.16 * _Swell));

                half nv = max(0.05h, dot(normal, toEye));
                half edge = 1.0h - nv;
                half fresnel = 0.02h + 0.80h * edge * edge * edge * edge * edge;
                float3 bounce = reflect(-toEye, normal);
                bounce.y = abs(bounce.y) + 0.015;
                bounce = normalize(bounce);
                half3 mirror = SkyGradient(bounce.y);
                half nearSun = saturate(dot(bounce, _SunSeen.xyz));
                mirror += _Glitter.rgb * (pow(nearSun, 14.0h) * 0.5h);
                float4 seen = mul(_SeaMirrorView, float4(i.place, 1.0));
                float2 spot = seen.xy / max(0.0001, seen.w) * 0.5 + 0.5;
                spot += slope * half2(0.012h, 0.03h);
                half inside = _SeaMirrorShare * step(0.0, seen.w) * saturate(min(min(spot.x, 1.0 - spot.x), min(spot.y, 1.0 - spot.y)) * 16.0);
                half4 scene = SAMPLE_TEXTURE2D_LOD(_SeaMirrorTex, sampler_LinearClamp, spot, 0);
                mirror = lerp(mirror, scene.rgb, scene.a * inside * 0.85h);

                // Grzbiet fali prześwietlony słońcem jest jaśniejszy i bardziej zielony.
                half crest = saturate(big.b * 0.5h + mid.b * 0.5h - 0.35h);
                half through = saturate(0.35h + 0.65h * dot(-toEye.xz, normalize(_SunSeen.xz)));
                half3 body = lerp(_Deep.rgb, _Lit.rgb, crest * (0.45h + 0.8h * through));
                half3 color = lerp(body, mirror, fresnel);

                // Ścieżka słońca: łagodny blask i iskry na drobnych falach.
                float3 sharp = normalize(float3(slope.x * 0.3h + (small.a - 0.5h) * 0.22h, 1.0h, slope.y * 0.3h + (mid.a - 0.5h) * 0.22h));
                float3 spark = reflect(-toEye, sharp);
                float hit = saturate(dot(spark, _SunSeen.xyz));
                half sparkle = smoothstep(0.9975, 0.9996, hit) * saturate(1.4h - away * 0.0002h);
                half path = pow(saturate(dot(normalize(float3(bounce.x, max(0.03, bounce.y * 0.55), bounce.z)), _SunSeen.xyz)), 260.0);
                color += _Glitter.rgb * (sparkle * 2.6h + path * 0.9h);

                half4 fog = FogTowards(i.place);
                color = lerp(color, fog.rgb, fog.a * _FogShare);
                return Finish(color, i.screen.xy);
            }
            ENDHLSL
        }
    }
}
