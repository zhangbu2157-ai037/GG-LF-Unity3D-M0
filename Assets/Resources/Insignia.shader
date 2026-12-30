Shader "GeneGear/Insignia"
{
    Properties
    {
        _Color ("Protocol tint", Color) = (1,1,1,1)
        _Focus ("Focus", Range(0,1)) = 0
        _Blight ("Expedition residue", Range(0,1)) = 0
        _Patina ("Metal pattern offset", Float) = 0
        _Unlocked ("Unlocked", Float) = 1
        _MetalMap ("Weathering", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard vertex:Stamp fullforwardshadows addshadow
        sampler2D _MetalMap;
        half4 _Color;
        half _Focus, _Blight, _Patina, _Unlocked;
        struct Input
        {
            half4 color : COLOR;
            half3 finish;
            float2 die;
            float3 worldPos;
            float3 worldNormal;
        };
        void Stamp(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.die = v.vertex.xy*2;
            o.finish = v.texcoord.xyz;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half4 grain = tex2D(_MetalMap,i.die*.7+_Patina);
            half3 view = normalize(_WorldSpaceCameraPos-i.worldPos);
            half3 n = normalize(i.worldNormal);
            half edge = 1-saturate(dot(n,view));
            half3 rgb = i.color.rgb;
            half y = dot(rgb,half3(.2126,.7152,.0722));
            half3 dye = lerp(y*half3(.75,.82,.82),rgb,_Unlocked);
            half rust = saturate((1.54*_Blight-.42-i.die.y+grain.r*.64)*_Blight);
            rust *= smoothstep(.32,.74,length(i.die))*smoothstep(.38,.74,grain.a);
            dye = lerp(dye,half3(.48,.176,.091),rust);
            half pigment = saturate(1.88*max(rgb.b-rgb.r,rgb.g-rgb.r));
            half shine = .5+.5*sin(4.5*i.die.x+4*i.die.y+3*_Focus);
            half alloy = i.finish.x;
            o.Albedo = dye*(.78+.31*grain.a)*i.color.a;
            o.Metallic = alloy;
            o.Smoothness = saturate(i.finish.y+.04-.19*rust+.1*(grain.g-.65));
            o.Occlusion = i.color.a;
            half3 edgeLight = half3(.81,.89,.97)*edge*edge*.143;
            o.Emission = dye*(.21+alloy*(.13+.18*shine)+i.finish.z*.39*_Unlocked)
                       + _Color.rgb*_Focus*(.096+.23*pigment+.11*shine) + edgeLight;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
