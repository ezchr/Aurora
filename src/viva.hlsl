// La letra que llena la pantalla. Un fondo por escena y, encima, letras, trazos y dibujos en perspectiva. Todos los colores salen de la portada.
cbuffer C : register(b0) { float2 res; float t, alfa; float modo, bombo, nivel, asp; float4 c0, c1, c2, c3; float4 plano; float4 mas; };
struct Pieza { float4 o, ex, ey, uv, a, b, m; };   // o: sitio + tipo; ex: ancho + alfa; ey: alto + borroso; a, b: color arriba y abajo (b.a = brillo que suma); m: barrido x, y, lado del plano, dato
Texture2D P : register(t0); Texture2D T : register(t1); Texture2D E : register(t2); StructuredBuffer<Pieza> I : register(t3); SamplerState S : register(s0);
static const float F = 1500;
float azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float ruido(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(azar(i), azar(i + float2(1, 0)), f.x), lerp(azar(i + float2(0, 1)), azar(i + 1), f.x), f.y); }
float nube(float2 p) { return ruido(p) * 0.55 + ruido(p * 2.1 + 7) * 0.30 + ruido(p * 4.3 + 3) * 0.15; }

float4 VS(uint id : SV_VertexID) : SV_Position { float2 u = float2((id << 1) & 2, id & 2); return float4(u * float2(2, -2) + float2(-1, 1), 0, 1); }

