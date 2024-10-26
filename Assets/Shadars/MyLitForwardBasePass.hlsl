#include "UnityCG.cginc"
#include "Lighting.cginc"

sampler2D _ColorMap; 
float4 _ColorMap_ST;
float4 _ColorTint;

struct Attributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
};

struct Interpolators
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD0;
    half3 viewDir : TEXCOORD2;
};

Interpolators Vertex(Attributes input)
{
    Interpolators output;

    output.positionCS = UnityObjectToClipPos(input.positionOS);
    output.normalWS = UnityObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.uv, _ColorMap);

    output.viewDir = UnityWorldSpaceViewDir(mul(unity_ObjectToWorld, input.positionOS).xyz);

    return output;
}

float4 Fragment(Interpolators input) : SV_TARGET
{
    float4 colorSample = tex2D(_ColorMap, input.uv);

    SurfaceOutput surfaceOutput = (SurfaceOutput)0;
    surfaceOutput.Albedo = colorSample.rgb * _ColorTint.rgb;
    surfaceOutput.Alpha = colorSample.a * _ColorTint.a;
    surfaceOutput.Normal = normalize(input.normalWS);
    surfaceOutput.Specular = 1;
    surfaceOutput.Gloss = 1;

    // Lighting
    half3 lightColor = _LightColor0.rgb;
    half3 lightDir = _WorldSpaceLightPos0.xyz;

    half3 h = normalize(lightDir + normalize(input.viewDir));

    fixed diff = max(0, dot(surfaceOutput.Normal, lightDir));

    float nh = max(0, dot(surfaceOutput.Normal, h));
    float spec = pow(nh, surfaceOutput.Specular * 128.0) * surfaceOutput.Gloss;

    fixed4 c;
    c.rgb = surfaceOutput.Albedo * lightColor * diff + lightColor * _SpecColor.rgb * spec;
    c.a = surfaceOutput.Alpha;

    return c;
}