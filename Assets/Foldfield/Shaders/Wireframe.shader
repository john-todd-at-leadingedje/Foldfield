Shader "Foldfield/Wireframe"
{
    Properties
    {
        _Width ("Width (meters)", Float) = 0.003
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Width;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 otherOS : TEXCOORD0;
                float side : TEXCOORD1;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS;
                float3 direction = input.otherOS - position;
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 toCamera = cameraOS - position;
                float3 side = cross(direction, toCamera);

                if (dot(side, side) < 1e-8)
                    side = cross(direction, float3(0.0, 1.0, 0.0));
                if (dot(side, side) < 1e-8)
                    side = float3(1.0, 0.0, 0.0);

                side = normalize(side);
                position += side * input.side * _Width;
                output.positionCS = TransformObjectToHClip(position);
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return input.color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
