// Jeevsan — Dynamic Mesh Painter
// PaintBrush.shader
// URP-compatible blit shader that composites a single brush stamp onto a RenderTexture canvas.
// Used internally by RuntimeMeshPainter — do not assign to scene materials directly.

Shader "Jeevsan/PaintBrush"
{
    Properties
    {
        _MainTex     ("Current Canvas",     2D)                   = "white" {}
        _BrushColor  ("Brush Color",        Color)                = (1, 0, 0, 1)
        _BrushPos    ("Brush UV Position",  Vector)               = (0.5, 0.5, 0, 0)
        _BrushSize   ("Brush Size",         Range(0.001, 0.5))    = 0.05
        _BrushHard   ("Brush Hardness",     Range(0.0, 1.0))      = 0.8
        _BrushOpa    ("Brush Opacity",      Range(0.0, 1.0))      = 1.0
        _AspectRatio ("Texture Aspect W/H", Float)                = 1.0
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

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _BrushColor;
                float4 _BrushPos;
                float  _BrushSize;
                float  _BrushHard;
                float  _BrushOpa;
                float  _AspectRatio;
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

                // 3. Soft circular falloff driven by hardness.
                //    _BrushHard = 1.0 -> hard pixel-perfect edge
                //    _BrushHard = 0.0 -> fully feathered gradient falloff
                float alpha = 1.0 - smoothstep(_BrushHard, 1.0, dist);
                alpha = saturate(alpha) * _BrushOpa * _BrushColor.a;

                // 4. Alpha-blend brush colour over the existing canvas.
                half3 blended = lerp(canvas.rgb, _BrushColor.rgb, alpha);
                return half4(blended, canvas.a);
            }
            ENDHLSL
        }
    }

    // Fallback for platforms where URP is not available.
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
