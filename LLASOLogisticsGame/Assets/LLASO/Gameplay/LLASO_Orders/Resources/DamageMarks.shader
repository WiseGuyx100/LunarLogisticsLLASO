// Cracks and scorch marks over a model's own surface (see DamageMarks.cs). Works in URP and in the built-in pipeline.
Shader "LLASO/DamageMarks"
{
    Properties
    {
        _MainTex ("Marks", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+10" "IgnoreProjector" = "True" }
        Pass
        {
            Offset -1, -1
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4x4 _ToBox;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 box : TEXCOORD0; float3 normal : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.box = mul(_ToBox, float4(v.vertex.xyz, 1.0)).xyz;
                o.normal = mul((float3x3)_ToBox, v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = abs(i.normal);
                float2 uv = n.y >= n.x && n.y >= n.z ? i.box.xz : (n.x >= n.z ? i.box.zy : i.box.xy);
                fixed4 c = tex2D(_MainTex, uv + _MainTex_ST.zw);
                clip(c.a - 0.3);       // low, so thin cracks stay visible from a distance
                return fixed4(c.rgb, 1.0);
            }
            ENDCG
        }
    }
}
