Shader "Decel/Celestials/Atmosphere"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Front ZWrite Off Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _OpticalDepthLut;
            float3 _PlanetCenter, _SunDirection, _RayleighScattering, _MieScattering, _MieAbsorption, _SunRadiance;
            float _GroundRadius, _AtmosphereHeight, _RayleighScaleHeight, _MieScaleHeight, _MieAnisotropy, _ViewSamples, _Exposure;
            struct Attributes { float4 vertex : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.world=mul(unity_ObjectToWorld,v.vertex).xyz; o.position=UnityObjectToClipPos(v.vertex); return o; }

            // b=dot(o,d), c=dot(o,o)-r²; solve t²+2bt+c=0.
            bool RaySphere(float3 o,float3 d,float r,out float n,out float f) { float b=dot(o,d),c=dot(o,o)-r*r,q=b*b-c; if(q<0){n=f=0;return false;} q=sqrt(q);n=-b-q;f=-b+q;return true; }
            float RhoR(float h) { return h>=0&&h<=_AtmosphereHeight?exp(-h/max(_RayleighScaleHeight,.001)):0; }
            float RhoM(float h) { return h>=0&&h<=_AtmosphereHeight?exp(-h/max(_MieScaleHeight,.001)):0; }
            float2 LutDepth(float3 p,float3 d) { float3 q=p-_PlanetCenter;float r=length(q);float h=r-_GroundRadius;float mu=dot(q/r,d);return tex2Dlod(_OpticalDepthLut,float4(saturate(h/_AtmosphereHeight),mu*.5+.5,0,0)).rg; }
            float3 T(float2 depth) { return exp(-_RayleighScattering*depth.x-(_MieScattering+_MieAbsorption)*depth.y); }
            float PhaseR(float c) { return 3.0/(16.0*UNITY_PI)*(1+c*c); }
            float PhaseM(float c) { float g=clamp(_MieAnisotropy,-.999,.999);float d=pow(max(1+g*g-2*g*c,1e-4),1.5);return 3.0/(8.0*UNITY_PI)*(1-g*g)*(1+c*c)/((2+g*g)*d); }

            fixed4 frag(Varyings i):SV_Target
            {
                float3 view=normalize(i.world-_WorldSpaceCameraPos),origin=_WorldSpaceCameraPos-_PlanetCenter;float top=_GroundRadius+_AtmosphereHeight,n,f;
                if(!RaySphere(origin,view,top,n,f)||f<=0)discard;float start=max(n,0),end=f,gn,gf;
                if(RaySphere(origin,view,_GroundRadius,gn,gf)){if(gn>start)end=min(end,gn);else if(gf>start)discard;}if(end<=start)discard;
                int count=(int)clamp(_ViewSamples,8,16);float step=(end-start)/count;float2 viewTau=0;float3 result=0;float3 sun=normalize(_SunDirection);float cosTheta=dot(-view,sun);
                [loop]for(int k=0;k<16;k++){if(k>=count)break;float t=start+(k+.5)*step;float3 p=_WorldSpaceCameraPos+view*t;float h=length(p-_PlanetCenter)-_GroundRadius;float3 sunT=T(LutDepth(p,sun));float2 segment=float2(RhoR(h),RhoM(h))*step;viewTau+=segment;float3 source=_RayleighScattering*RhoR(h)*PhaseR(cosTheta)+_MieScattering*RhoM(h)*PhaseM(cosTheta);result+=T(viewTau)*sunT*source*step;}
                return fixed4(result*_SunRadiance*max(_Exposure,0),1);
            }
            ENDHLSL
        }
    }
}
