// Visual de quadrinhos: traço de nanquim nas quinas e silhuetas, sombras em degraus e retícula nas partes escuras.
// Roda antes dos transparentes, então fogo, fumaça e avisos no chão ficam limpos por cima.
Shader "Fenda/Quadrinho"
{
    Properties
    {
        _Tinta ("Cor do traço", Color) = (0.015, 0.01, 0.03, 1)
        _Traco ("Grossura", Range(0.5, 3)) = 1.35
        _Degraus ("Força dos degraus", Range(0, 1)) = 0.6
        _Reticula ("Força da retícula", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Quadrinho"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _Tinta;
            float _Traco, _Degraus, _Reticula;

            // 1/distância muda em linha reta dentro de um plano. Onde a segunda diferença não é zero, existe uma quina ou uma borda.
            float Inv(float2 uv) { return 1.0 / max(0.01, LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams)); }

            float Quina(float c, float a, float b) { return abs(a + b - 2.0 * c) / max(c, min(a, b)); }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float2 px = _BlitTexture_TexelSize.xy * lerp(_Traco, 0.8, saturate((LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams) - 6.0) / 16.0)) * max(1.0, _BlitTexture_TexelSize.w / 1080.0);
                float c = Inv(uv);
                float line1 = Quina(c, Inv(uv - float2(px.x, 0)), Inv(uv + float2(px.x, 0)));
                float line2 = Quina(c, Inv(uv - float2(0, px.y)), Inv(uv + float2(0, px.y)));
                float line3 = Quina(c, Inv(uv - px), Inv(uv + px)) * 0.7;
                float line4 = Quina(c, Inv(uv + float2(-px.x, px.y)), Inv(uv + float2(px.x, -px.y))) * 0.7;
                float edge = max(max(line1, line2), max(line3, line4)), eye = 1.0 / c;
                float ink = smoothstep(0.004, 0.016, edge) * 0.55 + smoothstep(0.03, 0.12, edge) * 0.45;
                ink *= 1.0 - 0.8 * smoothstep(9.0, 30.0, eye);

                half lum = max(1e-4, dot(color.rgb, half3(0.2126, 0.7152, 0.0722)));
                bool sky = eye > 200.0;
                if (!sky && lum < 1.2)
                {
                    const float steps = 6.0;
                    float tone = pow(lum, 0.42) * steps, whole = floor(tone), part = tone - whole;
                    float liso = pow((whole + smoothstep(0.32, 0.68, part)) / steps, 1.0 / 0.42);
                    color.rgb *= lerp(1.0, max(liso, lum * 0.35) / lum, _Degraus);
                    // Pontinhos de impressão só no escuro.
                    float2 cell = mul(float2x2(0.7071, -0.7071, 0.7071, 0.7071), i.positionCS.xy / (5.0 * max(1.0, _BlitTexture_TexelSize.w / 1080.0)));
                    float dotted = length(frac(cell) - 0.5), size = 0.52 * saturate(1.0 - lum * 7.0);
                    color.rgb *= 1.0 - _Reticula * (1.0 - smoothstep(size - 0.12, size + 0.02, dotted)) * step(0.02, size);
                }
                color.rgb = lerp(color.rgb, _Tinta.rgb, ink * _Tinta.a);
                return color;
            }
            ENDHLSL
        }
    }
}
