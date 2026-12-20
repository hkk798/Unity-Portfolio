Shader "Sprout/BossWarning"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct vertex { float4 pos : POSITION; fixed4 color : COLOR; };
            struct outputData { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            outputData vert(vertex v)
            {
                outputData o;
                o.pos=UnityObjectToClipPos(v.pos);
                o.color=v.color;
                return o;
            }
            fixed4 frag(outputData i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
