// 배경: 비 오는 밤 유리창. 흐린 도시 불빛(보케) + 아래로 흐르는 빗줄기 + 잔물방울.
Shader "PopGrid/Glass"
{
    Properties { _T ("Time", Float) = 0 _Aspect ("Aspect", Float) = 0.5625 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _T, _Aspect;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 p = float2(uv.x * _Aspect, uv.y);
                // 밤하늘 → 아래쪽 도시 빛
                float3 c = lerp(float3(0.10, 0.13, 0.20), float3(0.05, 0.06, 0.10), uv.y);
                c += float3(0.18, 0.10, 0.05) * smoothstep(0.55, 0.0, uv.y) * 0.6;
                // 보케 (흐린 불빛 동그라미)
                for (int k = 0; k < 3; k++)
                {
                    float s = 7.0 + k * 5.0;
                    float2 g = p * s + float2(k * 3.1, k * 1.7);
                    float2 id = floor(g), f = frac(g) - 0.5;
                    float h = hash(id + k * 13.0);
                    float2 o = float2(hash(id + 3.3), hash(id + 7.7)) - 0.5;
                    float r = 0.18 + 0.22 * h;
                    float b = smoothstep(r, r * 0.55, length(f - o * 0.5)) * step(0.55, h) * smoothstep(0.85, 0.2, uv.y);
                    float3 tint = lerp(float3(1.0, 0.62, 0.30), float3(0.45, 0.70, 1.0), hash(id + 1.9));
                    c += tint * b * (0.10 - k * 0.02) * (0.85 + 0.15 * sin(_T * 0.7 + h * 20.0));
                }
                // 빗줄기: 세로로 흐르는 가는 물길
                float colX = floor(p.x * 34.0);
                float hx = hash(float2(colX, 2.0));
                float sp = 0.06 + 0.10 * hx;
                float y = frac(uv.y + _T * sp + hx * 7.0);
                float trail = step(0.86, hx) * smoothstep(0.0, 0.5, y) * smoothstep(1.0, 0.6, y);
                float xin = 1 - smoothstep(0.0, 0.18, abs(frac(p.x * 34.0) - 0.5));
                c += float3(0.55, 0.70, 0.90) * trail * xin * 0.10;
                // 잔물방울 (정지한 작은 점)
                float2 g2 = p * 60.0; float2 id2 = floor(g2);
                float h2 = hash(id2 + 5.0);
                float dot2 = smoothstep(0.22, 0.12, length(frac(g2) - 0.5 - (float2(hash(id2), hash(id2 + 1)) - 0.5) * 0.4)) * step(0.88, h2);
                c += float3(0.6, 0.75, 0.95) * dot2 * 0.10;
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
