
Shader "Custom/GalaxySky"
{
    Properties
    {
        [Header(Textures)]
        _UniverseTex ("Universe Texture", 2D) = "black" {}
        _GalaxyTex ("Galaxy Texture", 2D) = "black" {}

        [Header(UV Configuration)]
        _UniverseRotation ("Universe Rotation", Float) = 0.11108737

        [Toggle] _UseTriplanar ("Use Triplanar Projection", Float) = 1
        _ProjectionScale ("Projection Scale", Float) = 1.5
        _BlendSharpness ("Blend Sharpness", Range(1, 8)) = 3

        [Header(Color Configuration)]
        _ConstantColor ("Constant Color", Color) = (0, 0.137255, 0.286275, 1)
        _VertexColorInfluence ("Vertex Color Influence", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 3)) = 1

        [Header(Render Configuration)]
        [Enum(UnityEngine.Rendering.CullMode)]
        _Cull ("Cull Mode", Float) = 0

        [Toggle]
        _ZWrite ("ZWrite", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry-100"
        }

        Cull [_Cull]
        ZWrite [_ZWrite]
        ZTest LEqual
        Lighting Off

        Pass
        {
            CGPROGRAM

            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            sampler2D _UniverseTex;
            sampler2D _GalaxyTex;

            float4 _UniverseTex_ST;
            float4 _GalaxyTex_ST;

            float _UniverseRotation;
            float _UseTriplanar;
            float _ProjectionScale;
            float _BlendSharpness;

            float4 _ConstantColor;
            float _VertexColorInfluence;
            float _Brightness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 universeUV : TEXCOORD0;
                float2 galaxyUV : TEXCOORD1;
                float3 localPosition : TEXCOORD2;
                float4 color : COLOR;
            };

            // Rotacion de las coordenadas UV.
            float2 RotateUV(float2 uv, float angle)
            {
                uv -= 0.5;

                float s = sin(angle);
                float c = cos(angle);

                uv = float2(
                    uv.x * c - uv.y * s,
                    uv.x * s + uv.y * c
                );

                return uv + 0.5;
            }

            v2f vert(appdata v)
            {
                v2f o;

                o.vertex = UnityObjectToClipPos(v.vertex);

                // Coordenadas UV de las estrellas.
                o.universeUV = TRANSFORM_TEX(
                    v.uv,
                    _UniverseTex
                );

                o.universeUV = RotateUV(
                    o.universeUV,
                    _UniverseRotation
                );

                o.galaxyUV = TRANSFORM_TEX(v.uv, _GalaxyTex);
                o.localPosition = v.vertex.xyz;

                // Colores originales de los vertices.
                o.color = v.color;

                return o;
            }

            float3 SampleTriplanar(sampler2D tex, float3 direction, float4 st)
            {
                float3 weights = pow(abs(direction), _BlendSharpness);
                weights /= max(weights.x + weights.y + weights.z, 0.0001);
                float3 p = direction * _ProjectionScale;
                float2 uvX = p.zy * st.xy + st.zw + 0.5;
                float2 uvY = p.xz * st.xy + st.zw + 0.5;
                float2 uvZ = p.xy * st.xy + st.zw + 0.5;
                return tex2D(tex, uvX).rgb * weights.x
                     + tex2D(tex, uvY).rgb * weights.y
                     + tex2D(tex, uvZ).rgb * weights.z;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Muestreo de las texturas.
                float3 universe =
                    tex2D(_UniverseTex, i.universeUV).rgb;

                float3 galaxy =
                    tex2D(_GalaxyTex, i.galaxyUV).rgb;

                if (_UseTriplanar > 0.5)
                {
                    float3 direction = normalize(i.localPosition);
                    // Galaxy tiling is already included in the projection scale.
                    galaxy = SampleTriplanar(_GalaxyTex, direction,
                        float4(1, 1, _GalaxyTex_ST.zw));
                    // Also remove the original UV discontinuity from the stars.
                    universe = SampleTriplanar(_UniverseTex, direction,
                        float4(_UniverseTex_ST.xy * 5, _UniverseTex_ST.zw));
                }

                // Influencia de los colores de vertices.
                float3 vertexColor = lerp(
                    float3(1, 1, 1),
                    i.color.rgb,
                    _VertexColorInfluence
                );

                // Primera operacion del material original.
                float3 result =
                    universe * vertexColor + _ConstantColor.rgb;

                // Segunda operacion del material original.
                result += galaxy;

                // Brillo final.
                result *= _Brightness;

                return float4(result, 1);
            }

            ENDCG
        }
    }

    FallBack Off
}
