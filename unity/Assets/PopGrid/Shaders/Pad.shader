// 한 칸의 입체 받침, 장애물, 미리보기, 힌트, 대전 소유권.
Shader "PopGrid/Pad"
{
    Properties
    {
        _Radius ("Shadow Radius", Float) = 0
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
            float _Radius, _Ice, _Wall, _Target, _Hint, _Preview, _Seed, _T; float4 _OwnTint;
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.p = v.vertex.xy * 2.0; return o; }
            float box(float2 p) {
                float2 q = abs(p) - float2(.53,.50);
                return length(max(q,0)) + min(max(q.x,q.y),0) - .36;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.p - float2(0,.045);
                float d = box(p);
                float aa = max(fwidth(p.x),.005);
                float top = .5 + p.y * .55;
                float3 face = lerp(float3(.72,.93,.69),float3(.97,1,.84),top);
                float3 foot = float3(.32,.72,.53);
                float3 lip = float3(1,1,.95);
                if (_OwnTint.a > .1) {
                    face = lerp(_OwnTint.rgb,1,top*.28);
                    foot = _OwnTint.rgb*.7;
                }
                if (_Wall > .5) {
                    float2 q = (p+float2(.17,.07))*float2(.8,1);
                    float r = length(q)+.023*sin(q.x*8+q.y*4+_Seed);
                    face = lerp(float3(.72,.38,.19),float3(.98,.73,.41),top);
                    face *= 1-.17*smoothstep(.68,.98,sin(r*23));
                    face = lerp(face,float3(.61,.32,.18),smoothstep(-.13,-.08,d));
                    lip = float3(.93,.62,.32);
                    foot = float3(.42,.21,.15);
                }
                if (_Ice > .5) {
                    face = lerp(float3(.14,.69,1),float3(.74,.96,1),top);
                    float glint = p.x-.58*p.y;
                    face += .27*(step(.25,glint)*step(glint,.46)+step(.54,glint)*step(glint,.61));
                    face = lerp(face,float3(.22,.55,.96),smoothstep(-.19,-.09,d)*.84);
                    foot = float3(.22,.45,.88);
                }
                if (_Target>.5) {
                    face = lerp(float3(1,.69,.18),float3(1,.95,.52),top);
                    foot = float3(.95,.41,.04);
                }
                if (_Hint>.5 || _Preview>.5) {
                    float3 signal = _Preview>1.5 ? float3(1,.29,.11) :
                        _Preview>.5 ? float3(.03,.76,.99) : float3(.98,.45,.02);
                    face = lerp(face,signal,.26);
                    float w = _Preview>.5 ? .125 : .14+.038*sin(_T*6);
                    face = lerp(face,signal,smoothstep(-w-aa,-w+aa,d));
                    foot = signal*.82;
                }
                face = lerp(face, lip, smoothstep(-.058-aa,-.058+aa,d)*(.44+.53*top));
                // 앉은 그림자와 빈 칸의 작은 홈
                float r = length((p+float2(0,.11))*float2(1,1.26));
                face *= 1-.23*(1-smoothstep(_Radius*.55,_Radius+.08,r))*step(.01,_Radius);
                if (_Radius<.01 && _Wall<.5 && _Ice<.5)
                    face *= 1-.12*(1-smoothstep(.055,.1,length(p)));
                float baseD = box(p+float2(0,.098));
                float3 col = lerp(foot,face,1-smoothstep(-aa,aa,d));
                return float4(col,1-smoothstep(-aa,aa,min(d,baseD)));
            }
            ENDCG
        }
    }
}
