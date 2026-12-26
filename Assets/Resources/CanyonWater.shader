Shader "GeneGear/CanyonWater"
{
    Properties
    {
        _MainTex ("Seamless ripples", 2D) = "gray" {}
        _Flow ("Current", Float) = 0
        _Gain ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; UNITY_FOG_COORDS(1) };
            sampler2D _MainTex;
            float _Flow, _Gain;
            varyings vert(float4 vertex:POSITION)
            {
                varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld,vertex).xyz;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(varyings i):SV_Target
            {
                float2 p = i.world.xz;
                half3 a = tex2D(_MainTex,p*float2(.18,.36)+_Flow*float2(.023,.011)).rgb;
                half3 b = tex2D(_MainTex,p.yx*float2(.46,.26)-_Flow*float2(.014,.029)).rgb;
                half2 wave = a.xy + b.yx - 1;
                half3 n = normalize(half3(wave.x,1,wave.y));
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                half fresnel = pow(1-saturate(dot(view,n)),3);
                half glint = pow(saturate(dot(reflect(-view,n),normalize(half3(-.28,.76,.59)))),72);
                half3 river = lerp(half3(.025,.12,.145),half3(.11,.31,.285),a.b*b.b*1.8);
                half4 c = half4((river + half3(.54,.72,.75)*(fresnel + glint*.62))*_Gain,.89);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
}
