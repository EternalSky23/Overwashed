Shader "Overwashed/BlackoutMask"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Spotlight1 ("First spotlight", Vector) = (0, 0, 0, 0)
        _Spotlight2 ("Second spotlight", Vector) = (0, 0, 0, 0)
        _ScreenAspect ("Screen aspect", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Spotlight1;
            float4 _Spotlight2;
            float _ScreenAspect;

            float Reveal(float2 uv, float4 spot)
            {
                // Measure both axes in screen heights so the opening stays circular when the window is resized.
                float2 offset = (uv - spot.xy) * float2(_ScreenAspect, 1.0);
                float radius = max(spot.z, 0.0001);
                return step(0.0001, spot.z) * (1.0 - smoothstep(radius * 0.82, radius, length(offset)));
            }

            fixed4 frag(v2f_img input) : SV_Target
            {
                float visibility = max(Reveal(input.uv, _Spotlight1), Reveal(input.uv, _Spotlight2));
                return fixed4(0.0, 0.0, 0.0, 1.0 - visibility);
            }
            ENDCG
        }
    }
}
