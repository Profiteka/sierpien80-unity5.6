Shader "Sierpien80/LudzieCien"
{
    // Sylwetka spłaszczona na ziemię wzdłuż promieni słońca. „Mniejsza wartość wygrywa”, więc nakładające się cienie nie ciemnieją.
    Properties
    {
        _MoveRows ("Wierszy ruchów", Float) = 60
        _RimStrength ("-", Float) = 0
        _RimColor ("-", Color) = (1, 1, 1, 1)
        _ShadeColor ("Barwa cienia", Color) = (0, 0, 0, 1)
        _ShadeWay ("Kierunek cienia", Vector) = (0, 0, 0, 0)
        _UsesYardShadow ("-", Float) = 0
        [HideInInspector] _People ("Stan", 2D) = "black" {}
        [HideInInspector] _Moves ("Ruchy", 2D) = "black" {}
        [HideInInspector] _Actors ("Pozy", 2D) = "black" {}
        [HideInInspector] _Dyes ("Stroje", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Geometry+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            BlendOp Min
            Blend One One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Ludzie.hlsl"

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
                Osoba person = ReadPerson((int)(i.cloth.z + 0.5));
                float3 local = Turned(person, mul(ReadPose(person, i.skin), float4(i.position.xyz, 1.0)) * person.motion.w);
                local.xz += _ShadeWay.xz * local.y;
                local = float3(local.x, 0.06, local.z) + person.place.xyz;
                o.place = TransformObjectToWorld(ToUnity(local));
                o.screen = TransformWorldToHClip(o.place);
                return o;
            }

            half4 Frag(Punkt i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(ApplyFog(_ShadeColor.rgb, i.place), 1.0h);
            }
            ENDHLSL
        }
    }
}