float3 cartel(float2 uv, float2 q) {   // la portada, grande y viva, con un velo de sus propios colores
    float2 k = q * asp / max(res.x / res.y, 1.0); /* en vertical la portada llena a lo alto */ k *= 0.95 - 0.03 * sin(t * 0.11) - 0.012 * bombo; k += float2(sin(t * 0.07), cos(t * 0.09)) * 0.018 + float2(0, mas.x); float3 c = P.Sample(S, k + 0.5).rgb; if (mas.y > 0.01) { float3 e = 0; float r = 0.0032 * mas.y; [unroll] for (int i = 0; i < 8; i++) { float g = i * 0.7854 + 0.4; e += P.SampleLevel(S, k + 0.5 + float2(cos(g), sin(g)) * r * (i % 2 ? 1 : 0.55), 1.9).rgb; } c = lerp(c, e / 8, saturate(mas.y)) * (1 - 0.14 * mas.y); }   // con palabras delante, la portada se desenfoca un poco
    float3 velo = lerp(c0.rgb, c1.rgb, saturate(uv.y * 0.9 + (uv.x - 0.5) * 0.35)); float lum = dot(c, float3(0.3, 0.59, 0.11)); c = lerp(c, velo * (0.35 + lum * 1.25), 0.20); float3 med = P.SampleLevel(S, 0.5, 12).rgb; float clara = smoothstep(0.34, 0.80, dot(med, float3(0.3, 0.59, 0.11))); c = lerp(c, c * velo * 1.7, clara * 0.55); return c * (0.96 - 0.38 * clara + 0.05 * bombo) * (1 - 0.34 * smoothstep(0.45, 1.05, length(q * float2(0.62, 1.05))));
}
float cuna(float2 q, float ancho, float alto) { float2 k = abs(float2((q.x + 0.5 * res.x / res.y) / ancho, q.y / alto)); return sqrt(max(k.x, 0)) + sqrt(k.y); }   // cuatro puntas hundidas, pegada al borde
float3 papel(float2 uv, float2 q) {
    float d = length(q * float2(0.55, 0.9) - float2(0.03, 0.05)); float3 claro = c0.rgb * (1.02 - 0.16 * smoothstep(0.1, 0.75, d)) + (ruido(uv * res / 2.1) - 0.5) * 0.012, noche = lerp(c3.rgb, c3.rgb * 0.16, smoothstep(0.02, 0.62, d)); float3 c = lerp(claro, noche, mas.w);
    float k = cuna(q, mas.x * (1 + 0.10 * bombo), mas.y), px = 2.2 / res.y / max(mas.x, 0.02); float3 w = lerp(c1.rgb, c2.rgb, saturate(q.y * 1.1 + 0.45 + 0.12 * sin(t * 0.8 + q.x * 5))) * lerp(1, 0.62, mas.w); w = lerp(w, c, saturate((q.x + 0.5 * res.x / res.y) / max(mas.x, 0.01) * 0.85 - 0.25) * 0.55); return lerp(w, c, smoothstep(1 - px, 1 + px, k));
}
float3 torre(float2 uv, float2 q) {
    float n = nube(q * 1.3 + t * 0.05) - 0.5, y = saturate(uv.y * 1.08 + 0.18 * (uv.x - 0.5) + 0.22 * n); float3 c = lerp(c0.rgb, c1.rgb, smoothstep(0.05, 0.72, y)); c = lerp(c, c2.rgb, smoothstep(0.52, 1.12, y)); c += c2.rgb * 0.20 * bombo * exp(-6 * dot(q - float2(0.1, 0.42), q - float2(0.1, 0.42))); return c;
}
float3 una(float2 uv, float2 q) {      // manchas grandes de luz: oscuro arriba, vivo en diagonal, claro abajo
    float2 k = q + 0.13 * float2(nube(q * 1.1 + t * 0.09) - 0.5, nube(q * 1.2 - t * 0.08 + 9) - 0.5) * 2; float d = dot(k, normalize(float2(0.62, 0.78))) + 0.05 * sin(t * 0.3), e = dot(k - float2(0.55, -0.5), normalize(float2(0.75, -0.66)));
    float3 c = lerp(c0.rgb, c1.rgb, smoothstep(-0.52, -0.06, d)); c = lerp(c, c2.rgb, smoothstep(-0.02, 0.62, d)); c = lerp(c, c0.rgb, smoothstep(-0.05, 0.42, e) * 0.92); c += c2.rgb * 0.28 * exp(-30 * dot(k - float2(0.52, 0.30), k - float2(0.52, 0.30))) * (0.6 + bombo); return c * (0.96 + 0.05 * bombo);
}
float3 caras(float2 uv, float2 q, float2 pos) {
    float3 c = lerp(c0.rgb, c1.rgb, saturate(uv.y * 0.95 + 0.55 * (nube(q * 1.4 + t * 0.07) - 0.5) + 0.05)); float2 w = q * 1080; float d = dot(w, plano.xy) - plano.z; return lerp(c, c2.rgb * (0.97 + 0.03 * bombo), saturate(d * res.y / 1080 + 0.5) * plano.w);
}
float3 muro(float2 uv, float2 q) { float3 c = lerp(c0.rgb, c1.rgb, smoothstep(-0.7, 0.7, q.y + q.x * 0.35)); return c * (1 - 0.22 * smoothstep(0.4, 1.1, length(q * float2(0.6, 1)))) * (1 + 0.05 * bombo); }
float3 cintas(float2 uv, float2 q) { float n = nube(q * 1.6 - t * 0.04); float3 c = lerp(c0.rgb, c1.rgb, smoothstep(0.25, 0.95, n + q.y * 0.35)); return c * (0.9 + 0.15 * bombo); }
float3 disco(float2 uv, float2 q) {   // plano: centro x, y, radio y giro (todo en alturas de pantalla)
    float3 c = lerp(c1.rgb, c0.rgb, smoothstep(0.1, 1.15, length(q - float2(0, 0.1)))); float2 d = q - plano.xy; float r = length(d), R = plano.z, w = 1.5 / res.y; if (r > R + 0.05) return c; float an = atan2(d.y, d.x); c *= 1 - 0.5 * smoothstep(R + 0.05, R, r) * step(R, r);
    float3 v = 0.035 + 0.028 * sin(r * 1500) * smoothstep(0.34, 0.42, r / R) + 0.02 * sin(r * 210 + 1); float br = pow(abs(cos(an - 0.7)), 26) + pow(abs(cos(an + 1.05)), 34) * 0.7; v += lerp(c2.rgb, 1, 0.45) * br * 0.20 * smoothstep(0.30, 0.45, r / R); v += c2.rgb * 0.10 * smoothstep(0.985, 1, r / R) + c2.rgb * 0.05 * bombo;
    float2 l = float2(cos(plano.w) * d.x + sin(plano.w) * d.y, -sin(plano.w) * d.x + cos(plano.w) * d.y) / (R * 0.70); float3 et = P.SampleLevel(S, l + 0.5, 1).rgb; v = lerp(et, v, smoothstep(R * 0.345 - w, R * 0.345 + w, r)); v = lerp(float3(0.02, 0.02, 0.03), v, smoothstep(0.012 - w, 0.012 + w, r)); return lerp(v, c, smoothstep(R - w, R + w, r));
}
float3 neon(float2 uv, float2 q) {    // pared de ladrillo, alumbrada solo por el letrero
    float2 b = q * float2(8.2, 19); b.x += 0.5 * fmod(floor(b.y) + 100, 2); float2 id = floor(b), f = frac(b); float j = smoothstep(0, 0.035, f.x) * smoothstep(1, 0.965, f.x) * smoothstep(0, 0.085, f.y) * smoothstep(1, 0.915, f.y); float g = 0.62 + 0.38 * azar(id) + 0.16 * (ruido(q * 90) - 0.5) + 0.10 * (ruido(q * 260) - 0.5); float3 l = c0.rgb * g * (0.35 + 0.65 * j);
    float r = length(q * float2(0.62, 1.05)); float3 k = lerp(c1.rgb, c2.rgb, saturate(q.y * 1.1 + 0.5)); return l * (0.30 + 0.9 * exp(-r * r * 3.2)) + l * k * 5.0 * exp(-r * r * 4.2) * mas.x * (0.75 + 0.35 * bombo);
}
float3 caida(float2 uv, float2 q) { float3 c = lerp(c0.rgb, c1.rgb, smoothstep(-0.5, 0.25, q.y + 0.12 * (nube(q * 1.2 + t * 0.05) - 0.5))); float s = q.y - 0.236; c = lerp(c, lerp(c2.rgb, c1.rgb, saturate(s * 3.4)), smoothstep(-0.0012, 0.0012, s)); return c * (1 - 0.10 * exp(-abs(s) * 26)) * (1 - 0.20 * smoothstep(0.45, 1.1, length(q * float2(0.62, 1)))); }
float3 horizonte(float2 uv, float2 q) {
    float h = 0.10; float3 c; if (q.y < h) { float y = saturate((q.y + 0.5) / (h + 0.5)); c = lerp(c0.rgb, c1.rgb, y * y); float e = azar(floor(q * 420)); c += step(0.9972, e) * (1 - y) * (0.5 + 0.5 * sin(t * 3 + e * 900)); float2 s = q - float2(0, -0.085); float r = length(s), R = 0.315 * (1 + 0.02 * bombo), yy = (s.y + R) / (2 * R); float ra = yy > 0.42 ? step(0.08 + 0.42 * (yy - 0.42), frac((yy - 0.42) * 11 - t * 0.25)) : 1; float so = smoothstep(R + 0.002, R - 0.002, r) * ra; c = lerp(c + c2.rgb * 0.35 * exp(-max(r - R, 0) * 9), lerp(c3.rgb, c2.rgb, saturate(yy)), so); }
    else { float z = 0.16 / (q.y - h + 0.002), x = q.x * z * 5; float2 g = abs(frac(float2(x, z * 2.2 + t * 1.6)) - 0.5); float2 an = float2(0.012 * z * 5 * 1.3 / 1.0 * 0.35 + 0.012, 0.02 + 0.010 * z * z); float li = max(smoothstep(0.5 - an.x * 1.6, 0.5, g.x), smoothstep(0.5 - an.y * 1.6, 0.5, g.y)) * exp(-z * 0.16); c = c0.rgb * 0.45 + c1.rgb * 0.10 * exp(-(q.y - h) * 6) + c2.rgb * li * (0.75 + 0.5 * bombo); c += c2.rgb * 0.5 * exp(-(q.y - h) * 26); }
    return c;
}
float3 recortes(float2 uv, float2 q) { float3 c = c0.rgb * (0.88 + 0.20 * nube(q * 3) + 0.07 * (ruido(q * float2(240, 60)) - 0.5) + 0.05 * (ruido(q * 520) - 0.5)); for (int i = 0; i < 7; i++) { float2 o = float2(azar(float2(i, 3 + mas.x)) - 0.5, azar(float2(i, 9 + mas.x)) - 0.5) * float2(1.9, 1.05); float a = (azar(float2(i, 21)) - 0.5) * 1.2; float2 d = q - o; d = float2(cos(a) * d.x + sin(a) * d.y, -sin(a) * d.x + cos(a) * d.y); d.y += 0.004 * (ruido(d.xx * 70 + i) - 0.5); float2 ta = float2(0.16 + 0.16 * azar(float2(i, 5)), 0.10 + 0.10 * azar(float2(i, 7))); float s = max(abs(d.x) - ta.x, abs(d.y) - ta.y); float3 pa = i % 3 == 0 ? c1.rgb : i % 3 == 1 ? c2.rgb : c3.rgb; c *= 1 - 0.35 * smoothstep(0.03, 0, s) * step(0, s); c = lerp(c, pa * (0.80 + 0.12 * ruido(d * 160)), 0.72 * smoothstep(0.0015, -0.0015, s)); } return c * (1 - 0.35 * smoothstep(0.4, 1.0, length(q * float2(0.62, 1)))); }
float3 cuarto(float2 uv, float2 q, float2 pos) {   // un cuarto visto desde dentro: plano.x = hacia donde se mira
    float3 d = normalize(float3(q * 1080, F)); float b = plano.y; d = float3(d.x, cos(b) * d.y - sin(b) * d.z, sin(b) * d.y + cos(b) * d.z); float a = plano.x; d = float3(d.x * cos(a) + d.z * sin(a), d.y, -d.x * sin(a) + d.z * cos(a)); float3 ta = float3(F, 640, F), k = ta / max(abs(d), 1e-4); float m = min(k.x, min(k.y, k.z)); float3 p = d * m; int e = m == k.y ? (d.y > 0 ? 4 : 5) : m == k.z ? (d.z > 0 ? 0 : 2) : (d.x > 0 ? 1 : 3);
    float3 c = e == 0 ? c0.rgb : e == 1 ? c1.rgb : e == 2 ? c2.rgb : e == 3 ? c3.rgb : e == 4 ? c0.rgb * 0.42 : c2.rgb * 0.62; float3 n = 1 - abs(p) / ta; float ao = e >= 4 ? min(n.x, n.z) : min(n.y, e % 2 == 0 ? n.x : n.z); c *= 0.62 + 0.38 * smoothstep(0, 0.34, ao); if (e == 4) { float2 g = abs(frac(p.xz / 300) - 0.5); c *= 1 + 0.35 * smoothstep(0.475, 0.5, max(g.x, g.y)) * exp(-m / 3000); } return c * (1 + 0.06 * bombo);
}
float3 mensajes(float2 uv, float2 q) { float3 c = 0; float2 k = q * asp / max(res.x / res.y, 1.0) + 0.5; for (int i = 0; i < 8; i++) { float g = i * 0.7854; c += P.SampleLevel(S, k + float2(cos(g), sin(g)) * 0.035, 5).rgb / 8; } float l = dot(c, float3(0.3, 0.59, 0.11)); c = lerp(c * 0.95, c0.rgb, 0.45); float l2 = dot(c, float3(0.3, 0.59, 0.11)); c *= min(1, 0.30 / max(l2, 0.01)); return c * (1 - 0.35 * smoothstep(0.3, 1.0, length(q * float2(0.6, 1)))) + c1.rgb * 0.07 * exp(-3 * dot(q, q)) * (1 + bombo); }
float3 comic(float2 uv, float2 q) {   // mas: centro x, y, tamano, giro
    float2 d = q - mas.xy; float r = length(d), a = atan2(d.y, d.x) + mas.w; float3 c = lerp(c0.rgb, c1.rgb, step(0.5, frac(a * 14 / 6.2832 + t * 0.03))); float2 g = mul(q * 62, float2x2(0.7071, 0.7071, -0.7071, 0.7071)); float pu = length(frac(g) - 0.5), can = 0.52 * smoothstep(0.15, 1.05, r); c = lerp(c, c2.rgb, smoothstep(can + 0.04, can - 0.04, pu));
    float s = abs(frac(a * 17 / 6.2832) - 0.5) * 2, id = floor(a * 17 / 6.2832), R = mas.z * lerp(0.74, 1.16 + 0.22 * (azar(float2(id, 4)) - 0.5), pow(s, 1.4)); float e = r / max(length(float2(cos(a - mas.w), sin(a - mas.w) * 1.0) / float2(1.65, 1)), 0.01); e = length(d / float2(1.7, 1)); float w = 0.004; float bo = 0.020 * step(0.01, mas.z); c = lerp(c3.rgb * 0 + 0.05, c, smoothstep(R + bo - w, R + bo + w, e)); if (mas.z < 0.01) return c; return lerp(c3.rgb, c, smoothstep(R - w, R + w, e));
}
float3 polvo(float2 uv, float2 q) { float n = nube(q * 1.4 + t * 0.02) * nube(q * 2.2 - t * 0.03 + 4); float3 c = c0.rgb + c1.rgb * n * 0.95 * (1 + 0.3 * bombo); float e = azar(floor(q * 380)); return c + step(0.9965, e) * 0.5 * (0.5 + 0.5 * sin(t * 2 + e * 700)); }
float3 tunel(float2 uv, float2 q) { float r = length(q), a = atan2(q.y, q.x); float3 c = lerp(c2.rgb, c1.rgb, smoothstep(0, 0.42, r)); c = lerp(c, c0.rgb, smoothstep(0.25, 0.95, r)); float s = ruido(float2(a * 26, log(r + 0.02) * 2.2 - t * 1.4)); return c + c2.rgb * pow(s, 5) * 0.55 * smoothstep(0.1, 0.6, r) * (0.6 + bombo); }
float ola(float x, float i) { return 26 * sin(x * (0.0052 - 0.0006 * i) + t * (1.1 + 0.13 * i) + i * 1.9) + 14 * sin(x * (0.011 + 0.0013 * i) - t * (1.6 - 0.2 * i) + i); }
float3 olas(float2 uv, float2 q) { float3 c = lerp(c0.rgb, c1.rgb, smoothstep(-0.5, 0.25, q.y)); float2 s = q - float2(0.33, -0.10); float r = length(s); c = lerp(c + c2.rgb * 0.22 * exp(-max(r - 0.21, 0) * 7), c2.rgb, smoothstep(0.212, 0.210, r)); for (int i = 3; i >= 0; i--) { float y = q.y * 1080 - (185 - i * 50) - ola(q.x * 1080, i) * (1 + 0.35 * bombo); float3 k = lerp(c3.rgb, c1.rgb, i * 0.27) * (1 - 0.25 * smoothstep(0, 480, y)); k += 0.22 * smoothstep(9, 0, y) ; c = lerp(c, k, smoothstep(-1.2, 1.2, y)); } return c; }

