Shader "PopGrid/LeavesMap"
{
    Properties {
        _MainTex ("Districts", 2D) = "black" {}
        _Towns ("Anchors and stars", 2D) = "black" {}
    }
    SubShader
    {
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Towns;
            float4 _View, _Pins, _MainTex_TexelSize;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float2(v.texcoord.x, 1 - v.texcoord.y);
                return o;
            }
            float town(float2 uv) { return floor(tex2D(_MainTex, uv).r * 255 + .5); }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = _View.xy + i.uv * _View.zw;
                float2 pixel = _MainTex_TexelSize.xy;
                float2 d = pixel * max(1.0, 4.6 / pow(_Pins.z, .72));
                float id = town(uv);
                float up = town(uv - float2(0, d.y));
                float down = town(uv + float2(0, d.y));
                float left = town(uv - float2(d.x, 0));
                float right = town(uv + float2(d.x, 0));
                float shade = town(uv - d * float2(1, 4));
                float low = town(uv - d * float2(.5, 2));
                if (id < .5)
                {
                    // 물에 비친 연잎, 도톰한 옆면, 가장자리의 얇은 물빛
                    if (low > 0 || up > 0) return float4(.035,.38,.32,.94);
                    if (left + right + down > 0) return float4(.80,1,.93,.78);
                    return float4(.01,.25,.31, .33 * step(.5, shade));
                }

                float3 info = tex2D(_Towns, float2((id + .5) / 256, .5)).rgb;
                float2 p = (uv - info.xy) / pixel;
                float seed = frac(id * .618034);
                float3 fresh = lerp(float3(.21,.72,.53),float3(.56,.83,.34),seed);
                fresh = lerp(fresh, float3(.88,.95,.24), info.z);
                if (id == _Pins.x) fresh = float3(1,.76,.12);
                if (id == _Pins.y && id != _Pins.x) fresh = float3(1,.54,.40);

                // 왼쪽 위에서 비추는 빛과 방사형 잎맥, 잎 위에 맺힌 이슬
                float lift = saturate(.54 - .007 * (p.y + .5 * p.x));
                float3 c = fresh * (.83 + .22 * lift) + float3(.13,.10,.025) * lift;
                float radius = length(p);
                float vein = abs(sin(atan2(p.y, p.x + .001) * 4 + seed * 6 + radius * .006));
                c += float3(.13,.12,.05) * (1 - smoothstep(.04,.22,vein)) * (1 - smoothstep(10,65,radius));
                c += float3(.12,.13,.04) * (1 - smoothstep(0,21,radius));
                float2 drop = p + float2(11 + 13 * seed, 12);
                float dew = 1 - smoothstep(4, 6, length(drop));
                c = lerp(c, float3(.3,.78,.68), dew * .72);
                c += .65 * (1 - smoothstep(1,3,length(drop + 1.5)));

                // 밝은 윗단과 짙은 아랫단이 맞닿아 작은 화면에서도 경계를 구분한다.
                if (left != id || up != id) c = lerp(c, float3(1,1,.74), .57);
                if (right != id || down != id) c = lerp(c,float3(.025,.34,.28), .71);
                return float4(c,1);
            }
            ENDCG
        }
    }
}
