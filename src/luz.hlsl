// La luz del borde. Todo sale de H: el espectro de los ultimos 2 s (fila = 1/120 s; mitad izquierda = canal izquierdo).
cbuffer C : register(b0) {
    float2 res, ori; float t, presencia, grosor, brillo; float bombo, libre, platos, nivel;
    float fila, vel, chispas, esc; float4 pal[5]; float4 mas; // mas.x = hasta donde llega la ventana
};
Texture2D<float> H : register(t0); SamplerState S : register(s0);
static const float PI = 3.14159265;

float4 VS(uint id : SV_VertexID) : SV_Position { float2 u = float2((id << 1) & 2, id & 2); return float4(u * float2(2, -2) + float2(-1, 1), 0, 1); }

float azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float azar3(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float ruido(float3 p) {
    float3 i = floor(p), f = p - i; f = f * f * f * (f * (f * 6 - 15) + 10);
    float4 a = float4(azar3(i), azar3(i + float3(1,0,0)), azar3(i + float3(0,1,0)), azar3(i + float3(1,1,0)));
    float4 b = float4(azar3(i + float3(0,0,1)), azar3(i + float3(1,0,1)), azar3(i + float3(0,1,1)), azar3(i + 1));
    float4 c = lerp(a, b, f.z); float2 d = lerp(c.xz, c.yw, f.x); return lerp(d.x, d.y, f.y);
}
float fbm(float3 p) { return ruido(p) * 0.55 + ruido(p * 2.03 + 7) * 0.28 + ruido(p * 4.1 + 13) * 0.17; }

float canal(float s, float mitad, float v) {   // B-spline cubica entre bandas: sin picos rectos
    float x = clamp(s, 0, 1) * 63, i = floor(x), f = x - i, g = 1 - f;
    float w0 = g * g * g / 6, w1 = (4 - 6 * f * f + 3 * f * f * f) / 6, w3 = f * f * f / 6, w2 = 1 - w0 - w1 - w3;
    float a = i - 1 + w1 / (w0 + w1), b = i + 1 + w3 / (w2 + w3);
    return (w0 + w1) * H.SampleLevel(S, float2((clamp(a, 0, 63) + 0.5) / 128 + mitad, v), 0)
         + (w2 + w3) * H.SampleLevel(S, float2((clamp(b, 0, 63) + 0.5) / 128 + mitad, v), 0);
}
float energia(float s, float lado, float edad) {   // edad en filas; los dos canales se funden en los centros
    float v = (fila - min(edad, 240) + 0.5) / 256, junta = 0.5 * (smoothstep(0.12, 0, s) + smoothstep(0.88, 1, s));
    float der = saturate(lado > 0 ? 1 - junta : junta);
    return lerp(canal(s, 0, v), canal(s, 0.5, v), der);
}

// Donde esta el pixel: s = 0 abajo al centro, 1 arriba al centro; d = hondura desde el borde.
void borde(float2 p, out float s, out float d, out float lado, out float largo) {
    float2 c = res * 0.5; lado = p.x < c.x ? -1 : 1;
    float R = 300 * esc, x = abs(p.x - c.x), dx = c.x - x, yb = res.y - p.y; bool abajo = p.y > c.y; float dy = abajo ? yb : p.y;
    float Lh = c.x - R, Lv = res.y - 2 * R, Lc = R * 1.7; largo = 2 * Lh + Lv + 2 * Lc;
    if (dx < R && dy < R) {
        float2 q = float2(R - dx, R - dy) / R; float a = atan2(q.x, q.y) / (PI / 2);
        d = R * (1 - pow(pow(q.x, 7) + pow(q.y, 7), 1.0 / 7)); s = abajo ? Lh + a * Lc : Lh + Lc + Lv + (1 - a) * Lc;
    } else if (dy < dx) { d = dy; s = abajo ? x : largo - x; }
    else { d = dx; s = Lh + Lc + yb - R; }
    s /= largo; d = max(d, 0);
}
float2 adentro(float2 p) { float2 a = 1 / (float2(min(p.x, res.x - p.x), min(p.y, res.y - p.y)) + 12 * esc); a = a * a * a; return normalize(float2(p.x < res.x * 0.5 ? a.x : -a.x, p.y > res.y * 0.5 ? a.y : -a.y) + 1e-9); }
float zona(float2 p) { float x = abs(p.x / res.x - 0.5) * 2, y = p.y / res.y; int z = (int)mas.y; return z == 1 ? smoothstep(0.55, 0.85, y) : z == 2 ? smoothstep(0.45, 0.15, y) : z == 3 ? smoothstep(0.42, 0.78, x) * smoothstep(0.30, 0.74, abs(y - 0.5) * 2) : z == 4 ? smoothstep(0.72, 0.92, x) : 1; }

float3 lineal(float3 lab) {
    float3 k = float3(lab.x + 0.39633778 * lab.y + 0.21580376 * lab.z, lab.x - 0.10556135 * lab.y - 0.06385417 * lab.z, lab.x - 0.08948418 * lab.y - 1.29148555 * lab.z);
    k = k * k * k; return max(float3(dot(k, float3(4.07674166, -3.30771159, 0.23096993)), dot(k, float3(-1.268438, 2.6097574, -0.3413194)), dot(k, float3(-0.00419609, -0.70341861, 1.7076147))), 0);
}
float3 color(float x) { x = frac(x) * 5; int i = (int)x; float f = smoothstep(0, 1, x - i); return lineal(lerp(pal[i % 5].xyz, pal[(i + 1) % 5].xyz, f)); }

float poten(float x, float y) { return pow(max(x, 0), y); }   // el ruido puede dar -0.0000001 y pow lo vuelve invalido
static float2 gP, gN;   // pixel de la pantalla, y hacia donde es "adentro" (y arriba)
#if ESTILO >= 18 && ESTILO <= 25
#if ESTILO == 18
#define LEJOS 2.3
#elif ESTILO == 19
#define LEJOS 12
#else
#define LEJOS 9.5
#endif
// Dentro de la forma = negativo. p va de -1 a 1, y hacia arriba.
float forma(float2 p, float q) {
#if ESTILO == 18 || ESTILO == 19
    return length(p) - 0.9;                                                                            // burbuja, luciernaga
#elif ESTILO == 20
    p.x = abs(p.x) + 0.55; return max(length(p) - 1.10, -p.y - 0.95);                                   // petalo
#elif ESTILO == 21
    p.x = abs(p.x); p = p * 0.62 + float2(0, 0.52); if (p.x + p.y > 1) { float2 u = p - float2(0.25, 0.75); return (length(u) - 0.35355) * 1.6; } float2 v = p - float2(0, 1); float w = 0.5 * max(p.x + p.y, 0); return sqrt(min(dot(v, v), dot(p - w, p - w))) * sign(p.x - p.y) * 1.6;   // corazon
#elif ESTILO == 22
    float2 h = p - float2(-0.35, -0.62); h = float2(h.x * 0.94 + h.y * 0.34, -h.x * 0.34 + h.y * 0.94); float n = length(h / float2(0.42, 0.30)) - 1, st = max(abs(p.x - 0.02) - 0.06, abs(p.y - 0.12) - 0.76);   // nota
    float2 b = p - float2(0.30, 0.62); b.y += b.x * 0.75; return min(min(n * 0.3, st), max(abs(b.x) - 0.32, abs(b.y) - 0.11));
#elif ESTILO == 23
    p.y /= 0.25 + 0.75 * abs(sin(t * (2 + 3 * q) + q * 30)); return max(abs(p.x) - 0.75, abs(p.y) - 0.42);   // confeti que gira
#elif ESTILO == 24
    float a = atan2(p.x, p.y), k = 6.2832 / 5; a = abs(frac(a / k + 0.5) - 0.5) * k; float2 u = length(p) * float2(cos(a), abs(sin(a))); return dot(u - float2(0.92, 0), normalize(float2(0.42, 0.80)));   // estrella
#else
    float al = 0.30 + 0.70 * abs(sin(t * (5 + 3 * q) + q * 20)); p.x = abs(p.x) / al; float2 a = p - float2(0.46, 0.30), b = p - float2(0.36, -0.40); return min(min(length(a / float2(0.46, 0.52)) - 1, length(b / float2(0.32, 0.36)) - 1) * 0.35, max(abs(p.x) * al - 0.05, abs(p.y) - 0.5));   // mariposa
#endif
}
float3 flotan(float s, float d, float lado, float largo, float tono) {
    float3 L = 0; float2 tg = float2(gN.y, -gN.x);
    [unroll] for (int m = 0; m < 2; m++) {
        float cw = (74 + 44 * m) * esc, ch = (92 + 46 * m) * esc, nx = floor(2 * largo / cw), x = frac(s * lado * 0.5 + 1) * nx, c0 = floor(x);
        [unroll] for (int o = -1; o <= 1; o++) {
            float col = fmod(c0 + o + nx, nx), r = azar(float2(col + 1, m * 17 + 3)), v = (17 + 32 * r) * esc, f0 = floor((d - t * v) / ch);
            [unroll] for (int j = -1; j <= 1; j++) {
                float cel = f0 + j; float2 q = float2(azar(float2(col, cel + m * 31)), azar(float2(cel + 9, col + m * 13))); float hondo = (cel + 0.5 + (q.y - 0.5) * 0.4) * ch + t * v;
                if (hondo < 0) continue; float2 w = tg * (x - c0 - o - 0.5 - (q.x - 0.5) * 0.45 - 0.16 * sin(t * 1.3 + q.x * 40)) * cw + gN * (d - hondo); float tope = (9 + 10 * q.y) * esc * 1.5; [branch] if (dot(w, w) > LEJOS * tope * tope) continue;   // ni en su mayor tamano llega hasta aqui
                float naci = energia(s, lado, min(hondo / v * 120, 170)), viva = smoothstep(0.03, 0.38, naci) * exp(-hondo / (grosor * 1.7)) * smoothstep(0, 14 * esc, hondo) * (0.45 + 0.75 * chispas);
                float tam = (9 + 10 * q.y) * esc * (0.8 + 0.7 * naci), g = (q.x - 0.5) * 1.1 + 0.45 * sin(t * (0.6 + q.y) + q.x * 30); w = float2(w.x * cos(g) - w.y * sin(g), w.x * sin(g) + w.y * cos(g)) / tam;
                float f = forma(w, q.x), rr = dot(w, w); float3 c = color(tono + q.x * 0.55);
#if ESTILO == 18
                float an = exp(-poten(abs(f + 0.06) * 13, 2)); L += (lerp(c, 1, 0.25) * an * 1.0 + c * smoothstep(0.05, -0.8, f) * 0.10 + exp(-dot(w - float2(-0.35, 0.38), w - float2(-0.35, 0.38)) * 42) * 0.9 + c * smoothstep(0.1, -0.3, f) * rr * 0.22) * viva * 1.5;
#elif ESTILO == 19
                float tt = poten(0.5 + 0.5 * sin(t * (1.4 + 2 * q.y) + q.x * 50), 3); L += (lerp(c, 1, 0.5) * exp(-rr * 9) * 2.6 + c * exp(-rr * 0.9) * 0.55) * viva * tt;
#else
                float bo = 1.1 * esc / tam, den = smoothstep(bo, -bo, f); L += (c * den * (0.75 + 0.45 * w.y) + lerp(c, 1, 0.35) * smoothstep(0.16, 0.02, abs(f + 0.07)) * den * 0.55 + c * exp(-rr * 1.1) * 0.16) * viva * 1.35;
#endif
            }
        }
    }
    return L;
}
#endif

// En varios estilos lo caro (el ruido, los colores, el sonido de hace un momento) solo depende de en que punto del borde se esta, no de la hondura.
// Se calcula una vez por cuadro, a lo largo del borde (PREVIO), y aqui se lee: mismo dibujo con una fraccion del trabajo.
#if ESTILO == 0 || ESTILO == 2 || ESTILO == 3 || ESTILO == 8 || ESTILO == 12 || ESTILO == 16
#define CON_PREVIO
static const int NP = 8192; Texture2D<float4> A1 : register(t1); Texture2D<float4> A2 : register(t2);
struct Fila { float4 a, b; };
Fila previo(float s, float lado, int k) {
    float ang = PI * s * lado; float2 giro = float2(cos(ang), sin(ang)); float tono = 0.5 + 0.34 * cos(ang + t * 0.13) + t * 0.012; float fondo = exp(-s * 5) * bombo; Fila f; f.a = 0; f.b = 0;
#if ESTILO == 0
    float ek = energia(s, lado, k * 16), n = fbm(float3(giro * (3.2 + k), t * 0.32 + k * 9)); f.a = float4(color(tono + k * 0.17), grosor * (0.10 + ek * 1.15 + (n - 0.35) * 0.55 * (0.35 + nivel) + fondo * 0.35) * (1 + k * 0.32) + 3 * esc); f.b.x = ek;
#elif ESTILO == 2
    float e = energia(s, lado, 0), w = fbm(float3(giro * 2.6, t * 0.16)), v = ruido(float3(giro * (20 + 9 * w), t * 0.42 + w * 5)), fino = ruido(float3(giro * 74, t * 0.9)); f.a = k == 0 ? float4(color(tono), grosor * (0.35 + 1.7 * e * (0.45 + v) + 0.4 * w)) : float4(color(tono + 0.28), 0); f.b = float4(poten(v, 1.6) * (0.65 + 0.35 * fino), e, 0, 0);
#elif ESTILO == 3
    float ei = energia(saturate(s + (k - 1.5) * 0.012), lado, k * 7), ola = sin(ang * (14 + k * 3) + t * (1.3 + k * 0.4) + k * 1.7) * 0.5 + (ruido(float3(giro * (9 + k * 4), t * 1.1 + k * 5)) - 0.5) * 1.5; f.a = float4(color(tono + k * 0.16), max(grosor * (0.34 + 0.09 * k + ola * (0.07 + 0.75 * ei)), (4 + 2 * k) * esc)); f.b = float4(ei, (0.8 + 1.6 * ei + 0.8 * fondo) * esc, 0, 0);
#elif ESTILO == 8
    float e8 = energia(s, lado, 0), top = 0; [unroll] for (int k8 = 0; k8 < 9; k8++) top = max(top, energia(s, lado, k8 * 9) - k8 * k8 * 0.012); f.a = float4(e8, top, 0, 0);
#elif ESTILO == 12
    float ek = energia((k + 0.5) / 7.5, lado, k * 3), ek0 = energia((k + 0.5) / 7.5, 1, k * 3), am = lerp(ek0, ek, smoothstep(0, 0.12, s) * smoothstep(1, 0.88, s)), nod = 6 + k * 3; f.a = float4(color(tono + k * 0.13), sin(ang * nod) * sin(t * (17 + k * 5.3)) * am * grosor * 0.34); f.b = float4(am, sin(ang * nod), 0, 0);
#elif ESTILO == 16
    float se = floor(t * 11); float3 b16 = float3(giro * (7 + k * 3), se * 1.7 + k * 11); f.a = float4(color(tono + k * 0.1), (ruido(b16) - 0.5) + 0.5 * (ruido(b16 * 2.7) - 0.5) + 0.26 * (ruido(b16 * 7.3) - 0.5)); f.b.x = smoothstep(0.42, 0.62, ruido(float3(giro * 2.2, se * 0.9 + k * 5)));
#endif
    return f;
}
struct Dos { float4 a : SV_Target0; float4 b : SV_Target1; };
Dos PREVIO(float4 pos : SV_Position) { int i = (int)pos.x; Fila f = previo((i % NP) / (NP - 1.0), i < NP ? -1 : 1, (int)pos.y); Dos r; r.a = f.a; r.b = f.b; return r; }
Fila lee(float s, float lado, int k) { float x = saturate(s) * (NP - 1); int i = min((int)x, NP - 2), o = lado > 0 ? NP : 0; x -= i; Fila f; f.a = lerp(A1.Load(int3(o + i, k, 0)), A1.Load(int3(o + i + 1, k, 0)), x); f.b = lerp(A2.Load(int3(o + i, k, 0)), A2.Load(int3(o + i + 1, k, 0)), x); return f; }
#endif

float3 estilo(float s, float d, float lado, float largo) {
    float ang = PI * s * lado; float2 giro = float2(cos(ang), sin(ang)); float tono = 0.5 + 0.34 * cos(ang + t * 0.13) + t * 0.012;
    float3 L = 0; float fondo = exp(-s * 5) * bombo;
#if !(ESTILO == 0 || ESTILO == 2 || ESTILO == 3 || ESTILO == 8 || ESTILO == 12)
    float e = energia(s, lado, 0);
#endif
#if ESTILO == 0  // MAREA: agua luminosa; las capas de atras son el sonido de hace un momento
    float3 c0 = 0; float e = 0; [unroll] for (int k = 2; k >= 0; k--) {
        Fila f = lee(s, lado, k); float ek = f.b.x, alto = f.a.w; if (k == 0) { c0 = f.a.rgb; e = ek; }
        float x = d / alto, dentro = smoothstep(1.02, 0.86, x), filo = exp(-poten((d - alto * 0.93) / (1.7 * esc + alto * 0.018), 2));
        float3 c = f.a.rgb;
        L += c * dentro * (0.10 + 0.34 * poten(saturate(x), 2.2)) * (1 - k * 0.22);          // cuerpo de cristal: mas claro hacia la superficie
        L += lerp(c, 1, 0.12) * filo * (0.35 + ek * 1.5) * (k == 0 ? 1 : 0.42);              // la superficie
        L += c * exp(-max(d - alto, 0) / (grosor * 0.42)) * 0.16 * (0.3 + ek) * (x > 0.9);   // lo que ilumina fuera
    }
    L += c0 * exp(-d / (6 * esc)) * (0.5 + e);
#elif ESTILO == 1  // ECO: cada golpe sale del borde y viaja hacia dentro
    float edad = d / vel, a = energia(s, lado, edad), sube = energia(s, lado, max(edad - 3, 0)) - energia(s, lado, edad + 3);
    float cae = exp(-d / (grosor * 1.9));
    L += color(tono + d / (grosor * 9)) * poten(a, 1.5) * cae * 0.75;
    L += lerp(color(tono + 0.2 + d / (grosor * 9)), 1, 0.4) * poten(saturate(sube * 3.2), 1.6) * cae * 1.5;
    L += color(tono) * exp(-d / (5 * esc)) * (0.7 + 1.4 * e);
#elif ESTILO == 2  // AURORA: cortinas que suben desde el borde
    Fila f0 = lee(s, lado, 0), f1 = lee(s, lado, 1); float alto = f0.a.w, cort = f0.b.x, e = f0.b.y;
    float sube2 = exp(-d / alto) * (1 - exp(-(d + 2) / (grosor * 0.10)));
    L += lerp(f0.a.rgb, f1.a.rgb, saturate(d / (alto * 1.8))) * sube2 * (0.18 + 1.9 * cort) * (0.35 + 1.5 * e);
    L += f0.a.rgb * exp(-d / (grosor * 0.16)) * (0.35 + 0.9 * e);
#elif ESTILO == 3  // FILAMENTO: hilos de plasma trenzados
    [unroll] for (int i = 0; i < 4; i++) {
        Fila f = lee(s, lado, i); float ei = f.b.x, w2 = f.b.y, q = abs(d - f.a.w);
        L += lerp(f.a.rgb, 1, 0.5 * exp(-q / w2)) * (exp(-q * q / (w2 * w2)) * 1.5 + 0.20 * w2 / (q + w2 * 1.5) * exp(-q / (grosor * 0.55))) * (0.4 + 1.6 * ei);
    }
#elif ESTILO == 4  // BRASAS: chispas que nacen con el sonido y conservan la fuerza con que nacieron
    float3 c0 = color(tono); L += c0 * (exp(-d / (4 * esc)) * 0.9 + exp(-d / (grosor * 0.4)) * 0.45) * (0.3 + 1.7 * e);
    [unroll] for (int m = 0; m < 3; m++) {
        float lado2 = (26 + 17 * m) * esc, nx = floor(2 * largo / lado2), x = frac(s * lado * 0.5 + 1) * nx, col0 = floor(x);
        [unroll] for (int o = -1; o <= 1; o++) {
            float col = fmod(col0 + o + nx, nx), r = azar(float2(col + 1, m * 17 + 3)), v2 = (26 + 60 * r) * esc, y = (d - t * v2) / (lado2 * 3.2), cel = floor(y);
            float2 q = float2(azar(float2(col, cel + m * 31)), azar(float2(cel + 9, col + m * 13)));
            float hondo = d - (frac(y) - 0.15 - 0.7 * q.y) * lado2 * 3.2; float2 dist = float2((x - col0 - o - 0.5 - (q.x - 0.5) * 0.7 - 0.2 * sin(t * 2 + q.x * 40)) * lado2, d - hondo); float w3 = (1.2 + 1.9 * q.y) * esc, rr = dot(dist, dist); [branch] if (rr > w3 * w3 * 290) continue; float nacio = energia(s, lado, hondo / v2 * 120), viva = poten(nacio, 1.6) * exp(-hondo / (grosor * (1.1 + r)));
            L += lerp(color(tono + q.x * 0.4), 1, 0.45) * viva * (exp(-rr / (w3 * w3)) * 3.2 + exp(-rr / (w3 * w3 * 22)) * 0.35) * (0.7 + 0.6 * platos) * (0.4 + chispas);
        }
    }
#elif ESTILO == 5  // VITRAL
    float tam = 46 * esc, nx = floor(2 * largo / tam); float2 g = float2(frac(s * lado * 0.5 + 1) * nx, d / tam), base = floor(g); float d1 = 9, d2 = 9; float2 cual = 0, centro = 0;
    [unroll] for (int yy = -1; yy <= 1; yy++) [unroll] for (int xx = -1; xx <= 1; xx++) {
        float2 k = base + float2(xx, yy), id = float2(fmod(k.x + nx, nx), k.y), o2 = 0.5 + 0.38 * sin(t * 0.35 + 6.28 * float2(azar(id + 1.3), azar(id + 8.7))), q = k + o2 - g; float r2 = dot(q, q);
        if (r2 < d1) { d2 = d1; d1 = r2; cual = id; centro = k + o2; } else if (r2 < d2) d2 = r2;
    }
    float sc = abs(frac(centro.x / nx + 0.5) - 0.5) * 2, hd = max(centro.y, 0) * tam, en = energia(sc, lado, hd / vel), plomo = smoothstep(0.02, 0.10, sqrt(d2) - sqrt(d1));
    float cae2 = exp(-hd / (grosor * 0.95)), bisel = 0.55 + 0.45 * smoothstep(0.5, 0.05, sqrt(d1));
    L += color(tono + azar(cual) * 0.45) * plomo * poten(en, 1.35) * cae2 * bisel * 1.9 + lerp(color(tono), 1, 0.5) * (1 - plomo) * poten(en, 2) * cae2 * 0.5;
    L += color(tono) * exp(-d / (5 * esc)) * (0.4 + e);
#elif ESTILO == 6  // NEON: un tubo de cristal con sus tramos; alguno parpadea
    float u6 = s * lado * 0.5 + 0.5, n6 = 22, tr = floor(u6 * n6), en6 = abs(frac(u6 * n6) - 0.5) * 2, par = 1 - 0.65 * step(0.965, azar(float2(floor(t * 13), tr))) * step(0.6, azar(float2(tr, 3)));
    float q6 = abs(d - grosor * 0.42), w6 = 2.6 * esc, tubo = smoothstep(0.985, 0.955, en6), pot = (0.45 + 1.7 * e + 0.5 * fondo) * par; float3 c6 = color(tono + azar(float2(tr, 9)) * 0.12);
    L += (lerp(c6, 1, 0.45) * exp(-q6 * q6 / (w6 * w6)) * 2.2 + c6 * 0.55 * w6 * 2 / (q6 + w6 * 2) * exp(-q6 / (grosor * 0.8))) * tubo * pot + c6 * exp(-d / (grosor * 0.5)) * 0.18 * pot;
#elif ESTILO == 7  // TIRA: focos redondos en cuatro hileras; se encienden tantas como suba la nota
    float a7 = 20 * esc, n7 = floor(2 * largo / a7), x7 = frac(s * lado * 0.5 + 1) * n7, sc7 = abs(frac((floor(x7) + 0.5) / n7 + 0.5) - 0.5) * 2, e7 = energia(sc7, lado, 0), f7 = floor(d / a7);
    float2 q7 = float2(frac(x7) - 0.5, frac(d / a7) - 0.5); float r7 = length(q7), on = smoothstep(f7 * 0.16 + 0.02, f7 * 0.16 + 0.14, e7 + 0.10 * (f7 < 1)) * step(f7, 5.5) * exp(-f7 * 0.12);
    float3 c7 = color(tono + f7 * 0.07); L += lerp(c7, 1, 0.35 * smoothstep(0.3, 0, r7)) * smoothstep(0.40, 0.24, r7) * (0.05 + 1.7 * on) * step(f7, 5.5) + c7 * on * exp(-r7 * r7 * 5) * 0.30;
#elif ESTILO == 8  // BARRAS: ecualizador que crece desde el borde, con el pico que cae despacio
    float a8 = 15 * esc, n8 = floor(2 * largo / a8), x8 = frac(s * lado * 0.5 + 1) * n8, sc8 = abs(frac((floor(x8) + 0.5) / n8 + 0.5) - 0.5) * 2, e8, top; { Fila f = lee(sc8, lado, 0); e8 = f.a.x; top = f.a.y; }
    float h8 = grosor * (0.06 + 2.0 * e8), ph = grosor * (0.06 + 2.0 * top) + 5 * esc, m8 = smoothstep(0.42, 0.34, abs(frac(x8) - 0.5)); float3 c8 = color(tono + d / (grosor * 6));
    L += c8 * m8 * smoothstep(h8 + esc, h8 - esc, d) * (0.45 + 0.9 * d / max(h8, 1)) + lerp(c8, 1, 0.4) * m8 * smoothstep(2.4 * esc, 1.2 * esc, abs(d - ph)) * 1.3 + c8 * exp(-max(d - h8, 0) / (grosor * 0.35)) * 0.12 * (0.3 + e8);
#elif ESTILO == 9  // HUMO
    float2 z9 = float2(fbm(float3(giro * 4, t * 0.13 + d / (grosor * 2.6))), fbm(float3(giro * 4 + 9, t * 0.11 - d / (grosor * 3)))) - 0.5; float n9 = fbm(float3(giro * 5.5 + z9 * 2.6, d / (grosor * 1.25) - t * 0.30 + z9.x * 2));
    float al9 = grosor * (0.7 + 2.1 * e + 0.5 * fondo), den = smoothstep(0.30, 0.78, n9 + 0.30 - 0.42 * d / al9) * exp(-d / (al9 * 1.5)); L += lerp(color(tono), color(tono + 0.3), saturate(n9 * 1.5 - 0.3)) * den * (0.5 + 1.1 * e) + color(tono) * exp(-d / (grosor * 0.18)) * 0.35;
#elif ESTILO == 10 // FUEGO: del color de la portada, no siempre naranja
    float ladeo = (fbm(float3(giro * 5, t * 0.8)) - 0.5) * d / (grosor * 5), na = ruido(float3(cos(ang + ladeo) * 17, sin(ang + ladeo) * 17, d / (150 * esc) - t * 1.5)), nb = fbm(float3(giro * 30 + 5, d / (70 * esc) - t * 2.8)), al10 = grosor * (0.35 + 2.6 * e + 0.6 * fondo) * (0.30 + 1.35 * na), f10 = saturate((1 - d / al10) * (0.75 + 0.75 * nb));
    float3 ho = color(tono); L += ho * smoothstep(0, 0.45, f10) * (0.35 + 0.8 * f10) + color(tono + 0.14) * smoothstep(0.32, 0.75, f10) * 0.9 + lerp(color(tono + 0.14), 1, 0.4) * smoothstep(0.70, 1.0, f10) * 0.7 + ho * exp(-d / (al10 * 0.9 + 1)) * 0.16;
#elif ESTILO == 11 // TINTA en agua
    float3 p11 = float3(giro * 2.6, d / (grosor * 2.2) - t * 0.05); float a11 = fbm(p11 + t * 0.03), b11 = fbm(p11 * 1.7 + a11 * 2.4 + 4), g11 = fbm(p11 * 2.3 + float3(b11, a11, b11) * 3.1), al11 = grosor * (0.65 + 1.9 * e);
    float cu = smoothstep(0, 0.35, g11 * 1.35 - d / al11 * 0.55), ve = poten(1 - abs(2 * frac(g11 * 3.2 + a11) - 1), 7); L += (lerp(color(tono + b11 * 0.6), color(tono + 0.35 + a11 * 0.4), smoothstep(0.35, 0.65, g11)) * (0.32 + 0.5 * e) + color(tono + 0.1) * ve * 0.55 * (0.4 + e)) * cu * exp(-d / (al11 * 1.4));
#elif ESTILO == 12 // CUERDAS: vibran como las de un instrumento, cada una con su parte del sonido
    [unroll] for (int k12 = 0; k12 < 6; k12++) {
        Fila f = lee(s, lado, k12); float am = f.b.x, onda = f.a.w, q12 = abs(d - grosor * (0.18 + 0.20 * k12) - onda), w12 = (1.5 - 0.13 * k12) * esc, estela = exp(-poten((d - grosor * (0.18 + 0.20 * k12)) / (abs(f.b.y) * am * grosor * 0.34 + 1.5 * esc), 2));
        float3 c12 = f.a.rgb; L += lerp(c12, 1, 0.3) * exp(-q12 * q12 / (w12 * w12)) * (0.5 + 1.8 * am) + c12 * estela * (0.05 + 0.42 * am);
    }
#elif ESTILO == 13 // GALAXIA
    float3 p13 = float3(giro * 3, d / (grosor * 2.4) + t * 0.02); float a13 = fbm(p13), b13 = fbm(p13 * 2.2 + a13 * 2), al13 = grosor * (1.0 + 1.6 * e); L += (color(tono) * poten(b13, 2) * 1.5 + color(tono + 0.4) * poten(a13, 3) * 1.6) * exp(-d / al13) * (0.4 + 1.1 * e);
    [unroll] for (int m13 = 0; m13 < 2; m13++) { float c13 = (13 + 12 * m13) * esc; float2 g13 = float2(frac(s * lado * 0.5 + 1) * floor(2 * largo / c13), d / c13), i13 = floor(g13), h13 = float2(azar(i13 + m13 * 7), azar(i13 + 31 + m13)); float2 q13 = (g13 - i13 - 0.2 - 0.6 * h13) * c13; float br = poten(azar(i13 + 77), 5) * (0.5 + 0.5 * sin(t * (1 + 4 * h13.x) + h13.y * 40)); L += lerp(color(tono + h13.x), 1, 0.6) * exp(-dot(q13, q13) / (1.3 * esc * esc * (1 + m13))) * br * 3.2 * exp(-d / (al13 * 1.3)) * (0.6 + platos); }
#elif ESTILO == 14 // RESPIRO: solo resplandor, el mas tranquilo
    float al14 = grosor * (0.16 + 0.55 * nivel + 0.30 * e + 0.16 * bombo); L += color(tono) * exp(-d / al14) * (0.55 + 0.9 * nivel + 0.4 * bombo) + color(tono + 0.3) * exp(-d / (al14 * 2.3)) * 0.22;
#elif ESTILO == 15 // COMETA: tres cabezas redondas que corren por el borde y dejan estela
    [unroll] for (int k15 = 0; k15 < 3; k15++) {
        float dir = k15 == 1 ? -1 : 1, atras = frac(dir * (t * (0.055 + 0.013 * k15) - s * lado * 0.5) + k15 * 0.37), ra = atras > 0.9 ? atras - 1 : atras, dp = ra * 2 * largo, q15 = d - grosor * 0.34 - grosor * 0.10 * sin(ang * 8 + t + k15);
        float cola = ra < 0 ? 0 : exp(-ra * (7.5 - 3 * nivel)), afila = smoothstep(0, grosor * 1.1, dp), w15 = grosor * (0.10 + 0.10 * e) * (0.25 + 0.75 * cola) + 0.6 * esc, rc = grosor * (0.13 + 0.05 * bombo); float3 c15 = color(tono + k15 * 0.22 + max(ra, 0) * 0.4);
        L += c15 * cola * afila * (exp(-q15 * q15 / (w15 * w15)) * 1.1 + exp(-abs(q15) / (w15 * 2.2)) * 0.28) * (0.55 + 1.1 * e) + lerp(c15, 1, 0.55) * exp(-(dp * dp + q15 * q15) / (rc * rc)) * 2.0 + c15 * exp(-sqrt(dp * dp + q15 * q15) / (rc * 2.4)) * 0.7;
        float gr = floor(dp / (11 * esc)), ch = azar(float2(gr + floor(t * 9), k15)), qy = q15 - (azar(float2(gr, k15 + 4)) - 0.5) * w15 * 5; L += lerp(c15, 1, 0.5) * step(0.72, ch) * exp(-(qy * qy + poten(abs((frac(dp / (11 * esc)) - 0.5) * 11 * esc), 2)) / (1.7 * esc * esc)) * cola * afila * 1.5;   // chispas en la estela
    }
    L += color(tono) * exp(-d / (6 * esc)) * (0.25 + 0.6 * e);
#elif ESTILO == 16 // RELAMPAGO: salta con el bombo
    float br16 = bombo * bombo; [unroll] for (int k16 = 0; k16 < 4; k16++) {
        Fila f = lee(s, lado, k16); float of = f.a.w, on16 = f.b.x, q16 = abs(d - grosor * (0.5 + 0.12 * k16 + 1.15 * of)), w16 = (1.6 - 0.3 * k16) * esc;
        L += (lerp(f.a.rgb, 1, 0.55) * exp(-q16 * q16 / (w16 * w16)) * 2.4 + f.a.rgb * w16 * 1.6 / (q16 + w16 * 3) * exp(-q16 / (grosor * 0.6))) * on16 * br16;
    }
    L += color(tono) * (exp(-d / (grosor * 0.5)) * (0.22 + 0.9 * e + 0.5 * br16) + exp(-d / (4 * esc)) * 0.5);
#elif ESTILO == 17 // LLUVIA: cae por la pantalla de verdad y salpica abajo
    [unroll] for (int m17 = 0; m17 < 3; m17++) {
        float c17 = (9 + 6 * m17) * esc, col17 = floor((gP.x + gP.y * 0.05) / c17), r17 = azar(float2(col17, m17 * 5 + 1)), v17 = (520 + 420 * r17) * esc, al17 = (330 + 240 * r17) * esc, y17 = frac((gP.y - t * v17) / al17 + r17 * 7), vez = floor((gP.y - t * v17) / al17 + r17 * 7);
        float gota = smoothstep(0.80, 0.995, y17) * smoothstep(1, 0.995, y17) * step(0.45, azar(float2(col17, vez + m17))), ax = abs(frac((gP.x + gP.y * 0.05) / c17) - 0.5) * c17; L += lerp(color(tono + r17 * 0.3), 1, 0.25) * gota * exp(-ax * ax / (0.8 * esc * esc)) * (0.35 + 1.5 * e) * exp(-d / (grosor * 1.7));
    }
    float cs = 46 * esc, is = floor(gP.x / cs), rs = azar(float2(is, 4)), fs = frac(t * (1.1 + rs) + rs * 9), ns = azar(float2(is, floor(t * (1.1 + rs) + rs * 9))); float2 ps17 = float2(gP.x - (is + 0.2 + 0.6 * ns) * cs, (res.y - gP.y - 5 * esc) * 2.6);
    L += color(tono) * exp(-poten((length(ps17) - fs * 17 * esc) / (1.4 * esc), 2)) * (1 - fs) * 1.3 * (0.4 + e) + color(tono) * exp(-d / (5 * esc)) * (0.3 + 0.7 * e);
#elif ESTILO <= 25 // formas que flotan: nacen con el sonido
    L += color(tono) * (exp(-d / (5 * esc)) * 0.7 + exp(-d / (grosor * 0.5)) * 0.28) * (0.3 + 1.3 * e); L += flotan(s, d, lado, largo, tono);
#elif ESTILO == 26 // NIEVE: cae, y se amontona abajo con los graves
    [unroll] for (int m26 = 0; m26 < 3; m26++) {
        float c26 = (96 - 20 * m26) * esc; float2 g26 = float2(gP.x + sin(t * 0.5 + gP.y * 0.006 + m26) * 16 * esc, gP.y - t * (62 - 13 * m26) * esc) / c26, i26 = floor(g26), h26 = float2(azar(i26 + m26 * 9), azar(i26 + 40 + m26)), q26 = (g26 - i26 - 0.25 - 0.5 * h26) * c26; float r26 = (4.5 + 6.5 * h26.x) * (1 - 0.22 * m26) * esc, aa = atan2(q26.y, q26.x) + t * (h26.y - 0.5), ra = length(q26) / r26, br26 = smoothstep(0.16, 0.05, abs(frac(aa * 6 / 6.2832 + 0.5) - 0.5) * ra) * smoothstep(1, 0.9, ra);
        L += lerp(color(tono + h26.x * 0.3), 1, 0.55) * (br26 * 1.1 + exp(-ra * ra * 1.6) * 0.45) * exp(-d / (grosor * 1.9)) * step(0.35, azar(i26 + 13)) * (0.35 + 0.8 * e + 0.4 * platos);
    }
    float mon = (gP.y > res.y * 0.5) * grosor * (0.10 + 0.55 * energia(s, lado, 6) + 0.16 * ruido(float3(gP.x / (90 * esc), 3, t * 0.05))), y26 = res.y - gP.y; L += lerp(color(tono), 1, 0.45) * smoothstep(mon + 2 * esc, mon - 2 * esc, y26) * (0.35 + 0.5 * y26 / max(mon, 1)) + color(tono) * exp(-d / (6 * esc)) * 0.4;
#else // FUEGOS ARTIFICIALES
    [unroll] for (int k27 = 0; k27 < 9; k27++) {
        float pe = 1.5 + 0.35 * k27, fa = t / pe + k27 * 0.37, id27 = floor(fa), f27 = frac(fa), u27 = azar(float2(id27, k27 + 2)), hd = grosor * (0.9 + 0.9 * azar(float2(k27, id27 + 6))), dx27 = (frac(s * lado * 0.5 - u27 + 0.5) - 0.5) * 2 * largo; float2 q27 = float2(dx27, d - hd + f27 * f27 * grosor * 0.28); [branch] if (dot(q27, q27) > 31 * grosor * grosor) continue;   // demasiado lejos hasta para su resplandor
        float fz = 0.22 + 0.78 * energia(abs(frac(u27 + 0.5) - 0.5) * 2, u27 < 0.5 ? 1 : -1, min(f27 * pe * 120, 200)), R27 = grosor * (0.65 + 1.0 * fz) * (1 - exp(-f27 * 5)), ap = (1 - f27) * (1 - f27) * smoothstep(0.05, 0.3, fz);
        if (dot(q27, q27) < R27 * R27 * 2.2) { float an27 = atan2(q27.y, q27.x), nr = 15 + 4 * k27, sec = (floor(an27 / 6.2832 * nr) + 0.5), a27 = sec / nr * 6.2832, r1 = R27 * (0.65 + 0.35 * azar(float2(sec, id27))); float2 dirr = float2(cos(a27), sin(a27)); float al27 = dot(q27, dirr), pe27 = length(q27 - dirr * clamp(al27, r1 * 0.55, r1)); L += lerp(color(tono + k27 * 0.17 + 0.1 * azar(float2(sec, 5))), 1, 0.35) * (exp(-pe27 * pe27 / (3.2 * esc * esc)) * (0.25 + 0.75 * saturate(al27 / r1)) + exp(-dot(q27 - dirr * r1, q27 - dirr * r1) / (9 * esc * esc)) * 1.4) * ap * 3.6; }
        L += color(tono + k27 * 0.17) * exp(-dot(q27, q27) / (R27 * R27 + 1)) * ap * 0.35;
    }
    L += color(tono) * (exp(-d / (5 * esc)) * 0.7 + exp(-d / (grosor * 0.6)) * 0.22) * (0.3 + 1.2 * e);
#endif
    return L;
}

float4 PS(float4 pos : SV_Position) : SV_Target {
    gP = pos.xy + ori; float zo = zona(gP); if (zo <= 0.002) return 0; gN = adentro(gP); float s, d, lado, largo; borde(gP, s, d, lado, largo);
    if (d > mas.x) return 0;
    
#ifdef PRUEBA_INVALIDOS
    float3 q = estilo(s, d, lado, largo); return any(isnan(q)) || any(isinf(q)) ? 1 : 0;
#endif
    float3 L = estilo(s, d, lado, largo) * brillo * presencia * zo * smoothstep(mas.x, mas.x * (ESTILO == 2 ? 0.05 : 0.4), d);
    float m = max(L.r, max(L.g, L.b)) + 1e-5; float3 c = L * ((1 - exp(-m * 1.35)) / m); c = lerp(c, max(c.r, max(c.g, c.b)), 0.45 * smoothstep(1.6, 5, m)); // guarda el tono: solo lo muy fuerte tira a blanco
    c = c <= 0.0031308 ? 12.92 * c : 1.055 * pow(c, 1 / 2.4) - 0.055;
    float a = saturate(max(c.r, max(c.g, c.b)) * 0.8);
    float g = (azar(pos.xy + frac(t)) - 0.5) / 255; return float4(saturate(c + g * (a > 0.004)), a);   // grano minimo: sin escalones en el degradado
}
