Shader "GeneGear/ContactShadow"
{
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Blend DstColor Zero
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Shadow { float4 pos : SV_POSITION; half3 zone : TEXCOORD0; };
            Shadow vert(float4 position : POSITION, half3 uv : TEXCOORD0)
            {
                Shadow o;
                o.pos = UnityObjectToClipPos(position);
                o.zone = uv;
                return o;
            }
            half4 frag(Shadow i) : SV_Target
            {
                half penumbra = saturate(1-dot(i.zone.xy,i.zone.xy));
                return half4(1-half3(1,.937,.87)*penumbra*penumbra*i.zone.z,1);
            }
            ENDCG
        }
    }
}
