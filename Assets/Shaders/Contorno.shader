// Solid outline around the object a hand is pointing at.
// The mesh is pushed out along the smoothed normals (UV3, baked on import) by a constant number of pixels,
// so the line has the same thickness near and far (or away from the mesh centre, _Modo 0: see below).
// Both sides are drawn, but only where the object is not:
// SustainabilityGame/ContornoMaschera has marked its pixels in the stencil just before (bit 128). This works
// for open sheets too (a plain inverted hull would only outline the closed parts, like a bag's handles).
Shader "SustainabilityGame/Contorno"
{
    Properties
    {
        _Colore ("Colore", Color) = (0.25, 1.0, 0.2, 1)
        _Pixel ("Spessore (pixel)", Float) = 5
        [HideInInspector] _CentroOS ("Centro della mesh (object space, set per renderer)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Modo ("0 radiale, 1 normali (set per renderer)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Contorno"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref 128
                ReadMask 128
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Colore;
                float _Pixel;
                float4 _CentroOS;
                float _Modo;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv3 : TEXCOORD3;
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
                float3 n = dot(IN.uv3.xyz, IN.uv3.xyz) > 0.01 ? IN.uv3.xyz : IN.normalOS;
                float3 nWS = normalize(TransformObjectToWorldNormal(n));
                float3 pWS = TransformObjectToWorld(IN.positionOS.xyz);
                // a few centimetres towards the eye: litter lies on the ground and the edges that touch
                // it would otherwise sink into the ground and lose their line
                float3 versoOcchio = GetCameraPositionWS() - pWS;
                pWS += versoOcchio * min(0.04 / max(length(versoOcchio), 1e-3), 0.5);
                float4 pCS = TransformWorldToHClip(pWS);
                float2 nCS = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy;
                float l = length(nCS);
                float2 dirNormale = l > 1e-5 ? nCS / l : float2(0, 0);
                // On a flat sheet seen from above (a bag on the ground) the normals point at the eye and
                // push nothing sideways: there the line is pushed away from the object's centre on screen.
                float3 centroWS = TransformObjectToWorld(_CentroOS.xyz);
                float4 cCS = TransformWorldToHClip(centroWS);
                float2 radiale = pCS.xy / pCS.w - cCS.xy / cCS.w;
                radiale = dot(radiale, radiale) > 1e-10 ? normalize(radiale) : dirNormale;
                // two copies are drawn (ContornoInteragibile): one pushed along the normals, good on
                // closed and concave shapes (a bottle, a handle, the flaps of a peel), one pushed away from
                // the centre, good on sheets seen from above; together they ring any shape
                float2 dir = _Modo > 0.5 ? dirNormale : radiale;
                if (dot(dir, dir) > 1e-10)
                    pCS.xy += normalize(dir) * (_Pixel * 2.0 / _ScreenParams.xy) * pCS.w;
                OUT.positionCS = pCS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                return _Colore;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
