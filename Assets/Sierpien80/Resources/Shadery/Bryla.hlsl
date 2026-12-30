// Bryły scen: barwa z wierzchołków, materiał z tekstur, światło policzone wcześniej i słońce z miękkim cieniem.
#ifndef SIERPIEN_BRYLA_INCLUDED
#define SIERPIEN_BRYLA_INCLUDED

#include "Wspolne.hlsl"

TEXTURE2D_ARRAY(_MaterialA);
SAMPLER(sampler_MaterialA);
TEXTURE2D_ARRAY(_MaterialB);
SAMPLER(sampler_MaterialB);

CBUFFER_START(UnityPerMaterial)
    half4 _Tint;
    half _SunScale;     // kabina ma jaśniejszą ekspozycję niż stocznia
    half _LightScale;
    half _GlowStrength;
    half _Highlight;
    half _Rust;         // ile rdzy i odprysków ze spisanych w bryle
    float _Detail;      // ile razy gęstsza tekstura, gdy bryła stoi tuż przy oczach
    half _ShadowKind;   // 0 bez słońca, 1 z wierzchołków, 2 mapa stoczni, 3 mapa kabiny
    float _WaterY;      // poziom wody, od którego odbite światło faluje na burtach; bardzo nisko, gdy nie ma wody
CBUFFER_END

// Ile razy tekstura materiału powtarza się na metr. Kolejność jak w spisie materiałów.
static const float2 TILES[16] =
{
    float2(0.5, 0.5), float2(0.667, 0.667), float2(0.417, 0.417), float2(0.417, 0.417),
    float2(1.0, 1.667), float2(1.667, 0.6), float2(0.333, 0.333), float2(0.5, 0.5),
    float2(6.0, 6.0), float2(2.5, 2.5), float2(2.0, 2.0), float2(0.667, 0.667),
    float2(1.4, 1.4), float2(0.694, 0.694), float2(0.111, 0.111), float2(0.167, 0.167)
};
// Jak bardzo materiał się błyszczy, gdy patrzymy na wprost, i ile w nim widać rdzy, a ile sadzy.
static const half4 LOOKS[16] =
{
    half4(0.05, 0.9, 0.25, 1), half4(0.22, 0.8, 0.2, 1), half4(0.03, 0.0, 0.55, 1), half4(0.03, 0.0, 0.5, 1),
    half4(0.03, 0.0, 0.5, 1), half4(0.04, 0.0, 0.4, 1), half4(0.04, 0.1, 0.4, 1), half4(0.04, 0.0, 0.3, 1),
    half4(0.02, 0.0, 0.15, 0.6), half4(0.03, 0.0, 0.1, 0.5), half4(0.04, 0.0, 0.2, 0.7), half4(0.09, 0.0, 0.1, 0.3),
    half4(0.04, 0.0, 0.1, 0.8), half4(0.12, 0.75, 0.3, 0.8), half4(0.03, 0.0, 0.6, 0.6), half4(0.06, 0.85, 0.35, 1)
};

struct Wierzcholek
{
    float4 position : POSITION;
    half4 normal : NORMAL;
    half4 color : COLOR;
    half4 light : TEXCOORD0;
    half4 side : TEXCOORD1;
    float2 uv : TEXCOORD2;
    half4 kind : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Punkt
{
    float4 screen : SV_POSITION;
    float3 place : TEXCOORD0;
    half3 normal : TEXCOORD1;
    half4 color : TEXCOORD2;
    half4 light : TEXCOORD3;
    half3 side : TEXCOORD4;
    float2 uv : TEXCOORD5;
    nointerpolation half material : TEXCOORD6;
    half3 kind : TEXCOORD7;
    UNITY_VERTEX_OUTPUT_STEREO
};

Punkt BrylaVert(Wierzcholek i)
{
    Punkt o;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.place = TransformObjectToWorld(i.position.xyz);
    o.screen = TransformWorldToHClip(o.place);
    o.normal = TransformObjectToWorldNormal(i.normal.xyz);
    o.color = half4(ToLinear(i.color.rgb), i.color.a);
    o.light = half4(i.light.rgb * i.light.rgb * 3.0h, i.light.a);
    o.side = TransformObjectToWorldDir(i.side.xyz, false);
    o.uv = i.uv;
    o.material = floor(i.kind.x * 255.0 / 8.0 + 0.5);
    o.kind = i.kind.yzw;
    return o;
}

// Światło odbite od fal, które drga na burtach i nabrzeżach tuż nad wodą.
half CausticsOn(float3 place, half3 normal)
{
    half band = saturate(1.0 - (place.y - _WaterY) * 0.14) * saturate(1.15 - abs(normal.y) * 2.0);
    if (band <= 0.0h)
    {
        return 0.0h;
    }
    float2 along = float2(dot(place.xz, normalize(float2(normal.z, -normal.x) + 1e-4)), place.y) * 0.085;
    half first = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, along + float2(_Time.y * 0.013, _Time.y * 0.021), 1).b;
    half second = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_Noise, along * 1.31 - float2(_Time.y * 0.017, _Time.y * -0.011), 1).b;
    return min(first, second) * band * 1.6h;
}

