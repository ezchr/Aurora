// El acabado de la letra: T es el texto ya colocado (con sus versiones borrosas); aqui se vuelve neon, cinta de video, cristal...
cbuffer C : register(b0) { float2 res; float t, post; float bombo, platos, nivel, esc; float4 tinte; float4 tinte2; };
Texture2D T : register(t0); SamplerState S : register(s0);
float4 VS(uint id : SV_VertexID) : SV_Position { float2 u = float2((id << 1) & 2, id & 2); return float4(u * float2(2, -2) + float2(-1, 1), 0, 1); }
float azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float ruido(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(azar(i), azar(i + float2(1, 0)), f.x), lerp(azar(i + float2(0, 1)), azar(i + 1), f.x), f.y); }
float4 M(float2 uv, float l) { return T.SampleLevel(S, uv, l); }
float4 halo(float2 uv) { return M(uv, 1.8) * 0.22 + M(uv, 3) * 0.33 + M(uv, 4.2) * 0.45; }

float4 PS(float4 pos : SV_Position) : SV_Target {
    float2 uv = pos.xy / res, px = 1 / res; int p = (int)(post + 0.5); float4 c; float3 g = 0; float som = 0.55;
    if (p == 1) {           // neon
        float f = 1 - 0.35 * step(0.93, azar(float2(floor(t * 17), floor(uv.x * 5)))); c = M(uv, 0); float4 h = halo(uv);
        c.rgb = lerp(tinte.rgb, 1, 0.80) * c.a; g = tinte.rgb * h.a * 1.9 * f + tinte.rgb * M(uv, 1).a * 0.35; c *= 0.6 + 0.4 * f;
    } else if (p == 2) {    // pantalla de tubo
        float2 q = uv - 0.5; q *= 1 + dot(q, q) * 0.16; uv = q + 0.5; float ex = 1.2 * px.x * esc;
        c = float4(M(uv + float2(ex, 0), 0).r, M(uv, 0).g, M(uv - float2(ex, 0), 0).b, M(uv, 0).a); c *= 0.68 + 0.32 * sin(uv.y * res.y / esc * 2.1); g = halo(uv).rgb * 0.95 * (0.92 + 0.08 * sin(t * 60));
    } else if (p == 3) {    // cinta de video
        float fi = floor(uv.y * res.y / (2 * esc)), ba = smoothstep(0.93, 1, sin(uv.y * 5 - t * 2.3)); uv.x += (azar(float2(fi, floor(t * 24))) - 0.5) * (0.0016 + 0.018 * ba + 0.006 * platos); float k = (2.6 + 3 * bombo) * px.x * esc;
        float4 a = M(uv + float2(k, 0), 0.6), b = M(uv, 0.5), d = M(uv - float2(k, 0), 0.9); c = float4(a.r, b.g, d.b, max(a.a, max(b.a, d.a))); c.rgb *= 0.86 + 0.28 * azar(float2(fi, floor(uv.x * res.x / 3) + floor(t * 30))); g = halo(uv).rgb * 0.35;
    } else if (p == 4) {    // fallo digital, con el bombo
        float fr = floor(uv.y * 13 + floor(t * 9) * 3.1), on = step(0.55, azar(float2(fr, floor(t * 15)))) * (0.18 + bombo); uv.x += (azar(float2(fr, floor(t * 15) + 5)) - 0.5) * 0.10 * on; float k = 7 * on * px.x * esc;
        c = float4(M(uv + float2(k, 0), 0).r, M(uv, 0).g, M(uv - float2(k, 0), 0).b, max(M(uv + float2(k, 0), 0).a, M(uv - float2(k, 0), 0).a)); g = halo(uv).rgb * 0.25;
    } else if (p == 5) {    // cristal mojado
        float2 n = 0;
        [unroll] for (int i = 0; i < 2; i++) { float2 z = uv * res / esc / (26 - 9 * i); z.y -= t * (0.12 + 0.10 * i) * (i + 1); float2 id = floor(z), o = float2(azar(id + i * 9), azar(id + 17)) * 0.5 + 0.25, d = frac(z) - o; float r = 0.20 + 0.14 * azar(id + 3); n += d / r * smoothstep(r, r * 0.6, length(d)) * step(0.35, azar(id + 71)); }
        float go = saturate(length(n) * 3); c = lerp(M(uv, 1.9), M(uv - n * 11 * px * esc, 0), go); c.rgb += go * smoothstep(0.75, 1, dot(normalize(n + 1e-4), float2(-0.6, -0.8))) * c.a * 0.4; g = halo(uv).rgb * 0.45;
    } else if (p == 6) {    // eco hacia un lado
        c = M(uv, 0); [unroll] for (int i = 1; i < 8; i++) { float4 e = M(uv + float2(i * 10 * (1 + bombo) * px.x * esc, 0), i * 0.28); g += lerp(tinte.rgb, tinte2.rgb, i / 7.0) * e.a * 0.42 * (1 - i / 8.0) * (1 - c.a); }
    } else if (p == 7) {    // olas
        uv.y += sin(uv.x * 13 + t * 2.6) * (0.016 + 0.022 * bombo); uv.x += cos(uv.y * 17 + t * 2) * 0.003; c = M(uv, 0); g = halo(uv).rgb * 0.35;
    } else if (p == 8) {    // pixel
        float q = 4 * esc; uv = (floor(uv * res / q) + 0.5) * q / res; c = M(uv, 1.6); c = float4(c.rgb / max(c.a, 0.01), 1) * step(0.45, c.a); som = 0.8;
    } else if (p == 9) {    // trama de imprenta
        c = M(uv, 0); float2 z = mul(uv * res / esc / 4.6, float2x2(0.906, 0.423, -0.423, 0.906)); float k = length(frac(z) - 0.5), lum = 0.16 + 0.46 * (1 - uv.y) + 0.12 * bombo; c = lerp(float4(tinte.rgb, 1) * c.a, c, smoothstep(lum, lum - 0.09, k));
    } else if (p == 10) {   // prisma
        float2 k = float2(5 + 9 * bombo, 1.5) * px * esc; float4 a = M(uv + k, 0), b = M(uv, 0), d = M(uv - k, 0); c = float4(a.r, b.g, d.b, max(a.a, max(b.a, d.a))); g = halo(uv).rgb * 0.30;
    } else if (p == 11) {   // quemada
        c = M(uv, 0); float n = ruido(uv * res / esc / 11) * 0.6 + ruido(uv * res / esc / 4) * 0.4, k = 0.43 + 0.08 * sin(t * 0.7) - 0.1 * bombo, bo = smoothstep(k + 0.13, k, n) * c.a; c *= smoothstep(k - 0.03, k + 0.03, n); g = tinte.rgb * bo * 1.6 + tinte.rgb * halo(uv).a * 0.40;
    } else if (p == 12) {   // rayos de proyector
        c = M(uv, 0); float2 d = (uv - float2(0.5, 0.55)) * (0.22 + 0.22 * bombo); [unroll] for (int i = 1; i < 14; i++) g += lerp(tinte.rgb, tinte2.rgb, i / 13.0) * M(uv - d * i / 13.0, 1.2).a * 0.18 * (1 - i / 14.0) * (1 - c.a * 0.7);
    } else if (p == 13) {   // goteo
        c = M(uv, 0); float x = uv.x * res.x / esc, la = (0.3 + 0.7 * ruido(float2(x / 7, 2))) * ruido(float2(x / 23, 5 + t * 0.05)) * 78 * (0.6 + 0.4 * sin(t * 0.8 + x * 0.05));
        [unroll] for (int i = 1; i < 12; i++) { float4 e = M(uv - float2(0, la * i / 11.0 * px.y * esc), 0.8); c = max(c, e * smoothstep(0.35, 0.75, e.a) * (1 - 0.35 * i / 11.0)); } g = halo(uv).rgb * 0.25;
    } else if (p == 14) {   // solo el contorno
        float a = M(uv, 0).a, m = 0; [unroll] for (int i = 0; i < 8; i++) { float w = i * 0.7854; m = max(m, M(uv + float2(cos(w), sin(w)) * 2 * px * esc, 0).a); }
        c = float4(lerp(tinte.rgb, 1, 0.35), 1) * saturate(m - a * 0.94); g = tinte.rgb * M(uv, 2.6).a * 0.38; som = 0.35;
    } else if (p == 15) {   // sombra larga
        c = M(uv, 0); float s = 0; [unroll] for (int i = 1; i < 18; i++) s = max(s, M(uv - float2(i, i) * 1.5 * px * esc, 0).a); c += float4(lerp(tinte.rgb, tinte2.rgb, uv.y) * 0.82, 1) * s * (1 - c.a);
    } else { c = M(uv, 0); g = halo(uv).rgb * 0.22; }
    float sh = M(uv - float2(0, 2.5 * px.y * esc), 2.6).a * som, a = c.a + sh * (1 - c.a); g *= 1 + 0.35 * bombo; g = 1 - exp(-g * 1.15);   // sombra detras: se lee sobre cualquier fondo
    return float4(saturate(c.rgb + g * (1 - 0.6 * c.a)), saturate(max(a, max(g.r, max(g.g, g.b)) * 0.55)));
}
