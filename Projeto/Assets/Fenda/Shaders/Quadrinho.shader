// Visual de quadrinhos pintado à mão: contorno grosso e irregular, quinas de nanquim, hachuras presas no mundo,
// riscos soltos nas superfícies, luz em poucos degraus e cor carregada.
// Roda antes dos transparentes, então fogo, fumaça e avisos no chão ficam limpos por cima.
Shader "Fenda/Quadrinho"
{
    Properties
    {
        _Tinta ("Cor do traço", Color) = (0.015, 0.01, 0.03, 1)
        _Traco ("Grossura", Range(0.5, 5)) = 2.4
        _Degraus ("Força dos degraus", Range(0, 1)) = 0.8
        _Hachura ("Força das hachuras", Range(0, 1)) = 0.75
        _Riscos ("Riscos soltos", Range(0, 1)) = 0.6
        _Cor ("Saturação", Range(0.5, 2)) = 1.12
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Quadrinho"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 _Tinta;
            float _Traco, _Degraus, _Hachura, _Riscos, _Cor;

            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }
            // 1/distância muda em linha reta dentro de um plano. Onde a segunda diferença não é zero, existe uma quina ou uma borda.
            float Inv(float2 uv) { return 1.0 / max(0.01, Eye(uv)); }
            float Quina(float c, float a, float b) { return abs(a + b - 2.0 * c) / max(c, min(a, b)); }

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }

            /// Quanto de borda existe em volta deste ponto, olhando a uma distância de r pontos.
            float Borda(float2 uv, float c, float2 r)
            {
                float a = Quina(c, Inv(uv - float2(r.x, 0)), Inv(uv + float2(r.x, 0)));
                float b = Quina(c, Inv(uv - float2(0, r.y)), Inv(uv + float2(0, r.y)));
                float2 d = r * 0.7071;
                float e = Quina(c, Inv(uv - d), Inv(uv + d));
                float f = Quina(c, Inv(uv + float2(-d.x, d.y)), Inv(uv + float2(d.x, -d.y)));
                return max(max(a, b), max(e, f));
            }

            /// Um feixe de riscos paralelos feitos à mão: tortos, com grossura que varia e falhas no meio.
            float Feixe(float2 p, float angle, float fill, float soft)
            {
                float s, k; sincos(angle, s, k);
                p = float2(p.x * k - p.y * s, p.x * s + p.y * k);
                p.y += (Noise(p * 0.12) - 0.5) * 0.9;
                float row = floor(p.y), at = abs(frac(p.y) - 0.5) * 2.0;
                float press = Noise(float2(p.x * 0.33 + row * 7.31, row * 3.7));
                float width = fill * lerp(0.45, 1.15, press) * smoothstep(0.12, 0.34, press + fill * 0.35);
                return 1.0 - smoothstep(width - soft, width + soft, at);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float raw = SampleSceneDepth(uv), eye = LinearEyeDepth(raw, _ZBufferParams), scale = max(0.6, _BlitTexture_TexelSize.w / 1080.0);
                bool sky = eye > 200.0;
                half lum = max(1e-4, dot(color.rgb, half3(0.2126, 0.7152, 0.0722)));

                // Onde este ponto fica no mundo e para que lado a superfície olha.
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 face = abs(normalize(cross(ddy(world), ddx(world)) + 1e-6));
                bool mao = eye < 1.35; // arma e braços: os riscos andam junto com a câmera
                float2 flat = mao ? (uv - 0.5) * float2(_BlitTexture_TexelSize.z / _BlitTexture_TexelSize.w, 1.0) * eye : face.y > 0.6 ? world.xz : face.x > face.z ? world.zy : world.xy;

                // Contorno: um traço fino nas quinas e outro, bem mais grosso, em volta das silhuetas.
                float hand = Noise(uv * _BlitTexture_TexelSize.zw / (26.0 * scale)) * 0.8 + 0.6;
                float2 px = _BlitTexture_TexelSize.xy * scale;
                float far = saturate((eye - 7.0) / 24.0), c = 1.0 / max(0.01, eye);
                float thin = Borda(uv, c, px * lerp(1.15, 0.8, far)), thick = Borda(uv, c, px * _Traco * hand * lerp(1.0, 0.45, far));
                float ink = smoothstep(0.004, 0.018, thin) * 0.7 * (1.0 - 0.85 * smoothstep(10.0, 34.0, eye));
                ink = max(ink, smoothstep(0.05, 0.13, thick) * (1.0 - 0.6 * smoothstep(30.0, 90.0, eye)));

                if (!sky)
                {
                    if (lum < 1.6)
                    {
                        // Poucos tons, com passagem quase seca de um para o outro.
                        const float steps = 5.0;
                        float tone = pow(lum, 0.42) * steps, whole = floor(tone), part = tone - whole;
                        float liso = pow((whole + smoothstep(0.42, 0.58, part)) / steps, 1.0 / 0.42);
                        color.rgb *= lerp(1.0, max(liso, lum * 0.45) / lum, _Degraus);
                    }
                    // Hachuras: a escala troca de oitava com a distância, então o risco tem sempre o tamanho de uma pena.
                    float size = max(0.02, eye * 0.017), octave = floor(log2(size)), blend = frac(log2(size));
                    float cell = exp2(octave), shade = saturate(0.92 - pow(lum, 0.5) * 2.5), soft = 0.3;
                    float2 pa = flat / cell, pb = flat / (cell * 2.0);
                    float fill = shade * 0.55, cross2 = saturate(shade * 2.0 - 1.2) * 0.5;
                    float hatch = lerp(Feixe(pa, 0.85, fill, soft), Feixe(pb, 0.85, fill, soft * 0.7), blend) * smoothstep(0.06, 0.2, shade);
                    if (cross2 > 0.01) hatch = max(hatch, lerp(Feixe(pa + 31.7, -0.7, cross2, soft), Feixe(pb + 31.7, -0.7, cross2, soft * 0.7), blend) * smoothstep(0.02, 0.15, cross2));
                    // Riscos soltos em qualquer luz, em manchas, como quem marcou a superfície com pincel seco.
                    float2 wide = flat * (mao ? 9.0 : 0.55);
                    float patch = smoothstep(0.62, 0.74, Noise(wide + 13.1)) * (1.0 - smoothstep(14.0, 40.0, eye));
                    float loose = lerp(Feixe(pa * 0.5 + 9.3, 0.45, 0.3, 0.22), Feixe(pb * 0.5 + 9.3, 0.45, 0.3, 0.16), blend) * patch;
                    // A tinta puxa a própria cor para baixo em vez de virar preto puro.
                    half3 dark = color.rgb * 0.24 + _Tinta.rgb * 0.5;
                    float glow = 1.0 - smoothstep(0.9, 1.6, lum), fade = 1.0 - smoothstep(35.0, 80.0, eye);
                    color.rgb = lerp(color.rgb, dark, max(hatch * _Hachura, loose * _Riscos) * glow * fade);
                }
                half grey = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                // Cor apagada ganha vida; cor que já está no limite recua um pouco, para luz vermelha não virar tinta chapada.
                half most = max(color.r, max(color.g, color.b)), pure = (most - min(color.r, min(color.g, color.b))) / max(1e-3, most);
                half force = lerp(_Cor, 0.7, smoothstep(0.55, 0.97, pure) * (sky ? 0.0 : 1.0 - smoothstep(1.2, 2.5, most)));
                color.rgb = max(0.0, lerp(grey.xxx, color.rgb, force));
                color.rgb = lerp(color.rgb, _Tinta.rgb, ink * _Tinta.a);
                return color;
            }
            ENDHLSL
        }
    }
}
