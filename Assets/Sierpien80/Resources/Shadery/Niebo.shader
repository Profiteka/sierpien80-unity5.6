Shader "Sierpien80/Niebo"
{
    // Niebo z chmurami z szumu. Bryłą jest kula, a program odsuwa ją na sam koniec widzenia.
    Properties
    {
        _HaloColor ("Poświata słońca", Color) = (1, 0.84, 0.62, 1)
        _DiscColor ("Tarcza słońca", Color) = (1, 0.95, 0.79, 1)
        _CloudLit ("Chmury w słońcu", Color) = (1, 0.8, 0.72, 1)
        _CloudShade ("Chmury w cieniu", Color) = (0.6, 0.55, 0.7, 1)
        _CloudShape ("Chmury: skala, od, przejście, siła", Vector) = (0.16, 0.5, 0.2, 0.9)
        _CloudDrift ("Wiatr", Vector) = (0.0012, 0.0006, 0, 0)
        _DiscSize ("Rozmiar tarczy", Float) = 0.99955
        _Stars ("Gwiazdy", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Geometry+400" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Wspolne.hlsl"

            float4 _SunSeen;

            CBUFFER_START(UnityPerMaterial)
                half4 _HaloColor;
                half4 _DiscColor;
                half4 _CloudLit;
                half4 _CloudShade;
                float4 _CloudShape;
                float4 _CloudDrift;
                float _DiscSize;
                half _Stars;
            CBUFFER_END

            struct Wierzcholek
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 way : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.way = normalize(i.position.xyz);
                float3 place = GetCameraPositionWS() + o.way * 500.0;
                o.screen = TransformWorldToHClip(place);
                #if UNITY_REVERSED_Z
                o.screen.z = o.screen.w * 1.0e-7;
                #else
                o.screen.z = o.screen.w * 0.999999;
                #endif
                return o;
            }

            half Cloud(float2 uv)
            {
                half first = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv).r;
                half second = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 2.63 + _Time.y * _CloudDrift.yx * 0.7 + 0.31).r;
                half third = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv * 7.1 - _Time.y * _CloudDrift.xy * 0.9).g;
                return first * 0.58h + second * 0.29h + third * 0.13h;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 dir = normalize(i.way);
                half3 color = SkyGradient(max(0.0, dir.y));
                float towards = dot(dir, _SunSeen.xyz);
                float near = saturate(towards);
                half n4 = near * near;
                n4 *= n4;
                half n16 = n4 * n4;
                n16 *= n16;
                half halo = n4 * 0.16h + n16 * 0.22h + pow(near, 90.0h) * 0.4h + pow(near, 900.0h) * 0.55h;
                color += _HaloColor.rgb * (halo * _HaloColor.a);
                half disc = smoothstep(_DiscSize, _DiscSize + 0.00012, towards);
                color = lerp(color, _DiscColor.rgb * 1.6h, disc * _DiscColor.a);

                half high = dir.y;
                if (high > 0.004h)
                {
                    float2 uv = dir.xz / (high + 0.10) * _CloudShape.x + _Time.y * _CloudDrift.xy;
                    half dense = Cloud(uv);
                    half ahead = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv + normalize(_SunSeen.xz) * 0.035).r;
                    half cover = smoothstep(_CloudShape.y, _CloudShape.y + _CloudShape.z, dense);
                    // Brzeg od strony słońca jest jasny, a środek chmury ciemniejszy.
                    half lit = saturate(0.55h + (dense - ahead) * 1.7h - cover * 0.25h + n4 * 0.45h);
                    half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, lit);
                    cloud += _HaloColor.rgb * (n16 * (1.0h - cover) * 0.9h * _HaloColor.a);
                    // Nad horyzontem chmury giną we mgle.
                    half fade = smoothstep(0.01h, 0.14h, high);
                    color = lerp(color, cloud, cover * _CloudShape.w * (0.35h + 0.65h * fade) * smoothstep(0.0h, 0.03h, high));
                    if (_Stars > 0.0h)
                    {
                        float2 cell = dir.xz / (high + 0.35) * 42.0;
                        float2 corner = floor(cell);
                        float2 shift = frac(sin(float2(dot(corner, float2(12.99, 78.23)), dot(corner, float2(39.35, 11.14)))) * 4375.85);
                        half star = smoothstep(0.055h, 0.0h, length(frac(cell) - 0.2 - 0.6 * shift)) * step(0.86, frac(shift.x * 7.3 + shift.y));
                        color += star * _Stars * (1.0h - cover) * smoothstep(0.25h, 0.7h, high) * half3(0.8h, 0.85h, 1.0h);
                    }
                }
                half4 fog = half4(lerp(_FogColor.rgb, _FogSunColor.rgb, n16 * _FogSunColor.a), 1.0h);
                color = lerp(color, fog.rgb, smoothstep(0.045h, -0.01h, high) * 0.9h);
                return Finish(color, i.screen.xy);
            }
            ENDHLSL
        }
    }
}
