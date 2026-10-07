// Jeevsan — Dynamic Mesh Painter (URP)
// PaintBrush3D.shader
// UV-space mesh rasterization shader for True 3D Decal Projection and Spherical 3D Brushes.
// Unrolls 3D mesh triangles directly into UV canvas clip space while computing true
// world-space distance and OBB decal projection, eliminating UV seams and texture bleeding.

Shader "Jeevsan/PaintBrush3D"
{
    Properties
    {
        _BrushColor         ("Brush Color", Color)                   = (1, 0, 0, 1)
        _BrushWorldPos      ("Brush World Position", Vector)         = (0, 0, 0, 0)
        _BrushWorldNormal   ("Brush World Normal", Vector)           = (0, 1, 0, 0)
        _BrushRadius        ("Brush Radius (World)", Float)          = 0.1
        _BrushHardness      ("Brush Hardness", Range(0.0, 1.0))      = 0.8
        _BrushOpacity       ("Brush Opacity", Range(0.0, 1.0))       = 1.0
        _NormalAngleCutoff  ("Normal Angle Cutoff", Range(-1.0, 1.0)) = 0.0

        // Decal Stamp Properties
        _DecalTex           ("Decal Texture", 2D)                    = "white" {}
    }

    SubShader
    {
        // Hardware alpha blending directly onto the canvas RenderTexture
        Blend  SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest  Always
        Cull   Off

        // -------------------------------------------------------------
        // Pass 0: Spherical 3D Brush Pass
        // Evaluates 3D Euclidean distance in world space with smoothstep hardness falloff.
        // -------------------------------------------------------------
        Pass
        {
            Name "SphericalBrush3D"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment fragSphere
            #pragma target   3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float4x4 _UVProjMatrix;
                float4x4 _WorldToDecalMatrix;
                float4   _BrushWorldPos;
                float4   _BrushWorldNormal;
                half4    _BrushColor;
                float    _BrushRadius;
                float    _BrushHardness;
                float    _BrushOpacity;
                float    _NormalAngleCutoff;
                float4   _DecalTex_ST;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                // Unroll mesh vertices into UV clip space using orthographic projection matrix
                OUT.positionCS = mul(_UVProjMatrix, float4(IN.uv.x, IN.uv.y, 0.0, 1.0));
                // Transform object-space position to world-space for accurate 3D distance calculation
                OUT.positionWS = mul(unity_ObjectToWorld, float4(IN.positionOS.xyz, 1.0)).xyz;
                // Transform object-space normal to world-space normal for surface angle falloff
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = IN.uv;
                return OUT;
            }

            half4 fragSphere(Varyings IN) : SV_Target
            {
                // 1. Calculate 3D Euclidean distance in world space
                float3 diff = IN.positionWS - _BrushWorldPos.xyz;
                float dist = length(diff);
                float radius = max(_BrushRadius, 0.00001);

                // Early clip if fragment is outside the spherical brush boundary
                if (dist > radius)
                {
                    discard;
                }

                // 2. Normal angle cutoff (prevent bleed onto backfacing surfaces / walls)
                float3 worldNormal = normalize(IN.normalWS);
                float3 brushNormal = normalize(_BrushWorldNormal.xyz);
                float normalDot = dot(worldNormal, brushNormal);

                if (length(_BrushWorldNormal.xyz) > 0.01)
                {
                    if (normalDot < _NormalAngleCutoff)
                    {
                        discard;
                    }
                }

                // 3. Normalized distance [0 = center, 1 = boundary]
                float normDist = dist / radius;

                // 4. Hardness falloff: smoothstep between _BrushHardness and 1.0
                float hard = clamp(_BrushHardness, 0.0, 0.999);
                float alpha = 1.0 - smoothstep(hard, 1.0, normDist);

                // 5. Normal angle smooth falloff near cutoff threshold
                if (length(_BrushWorldNormal.xyz) > 0.01 && _NormalAngleCutoff > -0.99)
                {
                    float normalFade = smoothstep(_NormalAngleCutoff, min(1.0, _NormalAngleCutoff + 0.15), normalDot);
                    alpha *= normalFade;
                }

                alpha = saturate(alpha * _BrushOpacity * _BrushColor.a);
                if (alpha <= 0.0001)
                {
                    discard;
                }

                return half4(_BrushColor.rgb, alpha);
            }
            ENDHLSL
        }

        // -------------------------------------------------------------
        // Pass 1: Decal Stamp Pass
        // Projects an Oriented Bounding Box (OBB) volume onto mesh geometry using
        // the inverse world-to-decal matrix, sampling a decal texture with normal angle falloff.
        // -------------------------------------------------------------
        Pass
        {
            Name "DecalStamp3D"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment fragDecal
            #pragma target   3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            TEXTURE2D(_DecalTex);
            SAMPLER(sampler_DecalTex);

            CBUFFER_START(UnityPerMaterial)
                float4x4 _UVProjMatrix;
                float4x4 _WorldToDecalMatrix;
                float4   _BrushWorldPos;
                float4   _BrushWorldNormal;
                half4    _BrushColor;
                float    _BrushRadius;
                float    _BrushHardness;
                float    _BrushOpacity;
                float    _NormalAngleCutoff;
                float4   _DecalTex_ST;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = mul(_UVProjMatrix, float4(IN.uv.x, IN.uv.y, 0.0, 1.0));
                OUT.positionWS = mul(unity_ObjectToWorld, float4(IN.positionOS.xyz, 1.0)).xyz;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = IN.uv;
                return OUT;
            }

            half4 fragDecal(Varyings IN) : SV_Target
            {
                // 1. Transform world position to local decal space [-0.5, 0.5]^3
                float4 decalPosH = mul(_WorldToDecalMatrix, float4(IN.positionWS, 1.0));
                float3 decalPos = decalPosH.xyz / (decalPosH.w != 0.0 ? decalPosH.w : 1.0);

                // 2. OBB Bounds clipping: discard fragments outside [-0.5, 0.5] along any local axis
                if (abs(decalPos.x) > 0.5 || abs(decalPos.y) > 0.5 || abs(decalPos.z) > 0.5)
                {
                    discard;
                }

                // 3. Normal angle cutoff (prevent back-projection through walls and cliff stretching)
                float3 worldNormal = normalize(IN.normalWS);
                float3 brushNormal = normalize(_BrushWorldNormal.xyz);
                float normalDot = dot(worldNormal, brushNormal);

                if (length(_BrushWorldNormal.xyz) > 0.01)
                {
                    if (normalDot < _NormalAngleCutoff)
                    {
                        discard;
                    }
                }

                // 4. Convert decal local XY coordinates [-0.5, 0.5] to UV coordinates [0, 1]
                float2 decalUV = saturate(decalPos.xy + 0.5);

                // 5. Sample decal texture
                half4 decalSample = SAMPLE_TEXTURE2D(_DecalTex, sampler_DecalTex, decalUV);

                // 6. Normal angle smooth falloff near cutoff
                float normalFade = 1.0;
                if (length(_BrushWorldNormal.xyz) > 0.01 && _NormalAngleCutoff > -0.99)
                {
                    normalFade = smoothstep(_NormalAngleCutoff, min(1.0, _NormalAngleCutoff + 0.15), normalDot);
                }

                // 7. Depth fade along projection Z axis near boundaries [-0.5, 0.5]
                float depthFade = 1.0 - smoothstep(0.4, 0.5, abs(decalPos.z));

                // 8. Combine color and opacity
                half4 outColor = decalSample * _BrushColor;
                float finalAlpha = saturate(outColor.a * _BrushOpacity * normalFade * depthFade);

                if (finalAlpha <= 0.0001)
                {
                    discard;
                }

                return half4(outColor.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
