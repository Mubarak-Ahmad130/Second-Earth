// Paints a warm horizon under a navy zenith using the world-space viewing direction.
Shader "Second Earth/Mars Dusk"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half dusk = pow(saturate(direction.y + 0.04h), 0.65h);
                half3 sky = lerp(half3(0.77h, 0.24h, 0.15h), half3(0.025h, 0.035h, 0.09h), dusk);
                half sun = pow(saturate(dot(direction, normalize(float3(-0.29, 0.23, 0.96)))), 22.0h);
                sky += half3(0.58h, 0.14h, 0.025h) * sun;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
