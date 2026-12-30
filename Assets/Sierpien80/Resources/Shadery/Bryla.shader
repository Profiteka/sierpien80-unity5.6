Shader "Sierpien80/Bryla"
{
    Properties
    {
        _Tint ("Odcień", Color) = (1, 1, 1, 1)
        _SunScale ("Moc słońca", Float) = 1
        _LightScale ("Moc policzonego światła", Float) = 1
        _GlowStrength ("Moc świecenia", Float) = 1
        _Highlight ("Podświetlenie", Float) = 0
        _Rust ("Ile rdzy", Float) = 1
        _Detail ("Gęstość tekstury", Float) = 1
        _ShadowKind ("Skąd cień", Float) = 1
        _WaterY ("Poziom wody", Float) = -1000
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex BrylaVert
            #pragma fragment BrylaFrag
            #include "Bryla.hlsl"
            ENDHLSL
        }
    }
}
