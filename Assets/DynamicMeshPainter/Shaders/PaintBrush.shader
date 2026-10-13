// Jeevsan — Dynamic Mesh Painter
// PaintBrush.shader
// URP-compatible blit shader that composites a single brush stamp onto a RenderTexture canvas.
// Supports both procedural circle brushes and texture-based brush stamps.
// Used internally by RuntimeMeshPainter — do not assign to scene materials directly.

Shader "Jeevsan/PaintBrush"
{
    Properties
    {
        _MainTex     ("Current Canvas",     2D)                   = "white" {}
        _BrushTex    ("Brush Shape",        2D)                   = "white" {}
        _BrushColor  ("Brush Color",        Color)                = (1, 0, 0, 1)
        _BrushPos    ("Brush UV Position",  Vector)               = (0.5, 0.5, 0, 0)
        _BrushSize   ("Brush Size",         Range(0.001, 0.5))    = 0.05
        _BrushHard   ("Brush Hardness",     Range(0.0, 1.0))      = 0.8
        _BrushOpa    ("Brush Opacity",      Range(0.0, 1.0))      = 1.0
        _AspectRatio ("Texture Aspect W/H", Float)                = 1.0
        _UseBrushTex ("Use Brush Texture",  Float)                = 0
        _BrushRotation("Brush Rotation",    Float)                = 0
        _IsDecal     ("Is Decal",           Float)                = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        // Blit-style pass: always write, no depth test, no culling
        ZTest  Always
        ZWrite Off
        Cull   Off
        Blend  Off

        Pass
        {
            Name "JeevsanPaintBrushPass"

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma target   3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_BrushTex);
            SAMPLER(sampler_BrushTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _BrushColor;
                float4 _BrushPos;
                float  _BrushSize;
                float  _BrushHard;
                float  _BrushOpa;
                float  _AspectRatio;
                float  _UseBrushTex;
                float  _BrushRotation;
                float  _IsDecal;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 1. Sample existing canvas pixel.
                half4 canvas = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);

                // 2. Aspect-ratio corrected UV distance from brush centre.
                //    Without this, the brush would be elliptical on non-square textures.
                float2 diff = IN.uv - _BrushPos.xy;
                diff.x *= _AspectRatio;
                float dist = length(diff) / _BrushSize;   // 0 = centre, 1 = edge

                // Apply rotation for texture sampling
                float rads = radians(_BrushRotation);
                float s, c;
                sincos(rads, s, c);
                float2x2 rotMatrix = float2x2(c, s, -s, c);
                float2 rotDiff = mul(rotMatrix, diff);

                // 3. Soft circular falloff driven by hardness.
                float alpha = 1.0;
                if (_IsDecal < 0.5)
                {
                    alpha = 1.0 - smoothstep(_BrushHard, 1.0, dist);
                }
                alpha = saturate(alpha) * _BrushOpa * _BrushColor.a;

                half3 paintColor = _BrushColor.rgb;

                // 4. Optional: multiply by brush texture mask for custom shapes.
                if (_UseBrushTex > 0.5)
                {
                    float2 brushUV = (rotDiff / _BrushSize) * 0.5 + 0.5;
                    bool outside = brushUV.x < 0.0 || brushUV.x > 1.0 || brushUV.y < 0.0 || brushUV.y > 1.0;
                    
                    // Clamp to avoid sampling outside the brush texture
                    brushUV = saturate(brushUV);
                    half4 texSample = SAMPLE_TEXTURE2D(_BrushTex, sampler_BrushTex, brushUV);
                    
                    half mask = texSample.a;
                    // Robust fallback for grayscale/RGB brush textures without an alpha channel
                    if (mask <= 0.001 && max(texSample.r, max(texSample.g, texSample.b)) > 0.01)
                    {
                        mask = max(texSample.r, max(texSample.g, texSample.b));
                    }
                    half brushMask = outside ? 0.0 : mask;
                    alpha *= brushMask;
                    
                    if (_IsDecal > 0.5)
                    {
                        paintColor = texSample.rgb;
                    }
                }

                // 5. Alpha-blend brush colour over the existing canvas.
                half3 blended = lerp(canvas.rgb, paintColor, alpha);
                return half4(blended, canvas.a);
            }
            ENDHLSL
        }
    }

    // Fallback for platforms where URP is not available.
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
