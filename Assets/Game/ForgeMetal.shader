Shader "Forge/Chiseled Metal"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _EmissionColor ("Heat", Color) = (0,0,0,0)
        _Metallic ("Metal", Range(0,1)) = 0.1
        _Glossiness ("Gloss", Range(0,1)) = 0.24
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; };
            struct Varying { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; SHADOW_COORDS(2) };
            fixed4 _Color, _EmissionColor;
            half _Metallic, _Glossiness;
            Varying vert(Input v)
            {
                Varying o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                return o;
            }
            fixed4 frag(Varying i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 lightDir=normalize(float3(-0.42,0.86,-0.35));
                half3 viewDir=normalize(_WorldSpaceCameraPos.xyz-i.world);
                half shadow=SHADOW_ATTENUATION(i);
                half diffuse=saturate(dot(n,lightDir));
                half highlight=pow(saturate(dot(n,normalize(lightDir+viewDir))),12+_Glossiness*32);
                return fixed4(_Color.rgb*(0.49+diffuse*shadow*0.65)+_Metallic*highlight*0.28+_EmissionColor.rgb,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
