// El fondo de escritorio vivo. A = lo que entra, B = lo que sale. Modo 1 = video, 2 = portada convertida en fluido.
cbuffer C : register(b0) { float2 res; float t, presencia; float oscuro, bombo, nivel, mezcla; float modoA, modoB, aspA, aspB; float4 tinte; };
Texture2D A : register(t0); Texture2D B : register(t1); SamplerState S : register(s0);
float4 VS(uint id : SV_VertexID) : SV_Position { float2 u = float2((id << 1) & 2, id & 2); return float4(u * float2(2, -2) + float2(-1, 1), 0, 1); }
float azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

float3 video(Texture2D T, float2 uv, float asp) {   // llena la pantalla sin deformar; respira un poco con el bombo
    float2 q = uv - 0.5; float ap = res.x / res.y; if (asp > ap) q.x *= ap / asp; else q.y *= asp / ap; q *= 1 - 0.012 * bombo; return T.Sample(S, q + 0.5).rgb;
}
float3 fluido(Texture2D T, float2 uv) {
    float2 p = (uv - 0.5) * float2(res.x / res.y, 1) * 0.9; float k = t * 0.32;
    [unroll] for (int i = 0; i < 5; i++) { float n = i; p += float2(sin(p.y * (1.7 + n * 0.9) + k * (0.55 + 0.13 * n) + n * 1.9), cos(p.x * (1.5 + n * 0.8) - k * (0.47 + 0.11 * n) + n * 2.7)) * (0.40 / (n + 1.6)) * (1 + 0.10 * nivel); }
    float2 q = p * 0.42 + 0.5; float3 c = 0; [unroll] for (int j = 0; j < 4; j++) c += T.SampleLevel(S, q + float2(j & 1, j >> 1) * 0.05 - 0.025, 4.6).rgb * 0.25;
    float g = dot(c, float3(0.3, 0.59, 0.11)); c = max(lerp(g, c, 1.28), 0); float luz = 0.5 + 0.5 * sin(p.x * 2.3 + p.y * 1.7 + k); return c * (0.80 + 0.30 * luz + 0.10 * bombo);   // vetas de luz que siguen la corriente
}
#ifndef MA
#define MA 0
#define MB 0
#endif
// Un sombreador por pareja de modos (lo que entra y lo que sale): asi la grafica no calcula el que no se ve.
float4 PS(float4 pos : SV_Position) : SV_Target {
    float2 uv = pos.xy / res; float3 a = 0, b = 0;
#if MA == 2
    a = fluido(A, uv);
#elif MA == 1
    a = video(A, uv, aspA);
#endif
#if MB == 2
    b = fluido(B, uv);
#elif MB == 1
    b = video(B, uv, aspB);
#endif
    float na = MA > 0, nb = MB > 0, m = smoothstep(0, 1, mezcla), al = lerp(nb, na, m); float3 c = lerp(b, a, m);
    float2 v = uv - 0.5; c *= (1 - oscuro) * (1 - 0.55 * smoothstep(0.30, 0.95, length(v * float2(1.05, 1.15))));   // los bordes ceden sitio a la luz
    c += (azar(pos.xy + frac(t)) - 0.5) / 255; return float4(saturate(c), 1) * al * presencia;
}
