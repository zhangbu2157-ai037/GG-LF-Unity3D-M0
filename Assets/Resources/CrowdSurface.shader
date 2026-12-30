Shader "GeneGear/CrowdSurface"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        // Evaluate the distant enemy's lacquer and rim at its vertices. The real
        // shadow map is still sampled in screen space so neighbours cast onto it.
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            half _GGFill;
            struct Result
            {
                float4 pos : SV_POSITION;
                half3 indirect : TEXCOORD0;
                half3 direct : TEXCOORD1;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };
            Result vert(appdata_full v)
            {
                Result o;
                o.pos = UnityObjectToClipPos(v.vertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                half3 view = normalize(WorldSpaceViewDir(v.vertex));
                half3 sun = _WorldSpaceLightPos0.xyz;
                half nl = saturate(dot(n,sun));
                half halfAngle = saturate(dot(n,normalize(view+sun)));
                half glint = pow(halfAngle,20.0h)*v.texcoord.y;
                half rim = 1-saturate(dot(n,view));
                half3 rgb = v.color.rgb;
                half ao = v.color.a;
                half3 fill = lerp(half3(.21,.179,.207),half3(.464,.511,.603),n.y*.5+.5);
                o.indirect = rgb*(ao*fill*(1+_GGFill)+v.texcoord.z*.51);
                o.indirect += half3(.038,.062,.09)*rim*rim;
                o.direct = _LightColor0.rgb*(rgb*nl*(.64+.11*ao) + glint*(.23+v.texcoord.x*.33));
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Result i) : SV_Target
            {
                half4 color = half4(i.indirect+i.direct*SHADOW_ATTENUATION(i),1);
                UNITY_APPLY_FOG(i.fogCoord,color);
                return color;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct Depth { V2F_SHADOW_CASTER; };
            Depth vert(appdata_base v)
            {
                Depth o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            half4 frag(Depth i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack "GeneGear/UnitPalette"
}
