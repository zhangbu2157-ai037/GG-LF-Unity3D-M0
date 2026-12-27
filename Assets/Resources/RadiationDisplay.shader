Shader "GeneGear/RadiationDisplay"
{
    Properties
    {
        _MainTex ("Positive and negative field", 2D) = "black" {}
        _Scale ("Decoding factor", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Scale;
            struct Projection { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Projection vert(float4 v : POSITION, float2 uv : TEXCOORD0)
            {
                Projection o;
                o.pos = UnityObjectToClipPos(v);
                o.uv = uv;
                return o;
            }
            half4 frag(Projection i) : SV_Target
            {
                float2 field = tex2D(_MainTex,i.uv).rg;
                float e = (field.x-field.y)*_Scale;
                float intensity = e*e;
                // Monotone response, no ambient term: a node adds exactly zero light.
                float b = intensity / (intensity + .24);
                float3 light = float3(.09*b + .82*b*b*b, .85*b*b + .22*b, b);
                return half4(light,0);
            }
            ENDCG
        }
    }
}
