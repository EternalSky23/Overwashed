// Darkness with a round light around each player (by tonyxax, made world-space for the power cut).
// Drawn on a SpriteRenderer (the dark veil over the workshop): the sprite's colour is the darkness, and the
// spotlights cut soft-edged round holes in it. Spotlights are in world units: (x, y, radius, 0); radius 0 = off.
Shader "Overwashed/BlackoutMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Spotlight1 ("First spotlight (world x, y, radius)", Vector) = (0, 0, 0, 0)
        _Spotlight2 ("Second spotlight (world x, y, radius)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Spotlight1;
            float4 _Spotlight2;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 world : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }

            float Reveal(float2 world, float4 spot)
            {
                float radius = max(spot.z, 0.0001);
                return step(0.0001, spot.z) * (1.0 - smoothstep(radius * 0.82, radius, length(world - spot.xy)));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float visibility = max(Reveal(i.world, _Spotlight1), Reveal(i.world, _Spotlight2));
                return fixed4(i.color.rgb, i.color.a * (1.0 - visibility));
            }
            ENDCG
        }
    }
}
