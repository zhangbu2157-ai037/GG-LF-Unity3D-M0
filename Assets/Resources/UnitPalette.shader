Shader "GeneGear/UnitPalette"
{
    Properties
    {
        _Color ("Faction", Color) = (1,1,1,1)
        _Metal ("Metal armour", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow finalcolor:SoftHighlight
        struct Input { fixed4 color : COLOR; half3 viewDir; };
        fixed4 _Color;
        half _Metal;
        half _GGFill;

        // Compress the bright shoulder only. Retain hue on the shared metal/ceramic palette.
        void SoftHighlight(Input i, SurfaceOutputStandard o, inout fixed4 color)
        {
            half luma = dot(color.rgb,half3(.2126h,.7152h,.0722h));
            half over = max(0,luma-.78h);
            color.rgb *= 1 - over*over / ((over+.21h)*max(.01h,luma));
        }

        // Each generated primitive has its own vertices. RGBA selects main, deep,
        // emissive or light; an all-zero mask denotes the dark trim.
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half4 m = i.color;
            half dark = saturate(1 - dot(m,half4(1,1,1,1)));
            half3 base = _Color.rgb;
            o.Albedo = base * dot(m,half4(.91,.41,.48,.45)) + .55*m.a + half3(.16,.20,.24)*dark;
            // The canyon has no reflection probe. Supply a cool sky reflection to the
            // bevels so even the gun barrel and recessed gear remain legible in shade.
            half edge = 1-saturate(normalize(i.viewDir).z);
            half3 sky = half3(.64,.82,1);
            half3 fill = o.Albedo*(.07+.095*_Metal) + sky*edge*edge*(.052+.052*_Metal);
            o.Emission = base*(.72*m.b) + fill*(1+_GGFill);
            o.Metallic = dot(m,half4(.05+.52*_Metal,.44*_Metal,0,.1+.34*_Metal)) + dark*(.2+.26*_Metal);
            o.Smoothness = dot(m,half4(.3+.25*_Metal,.35,.65,.5)) + dark*.4;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack Off
}
