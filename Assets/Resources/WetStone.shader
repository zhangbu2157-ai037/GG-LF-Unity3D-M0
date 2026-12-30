Shader "GeneGear/WetStone"
{
    Properties
    {
        _MainTex ("Surface RGB, height A", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EmissionColor ("Tile marker", Color) = (0,0,0,0)
        _Relief ("Relief", Float) = 3
        _Glossiness ("Smoothness", Range(0,1)) = .42
        _Bank ("Rock projection", Float) = 0
        _Metallic ("Rail metal", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard vertex:Prepare fullforwardshadows addshadow
        sampler2D _MainTex, _GGCanopy;
        half _GGDapple;
        float4 _MainTex_TexelSize, _MainTex_ST;
        half4 _Color, _EmissionColor;
        half _Relief, _Glossiness, _Bank, _Metallic;
        struct Input
        {
            float2 stoneUV;
            float3 worldPos;
            half4 stoneColor;
            half3 surface;
        };
        void Prepare(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            bool authored = v.texcoord.w>1.5;
            float3 n = abs(v.normal);
            bool top = n.y>max(n.x,n.z);
            bool side = n.x>n.z && !top;
            float3 local = v.vertex.xyz;
            float3 scale = float3(length(unity_ObjectToWorld._m00_m10_m20),
                                  length(unity_ObjectToWorld._m01_m11_m21),
                                  length(unity_ObjectToWorld._m02_m12_m22));
            float3 pos = _Bank>.5 ? local*scale*.62 : local;
            o.stoneUV = .5+(top ? pos.xz : side ? pos.zy : pos.xy);
            if (!authored) o.stoneUV = v.texcoord.xy*_MainTex_ST.xy+_MainTex_ST.zw;
            if (authored)
            {
                float3 u = side ? float3(0,0,1) : float3(1,0,0);
                v.tangent.xyz = normalize(u-v.normal*dot(u,v.normal));
                v.tangent.w = top ? -sign(v.normal.y) : side ? -sign(v.normal.x) : sign(v.normal.z);
            }
            o.stoneColor = authored ? v.color : half4(1,1,1,1);
            o.surface = half3(authored ? v.texcoord.x : 0, authored ? v.texcoord.z : 0,
                              authored ? (top && v.normal.y>0 && local.y>.49 ? 1 : 0) : -1);
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.stoneUV;
            half4 stone = tex2D(_MainTex,uv);
            float2 du = _MainTex_TexelSize.xy;
            half2 slope = stone.a - half2(tex2D(_MainTex,uv+float2(du.x,0)).a,
                                         tex2D(_MainTex,uv+float2(0,du.y)).a);
            o.Normal = normalize(half3(slope*_Relief,1));
            half wet = saturate(1.71-2.55*stone.a);
            half3 tint = _Color.rgb;
            if (i.surface.z>=0 && _Bank<1.5)
            {
                half3 face = i.stoneColor.rgb*(_Bank>.5 ? 1.32 : 1.05);
                tint = _Bank>.5 ? face : lerp(face,tint,i.surface.z);
            }
            half ao = i.stoneColor.a;
            float2 projected = (i.worldPos.xz-i.worldPos.y*float2(.53,.73))*(1.0/12.0);
            half canopy = lerp(1,tex2D(_GGCanopy,projected).a,.593*_GGDapple);
            o.Albedo = stone.rgb*tint*(.76+.24*ao)*canopy;
            o.Occlusion = ao*lerp(.55,1,saturate(stone.a*1.86));
            o.Metallic = _Bank>1.5 ? _Metallic : i.surface.x;
            o.Smoothness = saturate(_Glossiness+wet*.19+i.surface.x*.23);
            o.Emission = _EmissionColor.rgb + tint*i.surface.y*.49;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
