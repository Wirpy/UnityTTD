// The sprites already carry their own shading, so the models are drawn as they are,
// leaving out see-through pixels. It is in Resources so that builds include it.
Shader "UnityTTD/Cutout"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Fade ("See-through", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            // Set for single renderers, to see through them.
            half _Fade;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Fade > 0.5)
                {
                    // Keeps one screen pixel in four. The position here is in screen pixels.
                    float2 spot = floor(i.pos.xy);
                    clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
                }
                fixed4 colour = tex2D(_MainTex, i.uv);
                clip(colour.a - 0.5);
                return colour;
            }
            ENDCG
        }
    }
}
