// 배경: 햇살 드는 정원 (밝은 캐주얼 톤). 위는 따뜻한 햇빛, 아래는 민트빛 풀밭, 부드러운 빛 동그라미.
Shader "PopGrid/Sunny"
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
                float2 uv = i.uv; float2 p = float2(uv.x * _Aspect, uv.y);
                float3 c = lerp(float3(0.62, 0.88, 0.70), float3(1.00, 0.93, 0.72), smoothstep(0.05, 0.95, uv.y));
                // 햇빛 (오른쪽 위)
                float sun = smoothstep(0.75, 0.0, length(p - float2(_Aspect * 0.85, 1.02)));
                c += float3(1.0, 0.95, 0.75) * sun * 0.35;
                // 빛 동그라미 (천천히 흔들림)
                for (int k = 0; k < 2; k++)
                {
                    float s = 5.0 + k * 4.0;
                    float2 g = p * s + float2(k * 2.3, _T * 0.03 * (k + 1));
                    float2 id = floor(g), f = frac(g) - 0.5;
                    float h = hash(id + k * 7.0);
                    float2 o = float2(hash(id + 3.1), hash(id + 5.7)) - 0.5;
                    float r = 0.16 + 0.18 * h;
                    float b = smoothstep(r, r * 0.6, length(f - o * 0.45)) * step(0.62, h);
                    c = lerp(c, float3(1.0, 1.0, 0.92), b * (0.22 - k * 0.07));
                }
                // 아래쪽 풀잎 실루엣 (부드럽게)
                float grass = smoothstep(0.0, 0.012, 0.10 + 0.035 * sin(p.x * 38.0) * sin(p.x * 11.0 + 1.3) - uv.y);
                c = lerp(c, float3(0.42, 0.72, 0.40), grass * 0.8);
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
