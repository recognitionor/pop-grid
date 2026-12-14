// 햇빛이 비치는 연못과 보드 받침. _Tray는 화면 UV의 중심, 한 변 픽셀 수, 화면 높이.
Shader "PopGrid/Sunny"
{
    Properties {
        _MainTex ("Pond", 2D) = "white" {}
        _T ("Time", Float) = 0
        _Aspect ("Aspect", Float) = 0.5625
        _Tray ("Tray", Vector) = (0.5,0.54,436,1170)
        _Motion ("Motion", Float) = 1
    }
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
            sampler2D _MainTex;
            float _T, _Aspect, _Motion;
            float4 _Tray;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float box(float2 p) {
                float2 q = abs(p) - .428;
                return length(max(q,0)) + min(max(q.x,q.y),0) - .072;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 p = (uv - _Tray.xy) * float2(_Aspect,1) * _Tray.w / _Tray.z;
                float t = _T * _Motion;
                // 세로 모드에서는 모서리의 수련을 보존하고, 가로에서는 물가 쪽을 조금 더 보여 준다.
                uv.y = (uv.y - .68) * min(1, .69/_Aspect) + .68;
                uv += .0018 * _Motion * float2(sin(uv.y*34+t),sin(uv.x*26+t*1.3)) * smoothstep(.5,.2,abs(uv.y-.5));
                float3 c = tex2D(_MainTex,uv).rgb;
                float2 g = (i.uv * float2(_Aspect,1)) * 9;
                float seed = frac(sin(dot(floor(g),float2(23.7,63.1)))*431.7);
                float2 f = abs(frac(g) - .3 - .4 * float2(seed,frac(seed*7)));
                float spark = 1-smoothstep(.07,.095,min(f.x+f.y*3,f.y+f.x*3));
                c += spark * pow(saturate(sin(seed*62+t*2)),8) * .85;
                float aa = 1.0 / _Tray.z;
                float d = box(p);
                c *= 1-.38*(1-smoothstep(.0,.033,box(p+float2(0,.026))));
                c = lerp(c,float3(.025,.29,.34),1-smoothstep(.018-aa,.018+aa,box(p+float2(0,.012))));
                c = lerp(c,lerp(float3(.12,.67,.63),float3(.77,1,.84),p.y+.5),1-smoothstep(.014-aa,.014+aa,d));
                c = lerp(c,lerp(float3(.035,.48,.46),float3(.02,.33,.39),p.y+.5),1-smoothstep(.004-aa,.004+aa,d));
                return float4(c,1);
            }
            ENDCG
        }
    }
}
