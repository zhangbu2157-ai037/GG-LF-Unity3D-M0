Shader "GeneGear/SpatialImage"
{
    Properties
    {
        _Color ("Spectrum", Color) = (0.17,0.96,1,1)
        _Clock ("Simulation clock", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        // Hide inner faces of the segmented rig before applying translucency.
        Pass
        {
            ColorMask 0
            ZWrite On
        }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 mask : COLOR;
                half4 finish : TEXCOORD0;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 mask : COLOR;
            };
            half4 _Color;
            float _Clock;
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                half luma = dot(v.mask.rgb,half3(.213,.715,.072));
                o.mask = v.finish.w > 1.5h ? half4(luma,1-luma,saturate(v.finish.z),.22*luma) : v.mask;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 view = normalize(_WorldSpaceCameraPos-i.world);
                half3 n = normalize(i.normal);
                half rim = pow(1.0h-saturate(dot(n,view)),1.7h);
                half band = smoothstep(.35h,.98h,sin(72*i.world.y-_Clock*4));
                half sweep = pow(saturate(1-abs(frac(.82*i.world.y-.46*_Clock)-.5)*2),10);
                half light = .48h + .2h*n.y + .12h*i.mask.r - .22h*i.mask.g + .34h*i.mask.b;
                half3 color = _Color.rgb*(light+rim+.36*band+.62*sweep) + .4*i.mask.a + .35*rim;
                return half4(color,saturate(.64 + .3*rim + .12*band + .18*sweep));
            }
            ENDCG
        }
    }
    FallBack Off
}
