Shader "GeneGear/FieldInk"
{
    Properties { _MainTex ("Corona, ribbon, star and flash", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Mark
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                half3 uv : TEXCOORD0;
            };
            struct Ink
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                half3 uv : TEXCOORD0;
            };
            Ink vert(Mark v)
            {
                Ink o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Ink i) : SV_Target
            {
                half4 c = i.color;
                half shape = i.uv.z;
                if (shape < .5) return c;
                if (shape > 4.5)
                {
                    half rim = smoothstep(.68,.96,i.uv.y);
                    half light = .79+.35*i.uv.y+.18*rim;
                    c.rgb = c.rgb*light + rim*.036;
                    return c;
                }
                half4 ink = tex2D(_MainTex,i.uv.xy);
                if (shape < 1.5)
                {
                    c.a *= saturate(ink.g*1.55+.055);
                    c.rgb += .119*pow(ink.g,5);
                }
                else if (shape < 2.5)
                {
                    c.a *= saturate(ink.r*1.5+ink.b*.88);
                    c.rgb += .44*ink.r;
                }
                else if (shape < 3.5)
                {
                    c.a *= saturate(ink.a*1.6+.16*ink.b);
                    c.rgb += .71*ink.a;
                }
                else
                {
                    c.a *= saturate(ink.b*1.86+.18*ink.r);
                    c.rgb += .46*ink.b;
                }
                return c;
            }
            ENDCG
        }
    }
}
