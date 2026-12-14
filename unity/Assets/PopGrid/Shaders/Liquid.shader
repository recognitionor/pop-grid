// 밀도장으로 합쳐지는 젤리 물방울. GB에 저장한 좌표로 크기에 무관한 표정과 반사광을 그린다.
Shader "PopGrid/Liquid"
{
    Properties
    {
        _MainTex ("Field", 2D) = "black" {}
        _Threshold ("Threshold", Float) = 0.45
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
            sampler2D _MainTex;
            float _Threshold;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float spot(float2 p, float2 radii, float aa) {
                return 1-smoothstep(1-aa/radii.x,1+aa/radii.x,length(p/radii));
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float4 field = tex2D(_MainTex,i.uv);
                float f = max(.0001,field.r);
                float2 p = (field.gb/f-.5)*4.14;
                float face = field.a/f;
                float aa = max(.012, fwidth(p.x)*.65);
                float fade = max(.001, fwidth(f)*.65);
                float a = smoothstep(_Threshold-fade,_Threshold+fade,f);
                if(a<.001) return 0;
                float2 q = float2(abs(p.x),p.y);
                float3 col = lerp(float3(.02,.49,.98),float3(.26,.94,1),saturate(.43+p.y*.7-p.x*.15));
                col += float3(.25,.46,.19)*smoothstep(.47,.85,-p.y)*smoothstep(.44,.56,f);
                col = lerp(col,float3(.01,.29,.72),1-smoothstep(.46,.54,f));
                col += .24*spot(p-float2(-.27,.50),float2(.51,.30),aa);
                float2 h = p-float2(-.43,.56);
                col = lerp(col,1,spot(float2(h.x+h.y,h.y-h.x)*.707,float2(.22,.105),aa));
                col = lerp(col,1,spot(p-float2(-.11,.74),float2(.075,.075),aa));
                col = lerp(col,float3(.7,1,1),spot(p-float2(.54,-.51),float2(.082,.085),aa));
                if (face>.12) {
                    float3 ink = float3(.025,.14,.34);
                    float2 eye = q-float2(.32,.025);
                    col = lerp(col,float3(1,.53,.65),spot(q-float2(.48,-.17),float2(.135,.076),aa)*.91);
                    float blink = 1-smoothstep(.033-aa,.033+aa,abs(eye.y+.7*abs(eye.x)-.042));
                    blink *= 1-smoothstep(.11-aa,.11+aa,abs(eye.x));
                    bool happy = face>.85;
                    bool tiny = face<.49;
                    col = lerp(col,ink,happy ? blink : spot(eye,tiny ? float2(.094,.098) : float2(.087,.133),aa));
                    if (!happy && !tiny) col = lerp(col,1,spot(eye-float2(-.019,.052),float2(.031,.032),aa));
                    float2 m = q+float2(0,.145);
                    float smile = (1-smoothstep(.03-aa,.03+aa,abs(m.y+.046-3.6*m.x*m.x)))*(1-smoothstep(.126-aa,.126+aa,m.x));
                    float mouth = happy ? spot(m,float2(.17,.17),aa)*(1-smoothstep(.02-aa,.02+aa,m.y)) : smile;
                    col = lerp(col,ink,mouth);
                    if(happy) col = lerp(col,float3(1,.46,.47),mouth*spot(m+float2(0,.18),float2(.14,.099),aa));
                }
                return float4(col,a);
            }
            ENDCG
        }
    }
}
