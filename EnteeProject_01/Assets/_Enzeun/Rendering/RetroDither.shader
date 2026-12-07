// 레트로(PS1 풍) 화면 효과: 가상 저해상도 픽셀화 + 색 단계 줄이기 + 4x4 Bayer 디더링.
// URP Full Screen Pass Renderer Feature 에서 쓴다.
// 픽셀 크기는 "렌더 픽셀 몇 개를 한 칸으로 묶을지"(정수)로 정한다. 정수여야 칸이 고르게 나뉘어 줄무늬가 생기지 않는다.
// 1080p 에서 3 이면 360줄 화면.
Shader "Enzeun/RetroDither"
{
    Properties
    {
        _PixelSize ("픽셀 크기 (렌더 픽셀 수, 정수)", Range(1, 8)) = 3
        _ColorSteps ("색 단계 (채널당)", Range(2, 64)) = 20
        _DitherStrength ("디더링 세기", Range(0, 2)) = 0.7
        _Saturation ("채도", Range(0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "RetroDither"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelSize;
            float _ColorSteps;
            float _DitherStrength;
            float _Saturation;

            // 어둠 경고(DarkWarningView)가 Shader.SetGlobal 로 넣는 전역 값. Properties 에 없으므로 기본 0 = 효과 없음.
            // 곱하기(Volume Vignette)는 검은 화면에서 보이지 않아서, 가장자리 빨강을 "더한다".
            float _EnteeWarnAmount;
            float4 _EnteeWarnColor;

            // 4x4 Bayer 행렬 (0~15)
            static const float BAYER4[16] =
            {
                 0,  8,  2, 10,
                12,  4, 14,  6,
                 3, 11,  1,  9,
                15,  7, 13,  5
            };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // 렌더 픽셀을 정수 크기 칸으로 묶어 픽셀화: 한 칸의 가운데 색을 칸 전체에 씁니다.
                float size = max(1.0, round(_PixelSize));
                float2 block = floor(input.positionCS.xy / size);
                float2 uv = (block * size + size * 0.5) / _ScreenParams.xy;

                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);

                // 채도를 살짝 낮춰 바랜 느낌
                half luma = dot(color.rgb, half3(0.299, 0.587, 0.114));
                half3 rgb = lerp(luma.xxx, color.rgb, _Saturation);

                // 어둠 경고: 세기가 오를수록 빨강이 화면 바깥에서 안쪽으로 들어온다. 픽셀화된 uv 를 써서 칸 단위로 번진다.
                // r = 0(가운데) ~ 1(모서리). 세기 0 이면 시작 반경이 1 이라 어디에도 더해지지 않는다.
                if (_EnteeWarnAmount > 0.0)
                {
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                    float r = length(centered) / length(float2(aspect, 1.0) * 0.5);
                    float start = lerp(1.0, 0.2, _EnteeWarnAmount);
                    float mask = smoothstep(start, start + 0.45, r);
                    rgb += _EnteeWarnColor.rgb * mask * _EnteeWarnAmount;
                }

                // 가상 픽셀 한 칸에 디더 한 칸
                uint2 pixel = (uint2)block;
                float threshold = BAYER4[(pixel.x % 4) + (pixel.y % 4) * 4] / 16.0 - 0.5;

                rgb += threshold * _DitherStrength / _ColorSteps;
                rgb = floor(rgb * _ColorSteps + 0.5) / _ColorSteps;

                return half4(saturate(rgb), color.a);
            }
            ENDHLSL
        }
    }
}
