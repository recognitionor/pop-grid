// 유리창 위 물방울 한 칸. 그림 파일 없이 수식으로 그림.
// 메시: 칸 하나 크기의 사각형을 아래로 늘린 것 (로컬 x -0.5..0.5, y -1.1..0.5). 칸 자체는 y -0.5..0.5.
// _Level: 0 젖은 자국 · 1 작은 방울 · 2 큰 방울 · 3 떨어지기 직전(아래로 처진 눈물 모양). 소수도 됨(연출 중간값).
// _Stretch: 0..1 떨어지기 직전 아래로 늘어나는 정도. _Wobble: 떨림 세기. _Plate: 칸 바닥(창 유리 한 칸) 그리기.
Shader "PopGrid/Droplet"
{
    Properties
    {
        _Level ("Level", Float) = 1
        _Stretch ("Stretch", Range(0,1)) = 0
        _Wobble ("Wobble", Float) = 0
        _Ice ("Ice", Float) = 0
        _Wall ("Wall", Float) = 0
        _Plate ("Plate", Float) = 1
        _Alpha ("Alpha", Float) = 1
        _Seed ("Seed", Float) = 0
        _T ("Time", Float) = 0
        _Target ("Target ring", Float) = 0
        _Hint ("Hint", Float) = 0
        _Preview ("Preview", Float) = 0
        _Tint ("Tint", Color) = (0.70, 0.86, 1.0, 1)
        _OwnTint ("Owner tint", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Level, _Stretch, _Wobble, _Ice, _Wall, _Plate, _Alpha, _Seed, _T, _Target, _Hint, _Preview;
            float4 _Tint, _OwnTint;

            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.p = v.vertex.xy * 2.0; return o; }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            float sdRoundBox(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }
            float4 over(float4 dst, float4 src) { float a = src.a + dst.a * (1 - src.a); float3 c = (src.rgb * src.a + dst.rgb * dst.a * (1 - src.a)) / max(a, 1e-4); return float4(c, a); }

            // 물방울 모양의 거리 함수 (음수 = 안쪽). 반지름 R, 아래로 처짐 tear(0..1), 늘어남 st(0..1)
            float dropSD(float2 p, float R, float tear, float st, float wob)
            {
                // 각도에 따라 반지름이 부드럽게 바뀌는 눈물 모양: 위쪽 반은 원, 아래로 갈수록 길어짐 (꺾이는 곳 없음)
                float2 q = p;
                q.y += R * (0.10 * tear + 0.30 * st);                 // 무게중심이 아래로
                float ang = atan2(q.y, q.x);
                float below = saturate(-sin(ang));                     // 0 = 위·옆, 1 = 바로 아래
                float elong = 0.28 * tear + 1.15 * st;
                float r = R * (1.0 + elong * below * below * (1.0 + 0.6 * below))  // 아래로 늘어남
                            * (1.0 - 0.10 * st * (1.0 - below));       // 늘어나면 위·옆이 살짝 좁아짐
                r *= 1.0 + wob * (0.035 * sin(ang * 3.0 + _T * 13.0 + _Seed * 6.0) + 0.025 * sin(ang * 5.0 - _T * 17.0));
                return (length(q) - r) / (1.0 + 0.5 * elong * below); // 늘어난 쪽은 거리 보정 (가장자리 부드럽게)
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.p;                    // 칸: -1..1 (아래로 -2.2까지 늘어남)
                float4 col = float4(0, 0, 0, 0);
                float inCell = step(abs(p.x), 1.0) * step(-1.0, p.y) * step(p.y, 1.0);

                // ── 칸 바닥: 김 서린 유리 한 칸 ──
                if (_Plate > 0.5)
                {
                    float d = sdRoundBox(p, float2(0.94, 0.94), 0.22);
                    float a = (1 - smoothstep(-0.01, 0.02, d)) * inCell;
                    float edge = 1 - smoothstep(0.0, 0.10, abs(d + 0.04));
                    float4 plate = float4(0.80, 0.88, 0.98, 0.07 + 0.08 * edge);
                    if (_Preview > 1.5) plate = float4(1.0, 0.55, 0.30, 0.30 + 0.55 * edge);      // 이번 탭에 터질 칸
                    else if (_Preview > 0.5) plate = float4(1.0, 0.90, 0.60, 0.10 + 0.20 * edge); // 값만 받는 칸
                    if (_Hint > 0.5) plate = float4(1.0, 0.95, 0.6, 0.22 + 0.45 * edge * (0.6 + 0.4 * sin(_T * 6.0)));
                    plate.rgb = lerp(plate.rgb, _OwnTint.rgb, _OwnTint.a);
                    plate.a = max(plate.a, _OwnTint.a * 0.35 * a);
                    col = over(col, float4(plate.rgb, plate.a * a));

                    if (_Wall > 0.5)
                    {   // 벽: 물이 묻지 않는 창틀 조각 (짙은 칸 + 빗금)
                        float h = step(0.5, frac((p.x + p.y) * 3.0));
                        float4 w = float4(lerp(0.10, 0.16, h), lerp(0.11, 0.17, h), lerp(0.16, 0.22, h), 0.95 * a);
                        col = over(col, w);
                        return float4(col.rgb, col.a * _Alpha);
                    }
                    if (_Ice > 0.5)
                    {   // 얼음: 성에 낀 칸 (흰 결 + 파란 테)
                        // 성에: 부드러운 잡음 두 겹 + 가장자리로 갈수록 짙게
                        float n = 0.6 * vnoise(p * 7.0 + _Seed * 3.0) + 0.4 * vnoise(p * 19.0 - _Seed);
                        float toEdge = saturate(1 + d / 0.5);
                        float frost = (0.10 + 0.30 * n + 0.25 * toEdge) * (1 - smoothstep(-0.05, 0.0, d));
                        float rim = 1 - smoothstep(0.0, 0.06, abs(d + 0.06));
                        col = over(col, float4(0.85, 0.95, 1.0, frost * 0.6));
                        col = over(col, float4(0.75, 0.92, 1.0, rim * 0.9 * a));
                    }
                    if (_Target > 0.5)
                    {   // ★ 구출 목표: 금색 테
                        float rim = 1 - smoothstep(0.0, 0.05, abs(d + 0.03));
                        col = over(col, float4(1.0, 0.82, 0.35, rim * (0.75 + 0.25 * sin(_T * 3.0)) * a));
                    }
                }

                // ── 물방울 ──
                float L = _Level;
                if (L < 0.35)
                {   // 0: 젖은 자국만 (옅은 고리)
                    float d0 = length(p * float2(1.0, 1.08)) - 0.30;
                    float ring = (1 - smoothstep(0.0, 0.05, abs(d0))) * 0.18 * (1 - L / 0.35);
                    col = over(col, float4(0.85, 0.92, 1.0, ring));
                    return float4(col.rgb, col.a * _Alpha);
                }
                float R = L < 1 ? lerp(0.18, 0.40, saturate((L - 0.35) / 0.65))
                        : L < 2 ? lerp(0.40, 0.58, L - 1)
                        : L < 3 ? lerp(0.58, 0.70, L - 2)
                        : 0.70 + 0.12 * saturate(L - 3);           // 3 넘으면 부풀어 오름
                float tear = saturate(L - 2.0);
                float d = dropSD(p, R, tear, _Stretch, _Wobble);
                float body = 1 - smoothstep(-0.015, 0.015, d);
                if (body <= 0) return float4(col.rgb, col.a * _Alpha);

                // 굴절 느낌: 가장자리가 짙고 안쪽은 맑음, 아래쪽에 모인 빛, 왼쪽 위 반사광
                float2 q = p / R;
                float edgeT = saturate(1 + d / (R * 0.55));                    // 0 안쪽 → 1 가장자리
                float3 c = lerp(_Tint.rgb * 0.45, _Tint.rgb * 1.05, 0.5 + 0.5 * q.y);
                c = lerp(c, float3(0.05, 0.09, 0.18), edgeT * edgeT * 0.70);    // 테두리 어둡게 (렌즈처럼)
                float caustic = smoothstep(0.35, 0.0, length(q - float2(0.10, -0.55))) * (1 - edgeT);
                c += float3(0.55, 0.75, 1.0) * caustic * 0.55;
                float spec = smoothstep(0.30, 0.0, length((q - float2(-0.36, 0.42)) * float2(1.0, 1.6)));
                float spec2 = smoothstep(0.10, 0.0, length(q - float2(0.38, -0.25)));
                c += spec * 0.95 + spec2 * 0.45;
                c = lerp(c, _OwnTint.rgb, _OwnTint.a * 0.55);
                float a = body * (0.38 + 0.50 * edgeT + 0.4 * spec + 0.3 * caustic);  // 가운데는 비쳐 보이게
                col = over(col, float4(c, saturate(a)));
                return float4(col.rgb, col.a * _Alpha);
            }
            ENDCG
        }
    }
}
