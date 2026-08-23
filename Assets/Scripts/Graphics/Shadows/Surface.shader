Shader "Custom/Surface"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Scale ("Scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }  LOD 200
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows

        sampler2D _MainTex;
        float _Scale;

        struct Input { float2 uv_MainTex; float3 worldPos; float3 worldNormal; };
        #include "EclipseReceiver.cginc"

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb;
            o.Albedo *= DecelSurfaceLight(IN.worldPos, IN.worldNormal, _Scale);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
