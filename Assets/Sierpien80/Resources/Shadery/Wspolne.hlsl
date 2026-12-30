// Wspólne wzory: światło, cienie słońca, mgła, niebo i miękkie ograniczenie jasności.
#ifndef SIERPIEN_WSPOLNE_INCLUDED
#define SIERPIEN_WSPOLNE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#define NIEBO_STOPNI 5
#define LAMP_NAJWIECEJ 24

// Słońce i światło otoczenia dla brył, które się ruszają. Kierunek pokazuje stronę słońca.
float4 _SunDir;
half4 _SunColor;
half4 _SkyLight;
half4 _EarthLight;

// Mgła: x gęstość wykładnicza, y początek i z odwrotność długości mgły liniowej, w wybór (0 wykładnicza, 1 liniowa).
half4 _FogColor;
half4 _FogSunColor;
float4 _FogShape;
// Mgła przy ziemi: x wysokość podstawy, y jak szybko rzednie w górę, z gęstość, w największy udział.
float4 _MistShape;

// Niebo: w każdym stopniu barwa i wysokość nad horyzontem (sinus kąta).
half4 _SkyStops[NIEBO_STOPNI];

// Policzone wcześniej mapy cieni: trzy wiersze zamieniają miejsce na u, v i głębokość.
TEXTURE2D(_YardDepth);
TEXTURE2D(_CabDepth);
float4 _YardRows[3];
float4 _CabRows[3];
float4 _YardSize; // szerokość, wysokość, odwrotności
float4 _CabSize;
float4 _DepthBias; // x stocznia, y kabina

// Lampy dla brył, które się ruszają.
float4 _LampPlace[LAMP_NAJWIECEJ]; // miejsce i odwrotność kwadratu zasięgu
half4 _LampColor[LAMP_NAJWIECEJ];
int _LampCount;

// Ostatnia korekta barw całej sceny: odcień i nasycenie (w).
half4 _Grade;

TEXTURE2D(_Noise);
SAMPLER(sampler_Noise);

half3 ToLinear(half3 c)
{
    return c * (c * (c * 0.305306011h + 0.682171111h) + 0.012522878h);
}

// Ostatnie światła łagodnie dochodzą do bieli, zamiast się urywać.
half3 SoftClip(half3 c)
{
    const half from = 0.62h;
    half3 over = max(0.0h, c - from);
    return min(c, from) + (1.0h - from) * (1.0h - exp(-over / (1.0h - from)));
}

// Drobny szum przed zapisem usuwa pasy na niebie i we mgle.
half3 Dither(half3 c, float2 pixel)
{
    half n = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.5h;
    return max(0.0h, c + n * (sqrt(max(c, 0.0004h)) * 0.0085h));
}

half4 Finish(half3 c, float2 pixel)
{
    half grey = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    c = max(0.0h, lerp(grey.xxx, c, _Grade.w)) * _Grade.rgb;
    return half4(Dither(SoftClip(c), pixel), 1.0h);
}

// Udział mgły na drodze od oka do punktu i jej barwa w tę stronę.
half4 FogTowards(float3 place)
{
    float3 way = place - GetCameraPositionWS();
    float len = max(0.001, length(way));
    float3 dir = way / len;
    float dense = _FogShape.x * len;
    float thin = _FogShape.w > 0.5 ? saturate((len - _FogShape.y) * _FogShape.z) : 1.0 - exp(-dense * dense);
    float from = max(0.0, GetCameraPositionWS().y - _MistShape.x) * _MistShape.y;
    float to = max(0.0, place.y - _MistShape.x) * _MistShape.y;
    float step01 = to - from;
    float along = abs(step01) > 0.01 ? (exp(-from) - exp(-to)) / step01 : exp(-from);
    float mist = (1.0 - exp(-along * len * _MistShape.z)) * _MistShape.w;
    half share = 1.0 - (1.0 - thin) * (1.0 - mist);
    half towardsSun = saturate(dot(dir, _SunDir.xyz));
    towardsSun *= towardsSun;
    towardsSun *= towardsSun;
    return half4(lerp(_FogColor.rgb, _FogSunColor.rgb, towardsSun * towardsSun * _FogSunColor.a), share);
}

half3 ApplyFog(half3 color, float3 place)
{
    half4 fog = FogTowards(place);
    return lerp(color, fog.rgb, fog.a);
}

half3 SkyGradient(half height)
{
    half3 color = _SkyStops[0].rgb;
    [unroll]
    for (int i = 1; i < NIEBO_STOPNI; i++)
    {
        color = lerp(color, _SkyStops[i].rgb, smoothstep(_SkyStops[i - 1].w, _SkyStops[i].w, height));
    }
    return color;
}