half4 BrylaFrag(Punkt i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    int id = (int)i.material;
    half3 plain = normalize(i.normal);
    float3 toEye = GetWorldSpaceNormalizeViewDir(i.place);
    float2 uv = i.uv * TILES[id] * _Detail;
    half4 a = SAMPLE_TEXTURE2D_ARRAY(_MaterialA, sampler_MaterialA, uv, id);
    half4 b = SAMPLE_TEXTURE2D_ARRAY(_MaterialB, sampler_MaterialB, uv, id);
    half4 look = LOOKS[id];
    // Duży szum rozbija powtarzanie się tekstury i zbiera brud w plamy.
    half4 grunge = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, i.uv * 0.093 + i.place.xz * 0.011);
    half glow = i.kind.x;
    half wear = i.kind.y;
    half thin = i.kind.z;

    // Goły metal słabo rozprasza światło, za to mocniej je odbija.
    half3 albedo = i.color.rgb * a.rgb * (id == 1 ? 1.25h : 2.0h) * (0.86h + 0.28h * grunge.r);
    half damage = saturate(a.a * 0.7h + (lerp(grunge.r, grunge.g, 0.4h) - 0.45h) * 0.8h + (1.0h - i.color.a) * 0.22h);
    half rust = smoothstep(0.34h, 0.62h, damage - (1.0h - _Rust) * 0.24h) * wear * look.y;
    half3 rustColor = lerp(half3(0.06h, 0.022h, 0.012h), half3(0.24h, 0.085h, 0.03h), saturate(grunge.r * 1.3h - 0.1h));
    albedo = lerp(albedo, rustColor, rust);
    half soot = smoothstep(0.3h, 0.9h, damage + (1.0h - i.color.a) * 0.25h) * wear * look.z;
    albedo *= 1.0h - soot * half3(0.72h, 0.76h, 0.8h);
    half rough = saturate(b.b + rust * 0.3h + soot * 0.1h);

    half3 normal = Bumped(i.place, plain, uv, half2(b.x * 2.0h - 1.0h, 1.0h - b.y * 2.0h) * look.w * 0.9h);
    half cavity = 0.55h + 0.45h * saturate(b.a * 1.7h);

    // Światło policzone wcześniej pada głównie z jednej strony, więc nierówności mają jasny i ciemny bok.
    half shape = clamp(1.0h + (dot(normal, i.side) - dot(plain, i.side)) * 1.35h, 0.35h, 1.7h);
    half3 baked = i.light.rgb * (shape * cavity * _LightScale);

    half facing = dot(normal, _SunDir.xyz);
    half open = 0.0h;
    if (_ShadowKind > 0.5h)
    {
        open = _ShadowKind < 1.5h ? i.light.a : _ShadowKind < 2.5h ? SunInYard(i.place, plain) : SunInCab(i.place, plain);
    }
    half3 sun = _SunColor.rgb * (_SunScale * open);
    half onFace = saturate(dot(plain, _SunDir.xyz) * 6.0h);
    half3 light = baked + sun * (saturate(facing) * onFace);
    // Liście, tkaniny i papier przepuszczają światło padające z tyłu.
    light += (sun * saturate(0.35h - facing) + baked * 0.35h) * thin * 0.75h;
    light += sun * _Highlight;

    half3 color = albedo * light * _Tint.rgb;

    half shine = lerp(look.x, 0.03h, rust);
    half3 mirror = id == 1 ? shine * (0.4h + albedo * 1.6h) : shine.xxx;
    half nv = saturate(dot(normal, toEye));
    half edge = 1.0h - nv;
    edge = edge * edge * edge * edge * edge;
    half3 bounce = reflect(-toEye, normal);
    half seesSky = saturate(i.color.a * 1.4h - 0.25h) * cavity;
    color += mirror * (0.6h + 0.4h * nv) * (1.0h - 0.8h * rough) * SkyReflection(bounce) * seesSky;
    color += (1.0h - rough) * edge * 0.55h * SkyReflection(bounce) * seesSky;
    color += sun * mirror * Glint(normal, _SunDir.xyz, toEye, max(0.18h, rough)) * saturate(facing) * onFace;

    color += albedo * _SunColor.rgb * (CausticsOn(i.place, plain) * 0.9h);
    color += i.color.rgb * glow * _GlowStrength;
    color += _Highlight * 0.06h * albedo;
    return Finish(ApplyFog(color, i.place), i.screen.xy);
}

#endif
