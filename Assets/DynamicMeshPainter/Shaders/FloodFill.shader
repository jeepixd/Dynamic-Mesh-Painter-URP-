Shader "Jeevsan/FloodFill"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "black" {}
        _CanvasTex ("Canvas Texture", 2D) = "white" {}
        _MaskTex ("Mask Texture", 2D) = "black" {}
        
        _TargetColor ("Target Color", Color) = (1,1,1,1)
        _FillColor ("Fill Color", Color) = (1,1,1,1)
        _Tolerance ("Tolerance", Float) = 0.01
        _SeedUV ("Seed UV", Vector) = (0,0,0,0)
    }

    SubShader
    {
        ZTest Always ZWrite Off Cull Off Blend Off

        // Pass 0: Init Seed Mask
        Pass
        {
            Name "InitSeed"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            
            Varyings vert(Attributes IN) {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }
            
            float4 _SeedUV;
            
            TEXTURE2D(_CanvasTex);
            SAMPLER(sampler_CanvasTex);
            float4 _CanvasTex_TexelSize;
            float4 _TargetColor;
            float _Tolerance;
            
            float4 frag(Varyings IN) : SV_Target {
                // To be robust, we start the seed exactly at the pixel that contains _SeedUV.
                float2 pixelUV = IN.uv;
                
                // We check if this UV is the closest texel center to _SeedUV
                // Since IN.uv is the center of the current texel
                float2 diff = IN.uv - _SeedUV.xy;
                // Convert to pixels
                diff *= _CanvasTex_TexelSize.zw;
                
                // If the distance is less than 1 pixel, this is the seed pixel.
                // Or simply, we can draw a tiny circle as seed (e.g., radius 1 pixel)
                if (length(diff) <= 1.0) {
                    float4 canvasColor = SAMPLE_TEXTURE2D(_CanvasTex, sampler_CanvasTex, IN.uv);
                    if (distance(canvasColor.rgb, _TargetColor.rgb) <= _Tolerance) {
                        return float4(1, 1, 1, 1);
                    }
                }
                
                return float4(0, 0, 0, 0);
            }
            ENDHLSL
        }

        // Pass 1: Ping Pong Mask
        Pass
        {
            Name "PingPongMask"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            
            TEXTURE2D(_MainTex); // Mask In
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            
            TEXTURE2D(_CanvasTex);
            SAMPLER(sampler_CanvasTex);
            
            float4 _TargetColor;
            float _Tolerance;
            
            Varyings vert(Attributes IN) {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }
            
            float4 frag(Varyings IN) : SV_Target {
                float mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).r;
                if (mask > 0.5) return float4(1,1,1,1); // Already filled
                
                float4 canvasColor = SAMPLE_TEXTURE2D(_CanvasTex, sampler_CanvasTex, IN.uv);
                if (distance(canvasColor.rgb, _TargetColor.rgb) > _Tolerance) {
                    return float4(0,0,0,0); // Not target color, barrier
                }
                
                // Check neighbors in mask (4-connected)
                float2 up = IN.uv + float2(0, _MainTex_TexelSize.y);
                float2 down = IN.uv - float2(0, _MainTex_TexelSize.y);
                float2 left = IN.uv - float2(_MainTex_TexelSize.x, 0);
                float2 right = IN.uv + float2(_MainTex_TexelSize.x, 0);
                
                float mUp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, up).r;
                float mDown = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, down).r;
                float mLeft = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, left).r;
                float mRight = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, right).r;
                
                if (mUp > 0.5 || mDown > 0.5 || mLeft > 0.5 || mRight > 0.5) {
                    return float4(1,1,1,1);
                }
                
                return float4(0,0,0,0);
            }
            ENDHLSL
        }

        // Pass 2: Apply Mask To Canvas
        Pass
        {
            Name "ApplyMask"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            
            TEXTURE2D(_MainTex); // Canvas In
            SAMPLER(sampler_MainTex);
            
            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);
            
            float4 _FillColor;
            
            Varyings vert(Attributes IN) {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }
            
            float4 frag(Varyings IN) : SV_Target {
                float4 canvas = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, IN.uv).r;
                
                if (mask > 0.5) {
                    return float4(_FillColor.rgb, canvas.a);
                }
                return canvas;
            }
            ENDHLSL
        }
    }
}
