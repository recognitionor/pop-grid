// 칸 바닥: 둥근 잎사귀 받침 (밝은 캐주얼 톤). 젖은 자국, 얼음(성에), 벽(나무 그루터기), ★ 목표 테, 미리보기·힌트 표시.
// 메시는 칸 크기 1×1 사각형(로컬 -0.5..0.5). 그림자를 위해 조금 크게 그려도 됨(_Scale).
Shader "PopGrid/Pad"
{
    Properties
    {
        _Wet ("Wet", Float) = 0
        _Ice ("Ice", Float) = 0
        _Wall ("Wall", Float) = 0
        _Target ("Target", Float) = 0
        _Hint ("Hint", Float) = 0
        _Preview ("Preview", Float) = 0
        _Seed ("Seed", Float) = 0
        _T ("Time", Float) = 0
        _OwnTint ("Owner", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Wet, _Ice, _Wall, _Target, _Hint, _Preview, _Seed, _T; float4 _OwnTint;
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.p = v.vertex.xy * 2.0; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            float sdRound(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }
            float4 over(float4 dst, float4 src) { float a = src.a + dst.a * (1 - src.a); float3 c = (src.rgb * src.a + dst.rgb * dst.a * (1 - src.a)) / max(a, 1e-4); return float4(c, a); }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.p;   // -1..1
                float4 col = 0;
                // 그림자 (아래로 살짝)
                float ds = sdRound(p - float2(0.03, -0.07), float2(0.86, 0.86), 0.34);
                col = over(col, float4(0.20, 0.32, 0.18, 0.28 * (1 - smoothstep(-0.05, 0.10, ds))));
                float d = sdRound(p, float2(0.86, 0.86), 0.34);
                float inside = 1 - smoothstep(-0.015, 0.015, d);

                if (_Wall > 0.5)
                {   // 벽: 나무 그루터기 (나이테)
                    float r = length(p * float2(1.0, 1.05));
                    float rings = 0.5 + 0.5 * sin(r * 26.0 + vnoise(p * 3.0 + _Seed) * 4.0);
                    float3 wood = lerp(float3(0.55, 0.36, 0.20), float3(0.72, 0.52, 0.30), rings * 0.6);
                    wood = lerp(wood, float3(0.36, 0.22, 0.12), smoothstep(-0.20, 0.0, d));     // 껍질 테두리
                    wood *= 0.9 + 0.2 * smoothstep(0.6, -0.6, p.y);                               // 위쪽 밝게
                    col = over(col, float4(wood, inside));
                    return col;
                }

                // 잎 받침: 위쪽 밝은 연두 → 아래 진한 초록, 가운데 잎맥, 테두리 진하게
                float3 leaf = lerp(float3(0.36, 0.68, 0.26), float3(0.58, 0.86, 0.38), smoothstep(-0.9, 0.9, p.y + p.x * 0.3));
                float vein = (1 - smoothstep(0.0, 0.035, abs(p.x * 0.9 + p.y * 0.25))) * smoothstep(0.85, 0.3, abs(p.y));
                float side = (1 - smoothstep(0.0, 0.03, abs(frac((p.y - abs(p.x) * 0.55) * 2.6 + 0.5) - 0.5) * 0.4)) * smoothstep(0.75, 0.2, abs(p.x)) * step(0.08, abs(p.x));
                leaf = lerp(leaf, float3(0.80, 0.95, 0.55), (vein * 0.55 + side * 0.25));
                leaf *= 0.94 + 0.10 * vnoise(p * 6.0 + _Seed * 5.0);
                float rim = smoothstep(-0.14, 0.0, d);
                leaf = lerp(leaf, float3(0.22, 0.48, 0.18), rim * 0.85);
                leaf = lerp(leaf, _OwnTint.rgb, _OwnTint.a * 0.55);
                col = over(col, float4(leaf, inside));

                // 젖은 자국: 물이 있었던 자리 (짙은 얼룩)
                float wet = (1 - smoothstep(0.30, 0.46, length(p * float2(1.0, 1.1) + float2(0, 0.05)))) * _Wet;
                col.rgb = lerp(col.rgb, col.rgb * 0.72, wet * 0.6 * inside);

                if (_Ice > 0.5)
                {   // 성에: 하얀 결정 + 파란 테
                    float n = 0.6 * vnoise(p * 6.0 + _Seed * 3.0) + 0.4 * vnoise(p * 17.0 - _Seed);
                    float frost = (0.35 + 0.45 * n) * smoothstep(0.0, -0.06, d);
                    col.rgb = lerp(col.rgb, float3(0.88, 0.97, 1.0), frost * 0.75);
                    float irim = 1 - smoothstep(0.0, 0.07, abs(d + 0.06));
                    col.rgb = lerp(col.rgb, float3(0.55, 0.85, 1.0), irim * inside);
                }
                float edge = 1 - smoothstep(0.0, 0.09, abs(d + 0.05));
                if (_Target > 0.5) col.rgb = lerp(col.rgb, float3(1.0, 0.80, 0.18), edge * (0.85 + 0.15 * sin(_T * 4.0)) * inside);
                if (_Preview > 1.5) col.rgb = lerp(col.rgb, float3(1.0, 0.45, 0.15), (edge * 0.95 + 0.18) * inside);
                else if (_Preview > 0.5) col.rgb = lerp(col.rgb, float3(1.0, 0.95, 0.65), (edge * 0.6 + 0.10) * inside);
                if (_Hint > 0.5) col.rgb = lerp(col.rgb, float3(1.0, 0.97, 0.55), (edge + 0.25) * (0.55 + 0.45 * sin(_T * 6.0)) * inside);
                return col;
            }
            ENDCG
        }
    }
}
