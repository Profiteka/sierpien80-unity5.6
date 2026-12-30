Shader "Sierpien80/LudziePlama"
{
    // Miękka ciemna plama pod stopami, trochę przesunięta w stronę, w którą pada cień.
    Properties
    {
        _MoveRows ("Wierszy ruchów", Float) = 60
        _RimStrength ("-", Float) = 0
        _RimColor ("-", Color) = (1, 1, 1, 1)
        _ShadeColor ("Barwa cienia", Color) = (0, 0, 0, 1)
        _ShadeWay ("Siła w y", Vector) = (0, 0.55, 0, 0)
        _UsesYardShadow ("-", Float) = 0
        [HideInInspector] _People ("Stan", 2D) = "black" {}
        [HideInInspector] _Moves ("Ruchy", 2D) = "black" {}
        [HideInInspector] _Actors ("Pozy", 2D) = "black" {}
        [HideInInspector] _Dyes ("Stroje", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Ludzie.hlsl"

            struct Punkt
            {
                float4 screen : SV_POSITION;
                float3 place : TEXCOORD0;
                float2 fromMiddle : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Punkt Vert(Wierzcholek i)
            {
                Punkt o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                Osoba person = ReadPerson((int)(i.cloth.z + 0.5));
                o.fromMiddle = i.position.xz;
                float3 local = person.place.xyz + float3(i.position.x * 0.46, 0.014, i.position.z * 0.54 + 0.12) * person.motion.w;
                o.place = TransformObjectToWorld(ToUnity(local));
                o.screen = TransformWorldToHClip(o.place);
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half inside = max(0.0, 1.0 - dot(i.fromMiddle, i.fromMiddle));
                half4 fog = FogTowards(i.place);
                return half4(lerp(_ShadeColor.rgb, fog.rgb, fog.a), _ShadeWay.y * inside * sqrt(inside) * (1.0h - fog.a));
            }
            ENDHLSL
        }
    }
}
