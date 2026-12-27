Shader "GeneGear/RadiationAccumulate"
{
    Properties
    {
        _InvExtent ("Inverse world extent", Float) = 1
        _InvScale ("Encoding factor", Float) = 1
        _Wavelength ("Wavelength in cells", Float) = 1
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _InvExtent, _InvScale, _Wavelength;
            struct Wave { float4 pos : SV_POSITION; float4 pulse : TEXCOORD0; };
            Wave vert(float4 vertex : POSITION, float4 pulse : TEXCOORD0)
            {
                Wave o;
                float2 clip = vertex.xz * _InvExtent;
                #if UNITY_UV_STARTS_AT_TOP
                    clip.y = -clip.y;
                #endif
                o.pos = float4(clip,.5,1);
                o.pulse = pulse;
                return o;
            }
            float4 frag(Wave i) : SV_Target
            {
                float distance = length(i.pulse.xy);
                float lag = i.pulse.z - distance;
                float front = saturate(lag / max(fwidth(distance),.0001));
                float cycles = lag / _Wavelength;
                float tail = 1 - smoothstep(.55,1.6,cycles);
                float e = i.pulse.w * front * tail * cos(UNITY_TWO_PI * cycles) * _InvScale;
                return float4(max(e,0),max(-e,0),0,0);
            }
            ENDCG
        }
    }
}
