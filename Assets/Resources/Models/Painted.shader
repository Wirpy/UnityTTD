// The 3D models, lit by the scene's sun. Each face repeats one small texture out of a sheet of
// them: texcoord is the place on the texture, 1 for each repeat, and texcoord1 the texture's
// cell on the sheet. It is in Resources so that builds include it.
Shader "UnityTTD/Painted"
{
    Properties
    {
        _MainTex ("Textures", 2D) = "white" {}
        _Averages ("Average colour of each texture", 2D) = "white" {}
        _Cells ("Textures along a side", Float) = 32
        _Size ("Pixels along a texture", Float) = 32
        _Fill ("Light on shaded sides", Range(0, 1)) = 0.12
        _Fade ("See-through", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        // Leaves are seen from behind through the gaps between others.
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0

        sampler2D _MainTex, _Averages;
        // Set by the game, for all materials.
        fixed4 _CompanyColour;
        // The trim: what faces the sky.
        fixed4 _CompanyColour2;
        float _Cells, _Size;
        half _Fill;
        // Set for single renderers, to see through them.
        half _Fade;

        struct Input
        {
            float2 place;
            float2 cell;
            float4 screenPos;
            float3 worldNormal;
            float3 worldPos;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.place = v.texcoord.xy;
            o.cell = v.texcoord1.xy;
        }

        // Texture pixels with an alpha of about 0.75 are livery: they take the company's colour
        // and keep how light or dark they are painted.
        fixed4 Livery(fixed4 colour, fixed4 company)
        {
            if (colour.a < 0.6 || colour.a > 0.9 || company.a < 0.5) return colour;
            fixed light = dot(colour.rgb, fixed3(0.3, 0.59, 0.11));
            return fixed4(saturate(company.rgb * (light / 0.36)), 1);
        }

        void surf(Input i, inout SurfaceOutput o)
        {
            if (_Fade > 0.5)
            {
                // Keeps one screen pixel in four, which needs no sorting as glass would.
                float2 spot = floor(i.screenPos.xy / max(i.screenPos.w, 0.0001) * _ScreenParams.xy);
                clip(fmod(spot.x, 2) + fmod(spot.y, 2) < 0.5 ? 1 : -1);
            }
            float2 cell = floor(i.cell + 0.5);
            // The middle of a pixel, so that neighbours on the sheet never show at the edges.
            float2 pixel = floor(frac(i.place) * _Size) + 0.5;
            fixed4 company = i.worldNormal.y > 0.75 && _CompanyColour2.a > 0.5 ? _CompanyColour2 : _CompanyColour;
            fixed4 near = Livery(tex2D(_MainTex, (cell + pixel / _Size) / _Cells), company);
            fixed4 far = Livery(tex2D(_Averages, (cell + 0.5) / _Cells), company);

            // Far away many texture pixels share one on the screen and would shimmer.
            float2 step = fwidth(i.place) * _Size;
            fixed4 colour = lerp(near, far, saturate((max(step.x, step.y) - 1) / 3));
            clip(colour.a - 0.5);
            o.Albedo = colour.rgb;
            o.Emission = o.Albedo * _Fill;

            // Texture pixels with an alpha of about 0.94 are flames and lamps: they flicker, each
            // place in its own time.
            if (colour.a > 0.92 && colour.a < 0.97)
            {
                float spot = floor(i.worldPos.x * 3) * 1.7 + floor(i.worldPos.z * 3) * 2.3;
                float flicker = sin(_Time.y * 9 + spot) * sin(_Time.y * 5.3 + spot * 1.9);
                o.Emission = o.Albedo * (0.55 + 0.45 * flicker);
            }
        }
        ENDCG
    }
}
