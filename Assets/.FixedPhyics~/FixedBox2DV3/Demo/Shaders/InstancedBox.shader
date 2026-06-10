Shader "FixedBox2DV3/InstancedBox"
{
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        ZWrite On
        ZTest LEqual
        Cull Off
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   4.5

            #include "UnityCG.cginc"

            struct InstanceData
            {
                float4 posAndSize;
                float4 color;
            };

            StructuredBuffer<InstanceData> _InstanceBuffer;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : TEXCOORD1;
            };

            v2f vert(appdata v, uint id : SV_InstanceID)
            {
                InstanceData d = _InstanceBuffer[id];
                float sz  = d.posAndSize.w;
                float ang = d.posAndSize.z;
                float c   = cos(ang);
                float s   = sin(ang);

                float2 local   = v.vertex.xy * sz;
                float2 rotated = float2(local.x * c - local.y * s,
                                        local.x * s + local.y * c);

                float3 worldPos = float3(rotated + d.posAndSize.xy, 0.0);

                v2f o;
                o.pos   = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                o.uv    = v.uv * 2.0 - 1.0;
                o.color = d.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float mx   = max(abs(i.uv.x), abs(i.uv.y));
                float edge = smoothstep(0.80, 0.95, mx);
                float3 col = lerp(i.color.rgb, i.color.rgb * 0.25, edge);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
