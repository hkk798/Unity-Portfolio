Shader "UI/AugmentCardLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _sheen ("sheen", 2D) = "white" {}
        _halo ("halo", 2D) = "white" {}
        _optics ("Procedural optics 3x2", 2D) = "black" {}
        _flare ("flare", 2D) = "white" {}
        _spark ("spark", 2D) = "white" {}
        _ramp ("ramp", 2D) = "white" {}
        _gradient ("Tier color", 2D) = "white" {}
        _slice2 ("Fine halo noise", 2D) = "white" {}
        _flames ("flames", 2D) = "white" {}
        _vertical ("vertical", 2D) = "white" {}
        _ring ("ring", 2D) = "white" {}
        _diagonal ("diagonal", 2D) = "white" {}
        _mask ("mask", 2D) = "white" {}
        _slice ("slice", 2D) = "white" {}
        _wind ("wind", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        // Premultiplied layer. A zero destination attenuation gives additive passes.
        Blend One OneMinusSrcAlpha
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _sheen, _halo, _optics, _flare, _spark, _ramp, _gradient, _slice2, _flames, _vertical, _ring, _diagonal, _mask, _slice, _wind;
            float4 _optics_TexelSize;
            float _Tier;
            struct app { float4 pos:POSITION; float4 color:COLOR; float4 uv:TEXCOORD0; float4 info:TEXCOORD1; };
            struct v2f { float4 pos:SV_POSITION; float4 color:COLOR; float4 uv:TEXCOORD0; float4 info:TEXCOORD1; };
            v2f vert(app v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.pos);
                o.color=v.color;
                o.info=v.info;
                o.uv=v.uv;
                return o;
            }

            float2 rotate(float2 p, float a)
            {
                float s,c;
                sincos(a,s,c);
                return float2(p.x*c-p.y*s,p.x*s+p.y*c);
            }
            float3 gradient(float2 scroll)
            {
                float2 mirrored=1.-abs(frac(scroll*.5)*2.-1.);
                float4 g=tex2D(_gradient,mirrored);
                if (_Tier<.5) return float3(.78,.90,1.)*(.43+.65*g.a);
                return g.rgb;
            }
            float soft(float x,float k) { return exp2(-x*x*k); }

            // Tile coordinates start at the lower left. Keep bilinear filtering
            // within each image, including when the shader samples a UV of 1.
            float3 optics(float2 tile,float2 uv)
            {
                float2 inset=.5*_optics_TexelSize.xy;
                float2 size=float2(1./3.,.5);
                return tex2D(_optics,tile*size+inset+saturate(uv)*(size-2.*inset)).rgb;
            }

            float3 spectral(float2 uv)
            {
                return optics(float2(1,0),frac(uv));
            }

            float4 frag(v2f i):SV_Target
            {
                int phase=(int)(i.info.x+.5)/32;
                int kind=(int)(i.info.x+.5)-phase*32;
                float t=i.info.y, age=i.info.w;
                float2 uv=i.uv.xy, p=uv-.5;
                float4 c=i.color;
                float absorb=1.-i.info.z;
                // Layer codes match Tools/bake_augment.py.
                UNITY_BRANCH if (kind<2)
                {
                    c*=tex2D(_spark,uv);
                    if (kind==1) c.rgb*=lerp(1.,tex2D(_ramp,float2(t,.5)).rgb,.72);
                    c.a*=.86;
                }
                else if (kind<=6)
                {
                    c*=tex2D(_sheen,uv);
                    if(kind==2) c.a*=phase==2?.50:.69;
                    if(kind==3)
                    {
                        float m=tex2D(_vertical,uv).b;
                        c.a*=smoothstep(-.35,0.,t-m)*(1.-smoothstep(0.,.35,t-m));
                        c.rgb*=gradient(i.uv.zw);
                    }
                    if(kind==4)
                    {
                        float m=tex2D(_ring,uv).a;
                        float w=tex2D(_wind,frac(i.uv.zw)).a;
                        c.a*=saturate(1.4-abs(m-t)*3.)*(.44+w);
                    }
                    if(kind==5) c.a*=tex2D(_mask,uv).a*.30;
                    if(kind==6)
                    {
                        float2 sweep=uv+float2(1,-1)*(.34-.68*t);
                        float distanceToSweep=sweep.x-sweep.y;
                        c.a*=tex2D(_diagonal,saturate(sweep)).r * (.65*soft(distanceToSweep,28.) + .7*soft(distanceToSweep,550.));
                        if (_Tier>1.5) c.rgb*=spectral(uv+float2(0,t*.45));
                    }
                }
                else if (kind<=8)
                {
                    float2 q=rotate(p,1.833+age*(kind==7?.175:.349));
                    float f=kind==7 ? tex2D(_slice,frac(q+.5+age*float2(.25,0))).r
                                    : tex2D(_slice2,frac(q*3.+.5+age*float2(.3,0))).r;
                    float edge=tex2D(_halo,uv).a;
                    float pool=soft(length(p-float2(0,.126)),360.);
                    c.a*=edge*(.22+f*.64) + pool*.25;
                    if (_Tier>1.5) c.rgb*=lerp(1.,gradient(uv+age*.24),.55);
                }
                else if (kind<=11)
                {
                    c.a*=tex2D(_flare,uv).a;
                    float erosion=optics(float2(0,1),uv).r;
                    float n=kind==11 ? erosion : lerp(tex2D(_flames,uv).a,erosion,.23);
                    if(kind!=9)
                    {
                        float front=t-lerp(n,uv.y,phase==3?.34:.15);
                        c.a*=smoothstep(-.32,.015,front)*(1.-smoothstep(.04,.43,front));
                        c.rgb+=.24*soft(front-.05,950.);
                    }
                    c.rgb*=gradient(i.uv.zw);
                    c.a*=phase==0?.55:.72;
                    if(phase==0) c.a*=1.-.35*smoothstep(.45,.82,t);
                }
                else if(kind<=13)
                {
                    c.a*=optics(float2(2,1),uv).r;
                    if (kind==12)
                    {
                        // Broad shaft plus narrow, independently travelling filaments.
                        float2 flow=frac(float2(uv.x,uv.y*2.-age*.82));
                        float w=optics(float2(1,1),flow).r;
                        float thin=optics(float2(1,1),frac(flow*float2(1.7,1.)-age*float2(.04,.52))).r;
                        float core=soft(p.x,740.);
                        c.a*=saturate(.24+.47*w+.28*thin*thin+.18*core);
                        if (_Tier>1.5)
                            c.rgb*=spectral(float2(uv.x*1.18+.1*w,uv.y*2.-age*.67));
                        c.rgb=lerp(c.rgb,1.,.32*core);
                    }
                    else
                    {
                        c.rgb*=gradient(i.uv.zw);
                        c.a*=.58;
                    }
                }
                else if(kind==14)
                {
                    float2 q=rotate(p,age*.28);
                    c.a*=optics(float2(0,0),q+.5).r*.84;
                    c.rgb*=lerp(1.,spectral(uv+age*.21),.42);
                }
                else
                {
                    float2 q=p*float2(.97,1.08);
                    float3 lens=optics(float2(2,0),q+.5);
                    float3 ghost=optics(float2(2,0),.5-q*(1.3+.26*t));
                    c.rgb*=lens+.24*ghost;
                    c.a*=smoothstep(0.,.09,t)*.92;
                }
                return float4(c.rgb*c.a,c.a*absorb);
            }
            ENDCG
        }
    }
}
