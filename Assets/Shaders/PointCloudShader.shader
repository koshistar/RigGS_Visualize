Shader "RigGS/PointCloud"
{
    Properties
    {
        _PointSize ("Point Size", Float) = 0.02
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        LOD 100
        Cull Off
        ZWrite On
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            float _PointSize;
            int _ColorOffset;
            StructuredBuffer<float4> _ColorBuffer;

            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0, uint instanceID : SV_InstanceID)
            {
                v2f o;
                // UNITY_MATRIX_M is set per-instance by Graphics.DrawMeshInstanced
                float4 worldPos = mul(UNITY_MATRIX_M, vertex);
                o.pos = UnityWorldToClipPos(worldPos);
                o.uv = uv;
                o.color = _ColorBuffer[_ColorOffset + instanceID];
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Circular point rendering
                float d = length(i.uv - 0.5) * 2.0;
                if (d > 1.0) discard;
                fixed4 col = i.color;
                col.a *= 1.0 - smoothstep(0.7, 1.0, d);
                return col;
            }
            ENDCG
        }
    }
}
