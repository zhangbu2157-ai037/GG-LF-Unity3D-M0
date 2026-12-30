Shader "GeneGear/UnitPalette"
{
    Properties
    {
        _Color ("Faction", Color) = (1,1,1,1)
        _Metal ("Metal armour", Range(0,1)) = 0
        _Landscape ("Foliage", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow vertex:SurfaceData finalcolor:SoftHighlight
        struct Input
        {
            fixed4 color : COLOR;
            float3 worldPos;
            half3 worldNormal;
            half4 finish;
        };
        void SurfaceData(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.finish = v.texcoord;
        }
        fixed4 _Color;
        half _Metal, _Landscape;
        half _GGFill, _GGDapple;
        sampler2D _GGCanopy;

        // Compress the bright shoulder only. Retain hue on the shared metal/ceramic palette.
        void SoftHighlight(Input i, SurfaceOutputStandard o, inout fixed4 color)
        {
            half luma = dot(color.rgb,half3(.2126h,.7152h,.0722h));
            half over = max(0,luma-.72h);
            color.rgb *= 1 - over*over / ((over+.19h)*max(.01h,luma));
            color.rgb = lerp(color.rgb,lerp(color.rgb,luma.xxx,.09)*half3(.64,.73,.766),_Landscape);
        }

        // New meshes supply pigments. Fallback recipes use masks for the five palette regions.
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half4 m = i.color;
            half3 view = normalize(_WorldSpaceCameraPos-i.worldPos);
            half3 n = normalize(i.worldNormal);
            half edge = 1-saturate(dot(view,n));
            // Blender pigments travel as sRGB + baked visibility. The fourth UV
            // component distinguishes the authored finish from legacy masks.
            if (i.finish.w > 1.5h)
            {
                half metal = i.finish.x;
                half smoothness = i.finish.y;
                half glow = i.finish.z;
                half3 pigment = m.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    pigment = GammaToLinearSpace(pigment);
                #endif
                float2 projected = (i.worldPos.xz-i.worldPos.y*float2(.53,.73))*(1.0/12.0);
                half canopy = lerp(1,tex2D(_GGCanopy,projected).a,.54*_GGDapple);
                o.Albedo = pigment*(.72h+.28h*m.a)*(1-.26h*saturate(glow))*canopy;
                o.Metallic = metal;
                o.Smoothness = smoothness;
                o.Occlusion = m.a;
                half3 r = reflect(-view,n);
                half3 sky = lerp(half3(.07,.12,.14),half3(.44,.64,.83),smoothstep(-.21,.84,r.y));
                half3 sheen = lerp(half3(.092,.134,.142),pigment,metal);
                half3 ambient = sky*sheen*(.34h+.53h*smoothness);
                half3 rim = half3(.38,.63,.71)*edge*edge*(.07+.12*metal);
                o.Emission = (ambient+rim)*m.a*(1+_GGFill) + pigment*glow*.56h;
                o.Alpha = 1;
                return;
            }
            half dark = saturate(1 - dot(m,half4(1,1,1,1)));
            half3 base = _Color.rgb;
            o.Albedo = base * dot(m,half4(.91,.41,.48,.45)) + .55*m.a + half3(.16,.20,.24)*dark;
            // Keep the original mask-based finish legible with reflections disabled.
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
