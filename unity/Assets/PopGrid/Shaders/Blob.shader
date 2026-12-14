// 물 "밀도장" 한 점. 물 전용 카메라가 이 덩어리들을 더해서(가산 혼합) 렌더 텍스처에 쌓는다.
// 덩어리끼리 가까우면 값이 합쳐져 하나의 물로 이어지고, 멀어지면 끊어진다 (메타볼).
// R = 밀도 (중심 _W, 가장자리 0으로 부드럽게)
Shader "PopGrid/Blob"
{
    Properties { _Face ("Face", Float) = 0  _W ("Weight", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _W, _Face;
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.p = v.texcoord.xy * 2 - 1; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float r2 = dot(i.p, i.p);
                if (r2 >= 1) return 0;
                float k = 1 - r2;
                // 밀도로 가중한 물방울 내부 좌표와 표정. 파편에는 표정이 없다.
                return k*k*k*_W * float4(1, .5 + i.p*.5, _Face);
            }
            ENDCG
        }
    }
}
