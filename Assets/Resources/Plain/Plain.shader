// The ground and the plain shapes: one colour, or a picture times a colour, lit by the scene's
// sun. It is in Resources so that builds include it. The game has no materials of its own in a
// scene, so it cannot count on a build keeping Unity's default one.
Shader "UnityTTD/Plain"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Fade ("See-through", Float) = 0
        _Grid ("Only the edges", Float) = 0
        _Tiles ("Tiles across the picture", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        CGPROGRAM
        #pragma surface surf Lambert addshadow

        sampler2D _MainTex;
        fixed4 _Color;
        // Set for single renderers, to see through them.
        half _Fade;
        // Set for the ground in the underground view: only the edges of each tile are left.
        half _Grid;
        // Set for a picture that is a sheet of many tiles.
        float _Tiles;

        struct Input
        {
            float2 uv_MainTex;
            float4 screenPos;
        };

        void surf(Input i, inout SurfaceOutput o)
        {
            if (_Grid > 0.5)
            {
                float2 spot = frac(i.uv_MainTex * _Tiles);
                float2 edge = min(spot, 1 - spot);
                clip(0.025 - min(edge.x, edge.y));
            }
            if (_Fade > 0.5)
            {
                // Keeps one screen pixel in four, which needs no sorting as glass would.
                float2 spot = floor(i.screenPos.xy / max(i.screenPos.w, 0.0001) * _ScreenParams.xy);
                clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
            }
            o.Albedo = tex2D(_MainTex, i.uv_MainTex).rgb * _Color.rgb;
        }
        ENDCG
    }
}
