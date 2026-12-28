// The ground and the plain shapes: one colour, or a picture times a colour, lit by the scene's
// sun. It is in Resources so that builds include it. The game has no materials of its own in a
// scene, so it cannot count on a build keeping Unity's default one.
Shader "UnityTTD/Plain"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        CGPROGRAM
        #pragma surface surf Lambert addshadow

        sampler2D _MainTex;
        fixed4 _Color;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input i, inout SurfaceOutput o)
        {
            o.Albedo = tex2D(_MainTex, i.uv_MainTex).rgb * _Color.rgb;
        }
        ENDCG
    }
}
