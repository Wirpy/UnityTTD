// Smoke, sparks and explosions: a sprite turned to face whatever camera draws it, so that a
// vehicle's own view sees it head on too. Brought a little towards that camera, so that the
// ground does not cut an explosion in half. It is in Resources so that builds include it.
Shader "UnityTTD/Billboard"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        // Batching would lose the place of each sprite, which the shader turns it about.
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "DisableBatching" = "True" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 middle = UnityObjectToViewPos(float3(0, 0, 0));
                o.pos = mul(UNITY_MATRIX_P, float4(middle + float3(v.vertex.xy, 0.35), 1));
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 colour = tex2D(_MainTex, i.uv);
                clip(colour.a - 0.5);
                return colour;
            }
            ENDCG
        }
    }
}
