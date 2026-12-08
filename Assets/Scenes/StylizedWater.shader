Shader "Map/Stylized Water"
{
    Properties
    {
        _DeepColor ("Deep Water", Color) = (0.04, 0.43, 0.62, 1)
        _ShallowColor ("Shallow Water", Color) = (0.16, 0.72, 0.72, 1)
        _FoamColor ("Shore Foam", Color) = (0.80, 0.98, 0.95, 1)
        _ShoreWidth ("Shore Width", Range(0.05, 2)) = 0.55
        _WaveSpeed ("Wave Speed", Range(0, 2)) = 0.65
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float _ShoreWidth;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 position = input.positionWS.xz;
                float time = _Time.y * _WaveSpeed;
                float rippleA = dot(position, float2(1.25, 0.52)) - time;
                float rippleB = dot(position, float2(-0.75, 1.45)) + time * 0.72;
                float crossRipple = sin(dot(position, float2(0.31, 0.77)) + time * 0.43);
                float ripple = sin(rippleA + 0.6 * crossRipple) * 0.6 + sin(rippleB) * 0.4;

                float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float sceneDepth = IsPerspectiveProjection()
                    ? LinearEyeDepth(rawDepth, _ZBufferParams)
                    : LinearDepthToEyeDepth(rawDepth);
                float waterDepth = -TransformWorldToView(input.positionWS).z;
                float depthGap = max(sceneDepth - waterDepth, 0.0);
                float shoreDistance = depthGap / _ShoreWidth;
                float shallows = 1.0 - smoothstep(0.0, 4.0, shoreDistance);

                half3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallows);
                color *= 1.0 + 0.13 * ripple;

                float3 normal = normalize(float3(
                    0.12 * cos(rippleA) - 0.06 * cos(rippleB),
                    1.0,
                    0.06 * cos(rippleA) + 0.13 * cos(rippleB)));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight();
                float3 halfway = SafeNormalize(sun.direction + view);
                half glint = pow(saturate(dot(normal, halfway)), 52.0);
                half fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);
                color += 0.3 * glint * sun.color;
                color = lerp(color, half3(0.62, 0.83, 0.93), 0.22 * fresnel);

                float crest = sin(rippleA + 0.85 * sin(rippleB * 0.72));
                float crestWidth = max(fwidth(crest), 0.035);
                float streak = smoothstep(0.88 - crestWidth, 0.88 + crestWidth, crest);
                streak *= smoothstep(0.18, 0.78, crossRipple + 0.35 * sin(rippleB * 0.5));
                streak *= 1.0 - smoothstep(0.2, 1.0, crestWidth);
                color = lerp(color, _FoamColor.rgb, 0.24 * streak);

                float foamEdge = shoreDistance + 0.18 * ripple;
                float foamWidth = max(fwidth(foamEdge), 0.04);
                float foam = 1.0 - smoothstep(0.48 - foamWidth, 0.48 + foamWidth, foamEdge);
                color = lerp(color, _FoamColor.rgb, foam * (0.68 + 0.18 * ripple));

                return half4(MixFog(color, input.fog), lerp(1.0, 0.84, shallows * (1.0 - foam)));
            }
            ENDHLSL
        }
    }
}
