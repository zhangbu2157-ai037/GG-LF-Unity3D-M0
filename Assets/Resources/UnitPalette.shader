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
        #pragma shader_feature_local _EMISSION
        #pragma surface surf Standard fullforwardshadows addshadow
        struct Input { fixed4 color : COLOR; };
        fixed4 _Color;
        half _Metal;

        // Each generated primitive has its own vertices. RGBA selects main, deep,
        // emissive or light; an all-zero mask denotes the dark trim.
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half4 m = i.color;
            half dark = saturate(1 - dot(m,half4(1,1,1,1)));
            half3 base = _Color.rgb;
            o.Albedo = base * dot(m,half4(.85,.32,.48,.45)) + .55*m.a + half3(.08,.09,.10)*dark;
            #ifdef _EMISSION
                o.Emission = base * (.92*m.b);
            #endif
            o.Metallic = dot(m,half4(.05+.7*_Metal,.6*_Metal,0,.1+.4*_Metal)) + dark*(.2+.5*_Metal);
            o.Smoothness = dot(m,half4(.3+.25*_Metal,.35,.65,.5)) + dark*.4;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack Off
}
