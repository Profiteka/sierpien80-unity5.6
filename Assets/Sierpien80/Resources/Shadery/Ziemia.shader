Shader "Sierpien80/Ziemia"
{
    // Plac i ziemia w stoczni: rysunek nawierzchni, policzone światło, ziarno asfaltu z bliska i mokre miejsca z odbiciem.
    Properties
    {
        [NoScaleOffset] _Map ("Rysunek", 2D) = "gray" {}
        [NoScaleOffset] _Baked ("Światło", 2D) = "white" {}
        _Field ("Pole: x od, x do, z od, z do", Vector) = (0, 1, 0, 1)
        _IsDusk ("Brama o zmierzchu", Float) = 0
        _Wet ("Ile kałuż", Float) = 0.5
        _Grain ("Ziarno z bliska", Float) = 1
        _HasMap ("Czy ma rysunek", Float) = 1
        _Tint ("Barwa bez rysunku", Color) = (0.3, 0.3, 0.3, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+2" }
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

            TEXTURE2D(_Map);
            SAMPLER(sampler_Map);
            TEXTURE2D(_Baked);
            SAMPLER(sampler_Baked);
            TEXTURE2D_ARRAY(_MaterialA);
            SAMPLER(sampler_MaterialA);
            TEXTURE2D_ARRAY(_MaterialB);
            SAMPLER(sampler_MaterialB);
            // Odbicie narysowane raz z miejsca pod ziemią, na wprost oczu gracza.
            TEXTURE2D(_MirrorTex);
            float4x4 _MirrorView;
            half _MirrorShare;

            CBUFFER_START(UnityPerMaterial)
                float4 _Field;
                half4 _Tint;
                half _IsDusk;
                half _Wet;
                half _Grain;
                half _HasMap;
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
                // Rysunek i światło są zapisane w układzie treści: oś z ma przeciwny zwrot niż w Unity.
                float2 at = float2((i.place.x - _Field.x) / (_Field.y - _Field.x), (-i.place.z - _Field.z) / (_Field.w - _Field.z));
                half3 drawn = lerp(_Tint.rgb, SAMPLE_TEXTURE2D(_Map, sampler_Map, float2(at.x, 1.0 - at.y)).rgb, _HasMap);
                half4 baked = SAMPLE_TEXTURE2D(_Baked, sampler_Baked, at);
                float2 metres = i.place.xz;
                half4 noise = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, metres * 0.021);
                half4 noise2 = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, metres * 0.13 + 0.37);
                half4 a = SAMPLE_TEXTURE2D_ARRAY(_MaterialA, sampler_MaterialA, metres * 0.62, 7);
                half4 b = SAMPLE_TEXTURE2D_ARRAY(_MaterialB, sampler_MaterialB, metres * 0.62, 7);

                float3 way = GetCameraPositionWS() - i.place;
                float away = length(way);
                half3 toEye = way / away;

                half wet;
                half3 light;
                half open;
                if (_IsDusk > 0.5h)
                {
                    light = baked.rgb * baked.rgb * 3.0h;
                    open = baked.a;
                    // Kałuże zostały w zagłębieniach po deszczu, a wokół nich nawierzchnia jest tylko wilgotna.
                    half low = noise.r * 0.7h + noise2.g * 0.3h;
                    wet = smoothstep(0.60h - _Wet * 0.12h, 0.52h - _Wet * 0.12h, low);
                }
                else
                {
                    open = baked.g;
                    light = AmbientOn(half3(0, 1, 0)) * open + _SunColor.rgb * (_SunDir.y * baked.r);
                    wet = saturate(baked.b * 1.2h - noise2.r * 0.25h);
                }
                half damp = saturate(wet * 1.6h + smoothstep(0.62h, 0.4h, noise.r) * 0.35h * _Wet);
                half3 color = drawn * lerp(1.0h, a.rgb * 2.0h, _Grain * 0.8h);
                color *= 0.8h + 0.4h * noise2.r;
                // Smary, sadza i ślady opon z lat pracy.
                half stain = smoothstep(0.55h, 0.8h, noise2.g * 0.6h + noise.g * 0.4h);
                color *= 1.0h - stain * 0.32h;
                if (_IsDusk < 0.5h)
                {
                    // Z góry widać całe połacie wytarte i zabrudzone przez wozy: szarsze i ciemniejsze niż czysty beton.
                    half worn = smoothstep(0.4h, 0.66h, SAMPLE_TEXTURE2D(_Noise, sampler_Noise, metres * 0.0067 + 0.11).r * 0.65h + noise.g * 0.35h);
                    half grey = dot(color, half3(0.3h, 0.59h, 0.11h));
                    color = lerp(color, grey * half3(1.0h, 0.98h, 0.94h), 0.4h + 0.35h * worn);
                    color *= 0.86h - 0.34h * worn;
                }
                color *= 1.0h - damp * 0.45h;

                half2 bump = half2(b.x * 2.0h - 1.0h, 1.0h - b.y * 2.0h) * _Grain * (1.0h - wet);
                half3 normal = normalize(half3(bump.x * 0.8h, 1.0h, bump.y * 0.8h));
                half shape = _IsDusk > 0.5h ? 0.85h + 0.3h * saturate(0.5h + bump.x + bump.y) : 1.0h + dot(bump, _SunDir.xz) * 1.6h * baked.r;
                half3 lit = color * light * shape * (0.7h + 0.3h * saturate(b.a * 1.6h));

                // Mokre miejsca: niebo i światła odbite tym mocniej, im płytszy kąt patrzenia.
                half nv = saturate(dot(toEye, half3(0, 1, 0)));
                half edge = 1.0h - nv;
                half fresnel = 0.03h + 0.97h * edge * edge * edge * edge * edge;
                half ripple = (noise2.a - 0.5h) * 0.012h;
                half3 bounce = reflect(-toEye, normalize(half3(ripple, 1.0h, ripple)));
                half3 mirror = SkyReflection(bounce);
                float4 seen = mul(_MirrorView, float4(i.place, 1.0));
                float2 spot = seen.xy / max(0.0001, seen.w) * 0.5 + 0.5;
                half inside = _MirrorShare * step(0.0, seen.w) * saturate(min(min(spot.x, 1.0 - spot.x), min(spot.y, 1.0 - spot.y)) * 12.0);
                half4 scene = SAMPLE_TEXTURE2D_LOD(_MirrorTex, sampler_LinearClamp, spot + ripple * 2.0h, 0);
                mirror = lerp(mirror, scene.rgb, scene.a * inside);
                lit = lerp(lit, mirror, saturate(fresnel * wet * 1.25h));
                half sheen = damp * (1.0h - wet) * edge * edge * edge * 0.35h;
                lit += mirror * sheen;
                if (_IsDusk < 0.5h)
                {
                    lit += _SunColor.rgb * Glint(half3(0, 1, 0), _SunDir.xyz, toEye, lerp(0.75h, 0.16h, wet)) * (0.04h * baked.r);
                }
                return Finish(ApplyFog(lit, i.place), i.screen.xy);
            }
            ENDHLSL
        }
    }
}
