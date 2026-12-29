Shader "Fenda/Ceu"
{
    Properties
    {
        _Topo ("Topo", Color) = (0.1, 0.1, 0.3, 1)
        _Meio ("Horizonte", Color) = (1, 0.5, 0.2, 1)
        _Base ("Abaixo", Color) = (0.1, 0.05, 0.1, 1)
        _Brilho ("Faixa no horizonte", Color) = (1, 0.7, 0.3, 1)
        _Estrelas ("Estrelas", Range(0, 1)) = 0
        _Nuvens ("Nuvens", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Topo, _Meio, _Base, _Brilho;
            half _Estrelas, _Nuvens;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = lerp(_Meio.rgb, _Topo.rgb, pow(saturate(d.y), 0.55));
                c = lerp(c, _Base.rgb, saturate(-d.y * 5));
                c += _Brilho.rgb * exp(-abs(d.y) * 9) * 0.55;
                if (d.y > 0.02)
                {
                    float2 p = d.xz / (d.y + 0.18) * 1.7;
                    float n = noise(p) * 0.55 + noise(p * 2.3 + 7) * 0.3 + noise(p * 5.1 + 3) * 0.15;
                    c = lerp(c, c * 0.55 + _Brilho.rgb * 0.35, smoothstep(0.48, 0.75, n) * _Nuvens * saturate(d.y * 6));
                    float2 s = floor(d.xz / (d.y + 0.4) * 90);
                    c += step(0.9965, hash(s)) * _Estrelas * hash(s + 9) * saturate(d.y * 3);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