// Niebo odbite w bryle: tylko barwy, bez chmur i tarczy słońca.
half3 SkyReflection(float3 dir)
{
    half3 sky = SkyGradient(max(0.0, dir.y));
    return lerp(sky, _EarthLight.rgb * 0.5h, saturate(-dir.y * 4.0));
}

half PcfShare(TEXTURE2D(depthMap), float2 uv, float depth, float4 size)
{
    float2 at = uv * size.xy - 0.5;
    float2 cell = floor(at);
    half2 f = at - cell;
    float4 hit = GATHER_RED_TEXTURE2D(depthMap, sampler_PointClamp, (cell + 1.0) * size.zw);
    half4 lit = step(depth, hit);
    return lerp(lerp(lit.w, lit.z, f.x), lerp(lit.x, lit.y, f.x), f.y);
}

half SunInYard(float3 place, half3 normal)
{
    float4 p = float4(place + normal * 0.12, 1.0);
    float2 uv = float2(dot(_YardRows[0], p), dot(_YardRows[1], p));
    float depth = dot(_YardRows[2], p) - _DepthBias.x;
    if (any(uv < 0.001) || any(uv > 0.999))
    {
        return 1.0h;
    }
    float2 o = _YardSize.zw * 0.8;
    return 0.25h * (PcfShare(_YardDepth, uv + float2(o.x, o.y), depth, _YardSize) + PcfShare(_YardDepth, uv + float2(-o.x, o.y), depth, _YardSize)
        + PcfShare(_YardDepth, uv + float2(o.x, -o.y), depth, _YardSize) + PcfShare(_YardDepth, uv - float2(o.x, o.y), depth, _YardSize));
}

half SunInCab(float3 place, half3 normal)
{
    float4 p = float4(place + normal * 0.012, 1.0);
    float2 uv = float2(dot(_CabRows[0], p), dot(_CabRows[1], p));
    float depth = dot(_CabRows[2], p) - _DepthBias.y;
    float2 o = _CabSize.zw * 1.6;
    return 0.25h * (PcfShare(_CabDepth, uv + float2(o.x, o.y * 0.4), depth, _CabSize) + PcfShare(_CabDepth, uv + float2(-o.x * 0.4, o.y), depth, _CabSize)
        + PcfShare(_CabDepth, uv + float2(o.x * 0.4, -o.y), depth, _CabSize) + PcfShare(_CabDepth, uv - float2(o.x, o.y * 0.4), depth, _CabSize));
}

half3 AmbientOn(half3 normal)
{
    return lerp(_EarthLight.rgb, _SkyLight.rgb, normal.y * 0.5h + 0.5h);
}

// Światło lamp: miękkie, bo lampa świeci też trochę na bok bryły.
half3 LampsOn(float3 place, half3 normal)
{
    half3 sum = 0;
    for (int i = 0; i < _LampCount; i++)
    {
        float3 way = _LampPlace[i].xyz - place;
        float far2 = max(0.01, dot(way, way));
        half facing = max(0.0, 0.25 + 0.75 * dot(normal, way * rsqrt(far2)));
        sum += _LampColor[i].rgb * (facing / (1.0 + far2 * _LampPlace[i].w));
    }
    return sum;
}

// Odbłysk jednego kierunkowego światła na chropowatej powierzchni.
half Glint(half3 n, half3 toLight, half3 toEye, half rough)
{
    float3 h = SafeNormalize(float3(toLight) + float3(toEye));
    float nh = saturate(dot(n, h));
    half lh = saturate(dot(toLight, h));
    half r2 = max(0.002h, rough * rough * rough * rough);
    float d = nh * nh * (r2 - 1.0) + 1.00001;
    return min(40.0, r2 / (d * d * max(0.1h, lh * lh) * (rough * rough * 4.0h + 2.0h)));
}

// Normalna z tekstury bez zapisanych stycznych: układ odtwarzają pochodne miejsca i położenia na materiale.
half3 Bumped(float3 place, half3 normal, float2 uv, half2 bump)
{
    float3 dx = ddx(place);
    float3 dy = ddy(place);
    float2 ux = ddx(uv);
    float2 uy = ddy(uv);
    float3 r1 = cross(dy, normal);
    float3 r2 = cross(normal, dx);
    float side = dot(dx, r1) < 0.0 ? -1.0 : 1.0;
    float3 t = r1 * ux.x + r2 * uy.x;
    float3 b = r1 * ux.y + r2 * uy.y;
    float scale = side * rsqrt(max(1e-20, max(dot(t, t), dot(b, b))));
    return normalize(normal + (t * bump.x + b * bump.y) * scale);
}

#endif
