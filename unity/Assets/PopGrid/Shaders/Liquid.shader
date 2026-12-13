// 물 합성: 밀도 텍스처(Blob이 쌓인 것)를 기준값으로 잘라 하나의 매끈한 물 덩어리로 그림.
// - 경계: 밀도 = 기준값인 곳 (부드러운 안티에일리어싱)
// - 두꺼운 테두리: 경계 바로 안쪽 띠를 짙은 파랑으로 (만화풍)
// - 입체감: 밀도의 기울기로 가짜 법선을 만들어 왼쪽 위 빛 → 굵은 하이라이트, 아래쪽 반사광
// 화면 전체를 덮는 사각형에 그리며, 물 카메라와 메인 카메라의 화면이 같아서 사각형 uv로 그대로 읽음.
Shader "PopGrid/Liquid"
{
    Properties
    {
        _MainTex ("Field", 2D) = "black" {}
        _Threshold ("Threshold", Float) = 0.45
        _Deep ("Deep", Color) = (0.07, 0.42, 0.92, 1)
        _Shallow ("Shallow", Color) = (0.36, 0.78, 1.0, 1)
        _Outline ("Outline", Color) = (0.04, 0.20, 0.52, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _Threshold; float4 _Deep, _Shallow, _Outline;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float F(float2 uv) { return tex2D(_MainTex, uv).r; }

            fixed4 frag (v2f i) : SV_Target
            {
                float f = F(i.uv);
                float T = _Threshold;
                float aa = max(fwidth(f), 1e-4);
                float a = smoothstep(T - aa, T + aa, f);
                if (a <= 0.001) return 0;

                float2 d = _MainTex_TexelSize.xy * 1.5;
                float2 g = float2(F(i.uv + float2(d.x, 0)) - F(i.uv - float2(d.x, 0)), F(i.uv + float2(0, d.y)) - F(i.uv - float2(0, d.y)));
                float3 n = normalize(float3(-g * 34.0, 1.0));
                float3 L = normalize(float3(-0.55, 0.65, 0.55));
                float depth = saturate((f - T) / 0.55);

                // 바탕: 가장자리는 맑은 하늘색, 안쪽은 깊은 파랑. 빛 받는 쪽은 더 밝게
                float lit = saturate(dot(n, L));
                float3 c = lerp(_Shallow.rgb, _Deep.rgb, smoothstep(0.0, 1.0, depth) * 0.85);
                c = lerp(c, _Shallow.rgb * 1.15, lit * 0.35);

                // 아래쪽 반사광 (물방울 아랫부분이 밝게 비침)
                float bottom = saturate(dot(n, normalize(float3(0.2, -1.0, 0.4))));
                c += float3(0.35, 0.65, 1.0) * smoothstep(0.55, 0.9, bottom) * 0.45;

                // 굵은 하이라이트 (만화풍: 계단처럼 끊어지게)
                float spec = dot(reflect(-L, n), float3(0, 0, 1));
                c = lerp(c, float3(0.80, 0.94, 1), smoothstep(0.55, 0.60, spec) * 0.35);
                c = lerp(c, float3(1, 1, 1), smoothstep(0.74, 0.78, spec) * 0.95);
                // 왼쪽 위 안쪽 초승달 반사: 왼쪽 위로 조금 가면 물 밖이고, 지금은 충분히 안쪽인 곳
                float2 o = float2(-1.0, 1.0) * _MainTex_TexelSize.xy * 5.0;
                float cres = smoothstep(T + 0.10, T + 0.16, f) * (1 - smoothstep(T - 0.05, T + 0.08, F(i.uv + o)));
                c = lerp(c, float3(1, 1, 1), cres * 0.9);

                // 두꺼운 테두리
                float band = 1 - smoothstep(T + 0.02, T + 0.09, f);
                c = lerp(c, _Outline.rgb, band * 0.9);

                return float4(c, a * 0.96);
            }
            ENDCG
        }
    }
}
