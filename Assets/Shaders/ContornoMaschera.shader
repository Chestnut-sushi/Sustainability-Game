// First half of the selection outline: marks in the stencil buffer the pixels covered by the object
// (both sides, nothing drawn). SustainabilityGame/Contorno then draws the pushed-out mesh only outside
// those pixels, so the line follows the silhouette of any mesh, open sheets included (shopping bag,
// crisp packet), not only of closed ones. Queue Geometry+4: after the object, before the outline.
Shader "SustainabilityGame/ContornoMaschera"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+4" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ContornoMaschera"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1          // same surface as the object: never lose the depth test against it
            ColorMask 0
            Stencil
            {
                Ref 128
                WriteMask 128
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
