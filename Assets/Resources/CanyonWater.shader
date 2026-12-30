Shader "GeneGear/CanyonWater"
{
    Properties
    {
        _MainTex ("Slope, height and caustics", 2D) = "gray" {}
        _Flow ("Current", Float) = 0
        _Gain ("Brightness", Float) = 1
        _Shore ("Platform half extent", Vector) = (4,3,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard alpha:fade fullforwardshadows
        sampler2D _MainTex;
        float _Flow, _Gain;
        float4 _Shore;
        struct Input { float3 worldPos; };
        void surf(Input i,inout SurfaceOutputStandard o)
        {
            float2 p = i.worldPos.xz;
            half4 a = tex2D(_MainTex,p*float2(.17,.23)+_Flow*float2(.018,.009));
            half4 b = tex2D(_MainTex,p.yx*float2(.225,.177)-_Flow*float2(.011,.021));
            half2 slope = (a.xy+b.yx-1)*.47h;
            half3 n = normalize(half3(slope.x,1,slope.y));
            half3 view = normalize(_WorldSpaceCameraPos-i.worldPos);
            half fresnel = pow(1-saturate(dot(view,n)),3);
            half3 r = reflect(-view,n);
            half4 sampleColor = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,r,1.4);
            half3 reflection = DecodeHDR(sampleColor,unity_SpecCube0_HDR);
            float2 distance = abs(p)-_Shore.xy;
            half bank = max(distance.x,distance.y);
            half shadow = smoothstep(-.11,.59,bank);
            half fringe = 1-smoothstep(.015,.185,abs(bank-.066+(a.z-.5)*.29));
            half foam = fringe*saturate((a.w+b.w+.3)*(.39+b.z));
            half glint = pow(saturate(dot(r,normalize(half3(-.3,.84,.55)))),92);
            half3 bottom = lerp(half3(.024,.164,.203),half3(.052,.452,.431),saturate(a.b*b.b*2.34));
            half3 caustics = half3(.21,.65,.61)*(.315*a.w*b.w+.066*(a.w+b.w))*shadow;
            o.Normal = normalize(half3(slope.x,slope.y,1));
            o.Albedo = bottom*(.39+.342*shadow);
            o.Metallic = .12;
            o.Smoothness = .75;
            o.Emission = (caustics+reflection*(.105+.49*fresnel)+half3(.59,.92,.9)*(foam*.52+glint*.38))*_Gain;
            o.Alpha = .91+.08*foam;
        }
        ENDCG
    }
    FallBack Off
}
