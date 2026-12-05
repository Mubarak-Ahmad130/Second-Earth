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
                // Modulate only the low solar halo to suggest rising hot air.
                float ribbon = sin(direction.y * 110.0 + sin(direction.x * 32.0 + _Time.y * 1.8) * 2.2 - _Time.y * 2.5);
                half shimmer = 1.0h + 0.075h * ribbon * (1.0h - smoothstep(0.21h, 0.36h, direction.y));
                sky += half3(0.58h, 0.14h, 0.025h) * sun * shimmer;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
