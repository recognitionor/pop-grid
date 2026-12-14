// 연출용 도형 (만화풍: 채움 + 짙은 테두리). 사각형 uv -1..1 안에 _Shape에 따라 하나를 그림.
// 0 김(부드러운 구름 조각)  1 구름  2 별  3 꽃  4 물결 고리  5 분무기  6 스포이트  7 무지개  8 반짝이  9 비눗방울  10 수증기  11 황금 연꽃
// _P: 도형별 변수 (분무기·스포이트 = 누름 정도, 꽃 = 피어남, 무지개 = 그려진 비율, 물결 = 두께)
Shader "PopGrid/Fx"
{
    Properties
    {
        _Shape ("Shape", Float) = 0
        _Color ("Color", Color) = (1,1,1,1)
        _Color2 ("Color2", Color) = (1,1,1,1)
        _Alpha ("Alpha", Float) = 1
        _P ("Param", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Shape, _Alpha, _P; float4 _Color, _Color2;
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.p = v.texcoord.xy * 2 - 1; return o; }

            static const float3 INK = float3(0.16, 0.20, 0.30);
            float sdCircle(float2 p, float r) { return length(p) - r; }
            float sdBox(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }
            float smin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1 - h); }
            float sdStar(float2 p, float r, float inner)
            {   // 5각 별: 각도에 따라 반지름이 바뀜 (꼭짓점이 위로)
                float a = atan2(p.x, p.y);
                float k = pow(abs(cos(a * 2.5)), 5.0);
                return (length(p) - r * (inner + (1 - inner) * k)) * 0.7;
            }
            // 채움 + 테두리 합성
            float4 ink(float d, float3 fill, float w)
            {
                float aa = fwidth(d) + 1e-4;
                float inside = 1 - smoothstep(-aa, aa, d);
                float edge = 1 - smoothstep(-w - aa, -w + aa, d);
                float3 c = lerp(INK, fill, edge);
                return float4(c, inside);
            }
            float4 over(float4 dst, float4 src) { float a = src.a + dst.a * (1 - src.a); float3 c = (src.rgb * src.a + dst.rgb * dst.a * (1 - src.a)) / max(a, 1e-4); return float4(c, a); }

            // 두 원이 겹친 뾰족한 꽃잎. 끝으로 갈수록 밝은 금빛을 낸다.
            float4 lotusPetal(float2 p, float2 tip, float bend)
            {
                float2 basePos = float2(0, -0.59);
                float2 axis = tip - basePos;
                float2 q = p - (tip + basePos) * 0.5;
                float2 normal = normalize(float2(-axis.y, axis.x));
                float d = max(length(q + bend*normal), length(q - bend*normal))
                          - length(float2(0.5*length(axis), bend)) - 0.045;
                float u = dot(p - basePos, axis) / dot(axis, axis);
                float3 gold = lerp(float3(1,0.48,0.04), float3(1,0.87,0.12), smoothstep(0,0.63,u));
                return ink(d, lerp(gold, float3(1,1,0.78), smoothstep(0.55,0.94,u)), 0.075);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.p; int s = (int)round(_Shape); float4 col = 0;
                if (s == 0)
                {   // 김: 부드러운 흰 덩이 (테두리 없음)
                    float d = length(p);
                    col = float4(1, 1, 1, smoothstep(1.0, 0.2, d) * 0.85);
                }
                else if (s == 1)
                {   // 구름: 동그라미 네 개를 부드럽게 합침 + 아래 납작
                    float d = sdCircle(p - float2(-0.45, -0.15), 0.38);
                    d = smin(d, sdCircle(p - float2(0.0, 0.12), 0.50), 0.12);
                    d = smin(d, sdCircle(p - float2(0.48, -0.12), 0.36), 0.12);
                    d = smin(d, sdBox(p - float2(0.0, -0.32), float2(0.75, 0.18), 0.18), 0.10);
                    col = ink(d, lerp(_Color.rgb, float3(1, 1, 1), smoothstep(-0.4, 0.5, p.y)), 0.07);
                    // 볼 홍조와 눈 (귀엽게)
                    float eyes = min(sdCircle(p - float2(-0.18, -0.05), 0.045), sdCircle(p - float2(0.18, -0.05), 0.045));
                    col.rgb = lerp(col.rgb, INK, (1 - smoothstep(0.0, 0.02, eyes)) * col.a);
                    float blush = min(sdCircle(p - float2(-0.34, -0.17), 0.07), sdCircle(p - float2(0.34, -0.17), 0.07));
                    col.rgb = lerp(col.rgb, float3(1.0, 0.65, 0.70), (1 - smoothstep(0.0, 0.03, blush)) * 0.7 * col.a);
                }
                else if (s == 2)
                {   // 별
                    float d = sdStar(p, 0.95, 0.50);
                    col = ink(d, lerp(_Color.rgb, _Color2.rgb, smoothstep(0.6, -0.6, p.y)), 0.09);
                    float hl = sdCircle(p - float2(-0.18, 0.28), 0.12);
                    col.rgb = lerp(col.rgb, float3(1, 1, 0.9), (1 - smoothstep(0.0, 0.03, hl)) * col.a);
                }
                else if (s == 3)
                {   // 꽃: 꽃잎 5장 (_P = 피어남 0..1) + 가운데
                    float bloom = saturate(_P);
                    float a = atan2(p.y, p.x), r = length(p);
                    float petal = 0.30 + 0.55 * bloom * pow(abs(cos(a * 2.5)), 0.6);
                    float d = r - petal;
                    col = ink(d, lerp(_Color.rgb, _Color2.rgb, saturate(r * 1.2)), 0.08);
                    float dc = sdCircle(p, 0.26);
                    col = over(col, ink(dc, float3(1.0, 0.82, 0.25), 0.06));
                }
                else if (s == 4)
                {   // 물결 고리
                    float d = abs(length(p) - 0.85) - 0.06 * (0.4 + _P);
                    col = float4(_Color.rgb, (1 - smoothstep(-0.02, 0.03, d)) * 0.9);
                }
                else if (s == 5)
                {   // 분무기 (오른쪽 아래에 몸통, 왼쪽으로 노즐). _P = 방아쇠 누름
                    float2 q = p;
                    float body = sdBox(q - float2(0.22, -0.38), float2(0.30, 0.48), 0.16);
                    float neck = sdBox(q - float2(0.22, 0.14), float2(0.14, 0.08), 0.03);
                    float head = sdBox(q - float2(0.12, 0.36), float2(0.36, 0.16), 0.10);
                    float nozzle = sdBox(q - float2(-0.30, 0.38), float2(0.14, 0.06), 0.03);
                    float2 tq = q - float2(-0.02 + 0.08 * _P, 0.10);
                    float trig = sdBox(float2(tq.x * 0.85 + tq.y * 0.5, tq.y), float2(0.06, 0.20), 0.05);
                    col = over(col, ink(trig, float3(0.98, 0.98, 1.0), 0.06));
                    col = over(col, ink(body, lerp(_Color.rgb, _Color.rgb * 1.2, smoothstep(0.4, -0.4, q.x)), 0.07));
                    float liquid = sdBox(q - float2(0.22, -0.55), float2(0.22, 0.26), 0.10);   // 안에 든 물
                    col.rgb = lerp(col.rgb, float3(0.35, 0.72, 1.0), (1 - smoothstep(0.0, 0.02, liquid)) * 0.75);
                    col = over(col, ink(neck, float3(0.95, 0.95, 1.0), 0.06));
                    col = over(col, ink(head, lerp(float3(1,1,1), _Color2.rgb, smoothstep(.5,.2,q.y)), 0.05));
                    col = over(col, ink(nozzle, _Color2.rgb, 0.035));
                    float shine = sdBox(q - float2(0.05, -0.30), float2(0.04, 0.26), 0.04);
                    col.rgb = lerp(col.rgb, float3(1, 1, 1), (1 - smoothstep(0.0, 0.02, shine)) * 0.6 * col.a);
                }
                else if (s == 6)
                {   // 스포이트: 위 고무 꼭지(_P = 누름) + 유리관
                    float bulb = sdCircle((p - float2(0, 0.55)) * float2(1.0 + 0.35 * _P, 1.0 - 0.25 * _P), 0.30);
                    float tube = sdBox(p - float2(0, -0.10), float2(0.13, 0.48), 0.10);
                    float tip = sdBox(p - float2(0, -0.66), float2(0.05, 0.16), 0.04);
                    col = over(col, ink(tube, float3(0.88, 0.96, 1.0), 0.06));
                    float water = sdBox(p - float2(0, -0.30), float2(0.08, 0.26), 0.06);
                    col.rgb = lerp(col.rgb, float3(0.30, 0.68, 1.0), (1 - smoothstep(0.0, 0.02, water)) * 0.8 * col.a);
                    col = over(col, ink(tip, float3(0.88, 0.96, 1.0), 0.05));
                    col = over(col, ink(bulb, _Color.rgb, 0.07));
                    float hl = sdCircle(p - float2(-0.10, 0.66), 0.07);
                    col.rgb = lerp(col.rgb, float3(1, 1, 1), (1 - smoothstep(0.0, 0.02, hl)) * 0.8);
                }
                else if (s == 7)
                {   // 무지개: 위로 볼록한 띠 7색, _P = 왼쪽부터 그려진 비율
                    float r = length(p - float2(0, -0.85));
                    float band = (r - 0.55) / 0.42;   // 0..1 안쪽→바깥
                    float reveal = step(p.x, -1 + 2.0 * saturate(_P));
                    if (band > 0 && band < 1 && p.y > -0.85)
                    {
                        float k = floor(band * 7.0);
                        float3 rc = k < 1 ? float3(0.62, 0.45, 0.95) : k < 2 ? float3(0.36, 0.55, 1.0) : k < 3 ? float3(0.35, 0.85, 0.95) : k < 4 ? float3(0.45, 0.88, 0.45) : k < 5 ? float3(1.0, 0.92, 0.30) : k < 6 ? float3(1.0, 0.65, 0.16) : float3(1.0, 0.37, 0.43);
                        col = float4(lerp(rc,1,.55*smoothstep(.91,1,band)), .98 * reveal);
                    }
                }
                else if (s == 9)
                {   // 비눗막의 얇은 무지개 테두리와 두 개의 반사광
                    float r = length(p);
                    float aa = max(.01, fwidth(r));
                    float3 film = .72 + .28*cos(3*p.y+2*p.x+_P+float3(0,2.1,4.2));
                    float rim = smoothstep(.50,.88,r);
                    float3 tint = lerp(film,1,smoothstep(.77,.87,r));
                    float shine = 1-smoothstep(.07,.13,length(p-float2(-.18,.66)));
                    shine += (1-smoothstep(.045,.10,abs(r-.66)))*(1-smoothstep(.16,.34,length(p-float2(-.5,.43))));
                    col = float4(lerp(tint,1,saturate(shine)),saturate(.19+.75*rim+shine)*(1-smoothstep(.9-aa,.9+aa,r)));
                }
                else if (s == 10)
                {   // 수증기는 위로 갈수록 가늘어지고 양옆으로 굽는다.
                    float x = p.x - .36*sin(p.y*4.5-_P);
                    float a = 1-smoothstep(.10,.53,abs(x)+.15*p.y);
                    float fade = 1-smoothstep(.44,.96,abs(p.y));
                    col = float4(lerp(float3(.44,.83,.95),1,a),saturate(a+.12)*fade);
                }
                else if (s == 11)
                {
                    p.x = abs(p.x);
                    col = lotusPetal(p, float2(0.68,0.49), 0.51);
                    col = over(col, lotusPetal(p, float2(0,0.78), 0.56));
                    col = over(col, lotusPetal(p, float2(0.89,-0.06), 0.38));
                    col = over(col, lotusPetal(p, float2(0,0.07), 0.18));
                }
                else
                {   // 반짝이: 4갈래 빛
                    float2 q = abs(p);
                    float d = min(q.x * 6 + q.y, q.y * 6 + q.x) - 0.9;
                    float glow = smoothstep(0.9, 0.0, length(p)) * 0.5;
                    col = float4(_Color.rgb, saturate((1 - smoothstep(-0.05, 0.05, d)) + glow));
                }
                return float4(col.rgb, col.a * _Alpha);
            }
            ENDCG
        }
    }
}
