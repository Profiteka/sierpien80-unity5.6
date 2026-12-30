// Ludzie: miejsce, ruch i strój każdej osoby karta graficzna czyta z małych tekstur.
#ifndef SIERPIEN_LUDZIE_INCLUDED
#define SIERPIEN_LUDZIE_INCLUDED

#include "Wspolne.hlsl"

#define OSOB_W_WIERSZU 64
#define POL_NA_OSOBE 3
#define BARW 9
#define KOSCI 20

TEXTURE2D_FLOAT(_People);
TEXTURE2D_FLOAT(_Moves);
TEXTURE2D_FLOAT(_Actors);
TEXTURE2D(_Dyes);

CBUFFER_START(UnityPerMaterial)
    float _MoveRows;
    half _RimStrength;
    half4 _RimColor;
    half4 _ShadeColor;
    float4 _ShadeWay; // x i z: o ile cień odchodzi na metr wysokości, y: siła plamy
    half _UsesYardShadow;
CBUFFER_END

struct Wierzcholek
{
    float4 position : POSITION;
    half4 normal : NORMAL;
    half4 paint : COLOR;      // kolor bryły (pierwiastek) i numer barwy stroju
    float3 cloth : TEXCOORD0; // położenie na tkaninie w metrach i numer osoby
    half4 skin : TEXCOORD1;   // kość, druga kość, udział drugiej
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Osoba
{
    float4 place;  // x, y, z, zwrot
    float4 motion; // ruch, ruch następny, udział następnego, wielkość
    float highlight;
};

Osoba ReadPerson(int index)
{
    int3 at = int3((index % OSOB_W_WIERSZU) * POL_NA_OSOBE, index / OSOB_W_WIERSZU, 0);
    Osoba o;
    o.place = _People.Load(at);
    o.motion = _People.Load(at + int3(1, 0, 0));
    o.highlight = _People.Load(at + int3(2, 0, 0)).x;
    return o;
}

// Trzy wiersze macierzy kości. Część całkowita ruchu to jego numer, a ułamek to chwila pętli.
// Liczba ujemna to poza aktora z podanego wiersza, którą liczy procesor.
float3x4 BoneAt(float move, int bone)
{
    if (move < 0.0)
    {
        int3 at = int3(bone * 3, (int)(-move + 0.5) - 1, 0);
        return float3x4(_Actors.Load(at), _Actors.Load(at + int3(1, 0, 0)), _Actors.Load(at + int3(2, 0, 0)));
    }
    float row = 1.0 / _MoveRows;
    float2 uv = float2(frac(move) + 0.5 / 64.0, ((floor(move) * KOSCI + bone) * 3.0 + 0.5) * row);
    return float3x4(
        SAMPLE_TEXTURE2D_LOD(_Moves, sampler_LinearRepeat, uv, 0),
        SAMPLE_TEXTURE2D_LOD(_Moves, sampler_LinearRepeat, uv + float2(0, row), 0),
        SAMPLE_TEXTURE2D_LOD(_Moves, sampler_LinearRepeat, uv + float2(0, 2.0 * row), 0));
}

float3x4 PoseAt(float move, half4 skin)
{
    int first = (int)(skin.x * 255.0 + 0.5);
    float3x4 bones = BoneAt(move, first);
    if (skin.z > 0.0)
    {
        bones = bones * (1.0 - skin.z) + BoneAt(move, (int)(skin.y * 255.0 + 0.5)) * skin.z;
    }
    return bones;
}

float3x4 ReadPose(Osoba person, half4 skin)
{
    float3x4 bones = PoseAt(person.motion.x, skin);
    if (person.motion.z > 0.0)
    {
        bones = bones * (1.0 - person.motion.z) + PoseAt(person.motion.y, skin) * person.motion.z;
    }
    return bones;
}

// Obrót osoby w układzie treści, a na końcu przejście do układu Unity: oś Z ma przeciwny zwrot.
float3 Turned(Osoba person, float3 v)
{
    float s, c;
    sincos(person.place.w, s, c);
    return float3(v.x * c + v.z * s, v.y, v.z * c - v.x * s);
}

float3 ToUnity(float3 v)
{
    return float3(v.x, v.y, -v.z);
}

#endif