float3 dueto(float2 uv, float2 q) {    // un color por lado, y mas luz en el que canta (mas.x izquierda, mas.y derecha)
    float n = nube(q * 1.3 + t * 0.05) - 0.5, k = smoothstep(-0.55, 0.55, q.x * 0.85 + 0.38 * n + 0.16 * sin(q.y * 2.4 + t * 0.25)); float3 c = lerp(c0.rgb, c1.rgb, k); float2 a = q - float2(-0.668, -0.03), b = q - float2(0.668, -0.03); c += c2.rgb * 0.42 * mas.x * (0.8 + 0.4 * bombo) * exp(-dot(a, a) * 5.0) + c3.rgb * 0.36 * mas.y * (0.8 + 0.4 * bombo) * exp(-dot(b, b) * 5.0); return c * (1 - 0.32 * smoothstep(0.45, 1.1, length(q * float2(0.6, 1))));
}

#ifndef MODO
#define MODO 0
#endif
// Un sombreador por escena: con todas en uno, la grafica las calcula todas en cada punto aunque solo se vea una.
float4 PF(float4 pos : SV_Position) : SV_Target {
    float2 uv = pos.xy / res, q = (pos.xy - res * 0.5) / res.y / asp; float3 c;
#if MODO == 0
    c = cartel(uv, q);
#elif MODO == 1
    c = papel(uv, q);
#elif MODO == 2
    c = torre(uv, q);
#elif MODO == 3
    c = una(uv, q);
#elif MODO == 4
    c = caras(uv, q, pos.xy);
#elif MODO == 5
    c = muro(uv, q);
#elif MODO == 6
    c = cintas(uv, q);
#elif MODO == 7
    c = disco(uv, q);
#elif MODO == 8
    c = neon(uv, q);
#elif MODO == 9
    c = caida(uv, q);
#elif MODO == 10
    c = horizonte(uv, q);
#elif MODO == 11
    c = recortes(uv, q);
#elif MODO == 12
    c = cuarto(uv, q, pos.xy);
#elif MODO == 13
    c = c0.rgb;
#elif MODO == 14
    c = lerp(c0.rgb, c1.rgb, saturate((dot(q * 1080, plano.xy) - plano.z) * res.y / 1080 + 0.5));
#elif MODO == 15
    c = mensajes(uv, q);
#elif MODO == 16
    c = comic(uv, q);
#elif MODO == 17
    c = polvo(uv, q);
#elif MODO == 18
    c = tunel(uv, q);
#elif MODO == 19
    c = olas(uv, q);
#else
    c = dueto(uv, q);
#endif
    c += (azar(pos.xy + frac(t)) - 0.5) / 180; return float4(saturate(c), 1) * alfa;
}

