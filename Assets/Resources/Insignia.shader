Shader "GeneGear/Insignia"
{
    Properties
    {
        _MainTex ("Glyph distance and brushed metal", 2D) = "white" {}
        _Color ("Enamel", Color) = (1,1,1,1)
        _Focus ("Focus", Range(0,1)) = 0
        _Blight ("Expedition residue", Range(0,1)) = 0
        _Patina ("Metal pattern offset", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            half _Focus, _Blight, _Patina;
            half4 frag(v2f_img i):SV_Target
            {
                float2 p = i.uv*2-1;
                float r = length(p);
                half3 map = tex2D(_MainTex,i.uv).rgb;
                float d = map.r*.2;
                float grain = (map.g-.5)*.16 + (map.b-.5)*.085;
                float2 sun = normalize(float2(-.5,.86));
                float side = dot(p,sun);
                float polish = .5+.5*cos(11*side+_Focus*3);
                float bevel = dot(normalize(float2(ddx(d),ddy(d))+float2(1e-6,0)),sun);
                float3 alloy = lerp(float3(.71,.58,.40),_Color.rgb,.35);
                float3 c = float3(.065,.095,.108) + grain*.48 + .055*(1-r) + side*.035;
                // Recessed bed, a turned brass lip and a dark contact shadow.
                c *= 1-.6*smoothstep(.79,.91,r);
                float rim = 1-smoothstep(.026,.036,abs(r-.914));
                float shine = .48+.26*polish + side*(r>.915 ? .38 : -.32) + grain;
                c = lerp(c,alloy*shine,rim);
                c += alloy*(1-smoothstep(.002,.009,abs(r-.855)))*.48;
                c += _Color.rgb * (.055+_Focus*.22) * (1-smoothstep(.04,.17,d));
                c *= .4+.6*smoothstep(.065,.106,d);
                float3 edge = alloy*(.64+.42*bevel+.23*polish+grain);
                float3 enamel = _Color.rgb*(.95+grain+_Focus*.25+bevel*.17);
                enamel += (.07+.12*_Focus)*polish*polish;
                c = lerp(c,edge,1-smoothstep(.061,.071,d));
                c = lerp(c,enamel,1-smoothstep(.032,.043,d));
                // Pitting climbs from the foot of the metal bezel. Keep the identifying glyph intact.
                float phase = _Patina;
                float veins = sin(15*p.x+sin(9*p.y+phase)*2.7)+sin(17*p.y+8*p.x+phase);
                float corrosion = smoothstep(.09,.21,d+r*.09)*smoothstep(.35,.9,r);
                corrosion *= 1-smoothstep(-.88,-.3,p.y+veins*.07-1.1*_Blight);
                float chips = smoothstep(-.08,.12,grain*2.1+.08*veins);
                float3 rust = lerp(float3(.12,.045,.057),float3(.87,.36,.16),chips)*(.68+polish*.26);
                c = lerp(c,rust,corrosion*sqrt(_Blight)*(.82-.39*_Focus));
                return half4(c,1-smoothstep(.943,1,r));
            }
            ENDCG
        }
    }
}
