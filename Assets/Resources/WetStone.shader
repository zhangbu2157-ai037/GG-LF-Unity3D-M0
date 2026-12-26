Shader "GeneGear/WetStone"
{
    Properties
    {
        _MainTex ("Stone RGB, height A", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EmissionColor ("Tile marker", Color) = (0,0,0,0)
        _Relief ("Relief", Float) = 3
        _Glossiness ("Smoothness", Range(0,1)) = .42
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        half4 _Color, _EmissionColor;
        half _Relief, _Glossiness;
        struct Input { float2 uv_MainTex; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.uv_MainTex;
            half4 stone = tex2D(_MainTex,uv);
            float2 stepUV = _MainTex_TexelSize.xy;
            half2 slope = stone.a - half2(tex2D(_MainTex,uv+float2(stepUV.x,0)).a,
                                         tex2D(_MainTex,uv+float2(0,stepUV.y)).a);
            o.Normal = normalize(half3(slope * _Relief,1));
            half wet = saturate(1.7 - 2.6*stone.a);
            o.Albedo = stone.rgb * _Color.rgb;
            o.Occlusion = lerp(.55,1,saturate(stone.a*2));
            o.Metallic = .025;
            o.Smoothness = _Glossiness + wet*.24;
            o.Emission = _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