struct V { float4 p : SV_Position; float2 l : TEXCOORD0; nointerpolation uint i : TEXCOORD1; };
V VI(uint id : SV_VertexID, uint n : SV_InstanceID) {
    Pieza k = I[n]; if (k.o.w > 4.5) { V z; z.p = float4(2, 2, 2, 1); z.l = 0; z.i = n; return z; } /* datos de la de antes, no se ve */ float2 u = float2(id == 1 || id == 2 || id == 4 ? 1 : 0, id == 2 || id == 4 || id == 5 ? 1 : 0); float2 cre = abs(k.m.xy) * 0.5 + (k.o.w > 3.5 ? 0.06 : 0); u = lerp(-cre, 1 + cre, u); float3 w = k.o.xyz + k.ex.xyz * u.x + k.ey.xyz * u.y; float h = 1 + w.z / F, hm = 1 + (k.o.z + min(0, k.ex.z) + min(0, k.ey.z)) / F; V v; v.l = u; v.i = n;
    if (min(h, hm) < 0.06) { v.p = float4(2, 2, 2, 1); return v; } float s = res.y / 1080 * asp; v.p = float4(w.x * 2 * s / res.x, -w.y * 2 * s / res.y, 0.5 * h, h); return v;
}
float tapa(Pieza k, float2 p, float w) { if (any(p < 0) || any(p > 1)) return 0; float s = T.SampleLevel(S, lerp(k.uv.xy, k.uv.zw, p), 0).r, b = k.m.w, u = 0.5 + min(b, 0); if (b >= 2) return smoothstep(b - 1.5 - w, b - 1.5 + w, s); if (b > 1) return smoothstep(0.5 + 0.26 * (b - 1) - w, 0.5 + 0.26 * (b - 1) + w, s) - smoothstep(0.5 + 0.74 * (b - 1) - w, 0.5 + 0.74 * (b - 1) + w, s); float a = smoothstep(u - w, u + w, s); if (b > 0) a -= smoothstep(0.5 + b - w, 0.5 + b + w, s); return a; }   // m.w: menos de 0, mas gorda; hasta 1, solo el contorno; de 1 a 2, el hilo de en medio del contorno; de 2 en adelante, mas flaca
float barrida(Pieza k, float2 l, float w, float re) { float a = 0; [loop] for (int i = 0; i < 14; i++) a += tapa(k, l + k.m.xy * ((i + re) / 14.0 - 0.5), w + 0.03); return pow(a / 14, 0.8); }   // la letra en movimiento
// Una letra con su canto: la cara y las capas de detras en una sola pieza. Se miran de delante atras y se para en cuanto algo tapa del todo.
float4 canto(V v, Pieza k) {
    Pieza d = I[v.i + 1]; float2 px = fwidth(v.l), tam = float2(4096, 6144) * abs(k.uv.zw - k.uv.xy); float w = min(max(0.55 * max(px.x * tam.x, px.y * tam.y) / 40.0, 0.004), 0.5), al = k.ex.w * alfa; int cap = (int)(d.m.x + 0.5);
    float2 q = (v.p.xy - res * 0.5) / (res.y / 1080 * asp); float4 m = float4(k.ex.xy - q * k.ex.z / F, k.ey.xy - q * k.ey.z / F); float2 r = q * d.o.z / F - d.o.xy, paso = float2(r.x * m.w - r.y * m.z, r.y * m.x - r.x * m.y) / (m.x * m.w - m.y * m.z);   // cuanto se corre la letra en cada capa, vista desde este punto
    // La lamina dice a que distancia esta el borde de la letra (hasta 20 puntos): si en todo el recorrido queda mas lejos de lo que se corren las capas, aqui no hay nada.
    float corre = length(paso * cap * tam) + (w + 0.03) * 40 + 1.5, largo = length(k.m.xy * tam), sobra = 19.5 - corre; if (sobra > 1) { int np = min((int)ceil(largo / (2 * sobra)), 14); np = max(np, 1); float lejos = largo / (2 * np) + corre; bool nada = lejos < 20; [loop] for (int j = 0; j < np && nada; j++) { float2 l = v.l + k.m.xy * ((j + 0.5) / np - 0.5); if (all(l >= 0) && all(l <= 1)) nada = (0.5 - T.SampleLevel(S, lerp(k.uv.xy, k.uv.zw, l), 0).r) * 40 > lejos; } if (nada) return 0; }
    bool mueve = dot(k.m.xy, k.m.xy) >= 1e-5; float re = azar(v.p.xy + frac(t) * 7), a = (mueve ? barrida(k, v.l, w, re) : tapa(k, v.l, w)) * al, queda = 1 - a; float3 c = lerp(k.a.rgb, k.b.rgb, saturate(v.l.y)) * a;
    [loop] for (int z = 1; z <= cap && queda > 0.002; z++) { float2 l = v.l + paso * z; if (mueve) a = barrida(k, l, w, re) * al; else a = tapa(k, l, w) * al; c += queda * a * lerp(lerp(d.a.rgb, k.b.rgb, 0.35 * (1 - z / (float)cap)), d.a.rgb, saturate(l.y)); queda *= 1 - a; }
    return float4(c, 1 - queda);
}
float4 PI(V v) : SV_Target {
    Pieza k = I[v.i]; int tipo = (int)(k.o.w + 0.5); if (tipo == 4) return canto(v, k); float4 col = lerp(k.a, k.b, saturate(v.l.y)); float a = 0; float2 px = fwidth(v.l);
    if (tipo == 0) {   // letra
        float2 tam = float2(4096, 6144) * abs(k.uv.zw - k.uv.xy); float w = max(0.55 * max(px.x * tam.x, px.y * tam.y) / 40.0, 0.004) + k.ey.w; w = min(w, 0.5);
        if (dot(k.m.xy, k.m.xy) < 1e-5) a = tapa(k, v.l, w); else { a = barrida(k, v.l, w, azar(v.p.xy + frac(t) * 7)); }
    } else if (tipo == 1) {   // trazo o caja de puntas redondas: m.w = redondeo
        float2 L = float2(length(k.ex.xyz), length(k.ey.xyz)), c = (v.l - 0.5) * L, r = k.m.w, d = abs(c) - (L * 0.5 - k.uv.x - r); float s = length(max(d, 0)) + min(max(d.x, d.y), 0) - r.x; if (k.uv.y > 0) s = abs(s + k.uv.y * 0.5) - k.uv.y * 0.5; float e = max(length(px * L) * 0.6, 0.35) + k.ey.w; a = smoothstep(e, -e, s);
    } else if (tipo == 3) {   // la portada, en redondo
        float2 L = float2(length(k.ex.xyz), length(k.ey.xyz)); float r = length(v.l - 0.5) * L.x; a = smoothstep(L.x * 0.5, L.x * 0.5 - 1.5, r); col.rgb = P.SampleLevel(S, v.l, 2).rgb;
    } else {   // dibujo: m.w = cuadricula, para deshacerse en pixeles
        float2 p = v.l; if (k.m.w > 1) p = (floor(p * k.m.w) + 0.5) / k.m.w; if (any(p < 0) || any(p > 1)) return 0; float4 e = E.SampleLevel(S, lerp(k.uv.xy, k.uv.zw, p), 0); e.rgb = lerp(e.rgb, dot(e.rgb, float3(0.3, 0.59, 0.11)) * k.a.rgb * 1.5, k.b.r); return e * k.ex.w * alfa;
    }
    if (abs(k.m.z) > 0.5) { float2 w = (v.p.xy - res * 0.5) * 1080 / res.y / asp; a *= saturate((dot(w, plano.xy) - plano.z) * sign(k.m.z) * res.y / 1080 + 0.5); }
    a *= k.ex.w * alfa; return float4(col.rgb * a, a * (1 - k.b.a));
}
