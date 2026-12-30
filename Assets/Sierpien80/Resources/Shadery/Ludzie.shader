Shader "Sierpien80/Ludzie"
{
    Properties
    {
        _MoveRows ("Wierszy ruchów", Float) = 60
        _RimStrength ("Moc świetlnej krawędzi", Float) = 0.5
        _RimColor ("Barwa krawędzi", Color) = (1, 1, 1, 1)
        _ShadeColor ("Barwa cienia", Color) = (0, 0, 0, 1)
        _ShadeWay ("Kierunek cienia", Vector) = (0, 0, 0, 0)
        _UsesYardShadow ("Cienie stoczni", Float) = 0
        [HideInInspector] _People ("Stan", 2D) = "black" {}
        [HideInInspector] _Moves ("Ruchy", 2D) = "black" {}
        [HideInInspector] _Actors ("Pozy", 2D) = "black" {}
        [HideInInspector] _Dyes ("Stroje", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _WZORY
            #include "Ludzie.hlsl"

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 place : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 light : TEXCOORD2;
                nointerpolation half3 dye : TEXCOORD3;
                half3 paint : TEXCOORD4;
                #ifdef _WZORY
                float3 cloth : TEXCOORD5;
                nointerpolation half4 second : TEXCOORD6; // drugi kolor wzoru i podświetlenie
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int index = (int)(i.cloth.z + 0.5);
                Osoba person = ReadPerson(index);
                float3x4 bones = ReadPose(person, i.skin);
                float3 local = Turned(person, mul(bones, float4(i.position.xyz, 1.0)) * person.motion.w) + person.place.xyz;
                float3 normal = Turned(person, mul(bones, float4(i.normal.xyz, 0.0)));
                o.place = TransformObjectToWorld(ToUnity(local));
                o.normal = TransformObjectToWorldNormal(ToUnity(normal));
                o.screen = TransformWorldToHClip(o.place);
                half3 light = AmbientOn(o.normal) + LampsOn(o.place, o.normal);
                half facing = dot(o.normal, _SunDir.xyz);
                if (_UsesYardShadow > 0.5h)
                {
                    light += _SunColor.rgb * (saturate(facing * 0.85h + 0.15h) * SunInYard(o.place, o.normal));
                }
                // Nogi i to, co osłania tułów, dostają mniej światła nieba.
                half high = saturate(mul(bones, float4(i.position.xyz, 1.0)).y / 1.6);
                light *= 0.72h + 0.28h * high;
                o.light = light;
                int dye = (int)(i.paint.a * 255.0 + 0.5);
                int3 at = int3((index % OSOB_W_WIERSZU) * BARW * 2 + dye, index / OSOB_W_WIERSZU, 0);
                half4 first = _Dyes.Load(at);
                o.dye = first.rgb;
                o.paint = i.paint.rgb * i.paint.rgb;
                #ifdef _WZORY
                o.cloth = float3(i.cloth.xy, floor(first.a * 255.0 + 0.5));
                o.second = half4(_Dyes.Load(at + int3(BARW, 0, 0)).rgb, person.highlight);
                #endif
                return o;
            }

            #ifdef _WZORY
            half Stripe(float at, float width)
            {
                float period = at / width;
                half blur = max(fwidth(period), 0.02);
                return lerp(smoothstep(0.25 - blur, 0.25 + blur, abs(frac(period) - 0.5)), 0.5h, smoothstep(0.35h, 0.8h, blur));
            }

            half Flowers(float2 at)
            {
                float2 cell = at / 0.052;
                float2 corner = floor(cell);
                float2 shift = frac(sin(float2(dot(corner, float2(12.99, 78.23)), dot(corner, float2(39.35, 11.14)))) * 4375.85);
                half reach = length(frac(cell) - 0.32 - 0.36 * shift);
                half blur = max(length(fwidth(cell)), 0.03);
                return lerp(1.0h - smoothstep(0.24h - blur, 0.24h + blur, reach), 0.2h, smoothstep(0.4h, 1.0h, blur));
            }

            half PatternShare(float3 cloth)
            {
                if (cloth.z < 0.5) return 0.0h;
                if (cloth.z < 1.5) return 0.5h * (Stripe(cloth.x, 0.058) + Stripe(cloth.y, 0.058));
                if (cloth.z < 2.5) return Stripe(cloth.x, 0.034);
                return Flowers(cloth.xy);
            }
            #endif

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 normal = normalize(i.normal);
                half3 toEye = GetWorldSpaceNormalizeViewDir(i.place);
                half3 color = i.paint * i.dye;
                half3 light = i.light;
                #ifdef _WZORY
                color = i.paint * lerp(i.dye, i.second.rgb, PatternShare(i.cloth));
                light *= 1.0h + i.second.a;
                // Fałdy i splot: z bliska tkanina nie jest gładka.
                half4 folds = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.cloth.xy * float2(1.6, 0.7) + i.dye.rg);
                light *= 0.84h + 0.32h * folds.r;
                color *= 0.93h + 0.14h * folds.a;
                #endif
                color *= light;
                // Świetlna krawędź odcina ludzi od tła i pokazuje, skąd świeci niebo.
                half rim = 1.0h - saturate(dot(normal, toEye));
                rim *= rim * rim;
                half fromBehind = saturate(0.5h - 0.5h * dot(toEye, _SunDir.xyz));
                color += _RimColor.rgb * (rim * _RimStrength * saturate(0.35h + 0.65h * normal.y + 0.4h * fromBehind)) * (0.25h + i.paint * i.dye);
                return Finish(ApplyFog(color, i.place), i.screen.xy);
            }
            ENDHLSL
        }
    }
}
