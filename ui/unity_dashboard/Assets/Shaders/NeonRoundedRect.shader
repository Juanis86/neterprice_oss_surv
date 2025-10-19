Shader "UI/NeonRoundedRect"
{
    Properties
    {
        _Color("Color", Color) = (0.2, 0.8, 1, 1)
        _FillAlpha("Fill Alpha", Range(0,1)) = 0.12
        _Thickness("Border Thickness", Range(0.0, 0.2)) = 0.03
        _Radius("Corner Radius", Range(0.0, 0.5)) = 0.15
        _Glow("Glow", Range(0.0, 2.0)) = 0.8
        _Dash("Dash Density", Range(0.0, 20.0)) = 0.0
        _DashSpeed("Dash Speed", Range(-10.0, 10.0)) = 2.0
        [HideInInspector] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "NeonUI"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _FillAlpha;
            float _Thickness;
            float _Radius;
            float _Glow;
            float _Dash;
            float _DashSpeed;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.uv = IN.texcoord; // 0..1 across the rect
                OUT.color = IN.color;
                return OUT;
            }

            // Signed distance to rounded rect centered at (0.5,0.5) with size 1x1 in UV space
            float sdRoundedBox(float2 uv, float2 b, float r)
            {
                // uv in [0,1], remap to centered coords
                float2 p = uv - 0.5;
                float2 q = abs(p) - (b - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.uv;

                // base rounded rect: b is half-size in UV (0.5,0.5) => full rect
                float2 b = float2(0.5, 0.5);
                float radius = saturate(_Radius) * 0.5; // in UV

                // Distance: negative inside, positive outside
                float d = sdRoundedBox(uv, b, radius);

                // Border mask around zero distance using thickness in UV
                float t = max(_Thickness, 1e-4);
                float border = 1.0 - smoothstep(t, t + fwidth(d)*1.5, abs(d));

                // Optional dash effect along a simple diagonal param
                if (_Dash > 0.001)
                {
                    float dashPhase = frac(uv.x * _Dash + uv.y * _Dash + _Time.y * _DashSpeed);
                    float dashMask = step(0.4, dashPhase);
                    border *= dashMask;
                }

                // Glow: falloff from border outward
                float glow = exp(-abs(d) * 40.0) * _Glow; // tweak falloff
                glow = saturate(glow);

                // Fill inside
                float inside = smoothstep(0.0, fwidth(d)*2.0, -d);

                fixed4 col = _Color;
                fixed4 fill = fixed4(col.rgb, _FillAlpha) * inside;

                // Border composite
                fixed4 borderCol = fixed4(col.rgb, 1.0) * border;
                fixed4 glowCol = fixed4(col.rgb, 0.5) * glow;

                fixed4 outCol = fill + glowCol + borderCol;
                outCol.a = saturate(outCol.a);
                return outCol;
            }
            ENDCG
        }
    }
}

