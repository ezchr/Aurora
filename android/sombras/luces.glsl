// Hecho con convierte.mjs a partir de los sombreadores de Aureola para Windows.
float sat(float x) { return clamp(x, 0.0, 1.0); } vec3 sat(vec3 x) { return clamp(x, 0.0, 1.0); }
float mezcla(float a, float b, float k) { return a + (b - a) * k; } vec2 mezcla(vec2 a, vec2 b, vec2 k) { return a + (b - a) * k; } vec2 mezcla(vec2 a, vec2 b, float k) { return a + (b - a) * k; } vec3 mezcla(vec3 a, vec3 b, float k) { return a + (b - a) * k; } vec3 mezcla(vec3 a, float b, float k) { return a + (vec3(b) - a) * k; } vec3 mezcla(float a, vec3 b, float k) { return vec3(a) + (b - vec3(a)) * k; } vec4 mezcla(vec4 a, vec4 b, float k) { return a + (b - a) * k; }
float ss(float a, float b, float x) { x = clamp((x - a) / (b - a), 0.0, 1.0); return x * x * (3.0 - 2.0 * x); }   // el de serie no vale si a > b
float resto(float a, float b) { return a - b * trunc(a / b); }
float pote(float a, float b) { return pow(max(a, 0.0), b); } vec3 pote(vec3 a, float b) { return pow(max(a, vec3(0.0)), vec3(b)); }
const float PI = 3.14159265;
float azar(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float azar3(vec3 p) { p = fract(p * 0.1031); p += dot(p, p.zyx + 31.32); return fract((p.x + p.y) * p.z); }
float ruido(vec3 p) {
    vec3 i = floor(p), f = p - i; f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec4 a = vec4(azar3(i), azar3(i + vec3(1.0,0.0,0.0)), azar3(i + vec3(0.0,1.0,0.0)), azar3(i + vec3(1.0,1.0,0.0)));
    vec4 b = vec4(azar3(i + vec3(0.0,0.0,1.0)), azar3(i + vec3(1.0,0.0,1.0)), azar3(i + vec3(0.0,1.0,1.0)), azar3(i + 1.0));
    vec4 c = mezcla(a, b, f.z); vec2 d = mezcla(c.xz, c.yw, f.x); return mezcla(d.x, d.y, f.y);
}
float fbm(vec3 p) { return ruido(p) * 0.55 + ruido(p * 2.03 + 7.0) * 0.28 + ruido(p * 4.1 + 13.0) * 0.17; }

float canal(float s, float mitad, float v) {   // B-spline cubica entre bandas: sin picos rectos
    float x = clamp(s, 0.0, 1.0) * 63.0, i = floor(x), f = x - i, g = 1.0 - f;
    float w0 = g * g * g / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, w3 = f * f * f / 6.0, w2 = 1.0 - w0 - w1 - w3;
    float a = i - 1.0 + w1 / (w0 + w1), b = i + 1.0 + w3 / (w2 + w3);
    return (w0 + w1) * texture(H, vec2((clamp(a, 0.0, 63.0) + 0.5) / 128.0 + mitad, v)).r
         + (w2 + w3) * texture(H, vec2((clamp(b, 0.0, 63.0) + 0.5) / 128.0 + mitad, v)).r;
}
float energia(float s, float lado, float edad) {   // edad en filas; los dos canales se funden en los centros
    float v = (fila - min(edad, 240.0) + 0.5) / 256.0, junta = 0.5 * (ss(0.12, 0.0, s) + ss(0.88, 1.0, s));
    float der = sat(lado > 0.0 ? 1.0 - junta : junta);
    return mezcla(canal(s, 0.0, v), canal(s, 0.5, v), der);
}

//BORDE
vec2 adentro(vec2 p) { vec2 a = 1.0 / (vec2(min(p.x, res.x - p.x), min(p.y, res.y - p.y)) + 12.0 * esc); a = a * a * a; return normalize(vec2(p.x < res.x * 0.5 ? a.x : -a.x, p.y > res.y * 0.5 ? a.y : -a.y) + 1e-9); }
vec3 lineal(vec3 lab) {
    vec3 k = vec3(lab.x + 0.39633778 * lab.y + 0.21580376 * lab.z, lab.x - 0.10556135 * lab.y - 0.06385417 * lab.z, lab.x - 0.08948418 * lab.y - 1.29148555 * lab.z);
    k = k * k * k; return max(vec3(dot(k, vec3(4.07674166, -3.30771159, 0.23096993)), dot(k, vec3(-1.268438, 2.6097574, -0.3413194)), dot(k, vec3(-0.00419609, -0.70341861, 1.7076147))), 0.0);
}
vec3 color(float x) { x = fract(x) * 5.0; return lineal(tinte(x)); }

float poten(float x, float y) { return pote(max(x, 0.0), y); }   // el ruido puede dar -0.0000001 y pote lo vuelve invalido
vec2 gP, gN;   // pixel de la pantalla, y hacia donde es "adentro" (y arriba)
#if ESTILO >= 18 && ESTILO <= 25
// Dentro de la forma = negativo. p va de -1.0 a 1.0, y hacia arriba.
float forma(vec2 p, float q) {
#if ESTILO == 18 || ESTILO == 19
    return length(p) - 0.9;                                                                            // burbuja, luciernaga
#elif ESTILO == 20
    p.x = abs(p.x) + 0.55; return max(length(p) - 1.10, -p.y - 0.95);                                   // petalo
#elif ESTILO == 21
    p.x = abs(p.x); p = p * 0.62 + vec2(0.0, 0.52); if (p.x + p.y > 1.0) { vec2 u = p - vec2(0.25, 0.75); return (length(u) - 0.35355) * 1.6; } vec2 v = p - vec2(0.0, 1.0); float w = 0.5 * max(p.x + p.y, 0.0); return sqrt(min(dot(v, v), dot(p - w, p - w))) * sign(p.x - p.y) * 1.6;   // corazon
#elif ESTILO == 22
    vec2 h = p - vec2(-0.35, -0.62); h = vec2(h.x * 0.94 + h.y * 0.34, -h.x * 0.34 + h.y * 0.94); float n = length(h / vec2(0.42, 0.30)) - 1.0, st = max(abs(p.x - 0.02) - 0.06, abs(p.y - 0.12) - 0.76);   // nota
    vec2 b = p - vec2(0.30, 0.62); b.y += b.x * 0.75; return min(min(n * 0.3, st), max(abs(b.x) - 0.32, abs(b.y) - 0.11));
#elif ESTILO == 23
    p.y /= 0.25 + 0.75 * abs(sin(t * (2.0 + 3.0 * q) + q * 30.0)); return max(abs(p.x) - 0.75, abs(p.y) - 0.42);   // confeti que gira
#elif ESTILO == 24
    float a = atan(p.x, p.y), k = 6.2832 / 5.0; a = abs(fract(a / k + 0.5) - 0.5) * k; vec2 u = length(p) * vec2(cos(a), abs(sin(a))); return dot(u - vec2(0.92, 0.0), normalize(vec2(0.42, 0.80)));   // estrella
#else
    float al = 0.30 + 0.70 * abs(sin(t * (5.0 + 3.0 * q) + q * 20.0)); p.x = abs(p.x) / al; vec2 a = p - vec2(0.46, 0.30), b = p - vec2(0.36, -0.40); return min(min(length(a / vec2(0.46, 0.52)) - 1.0, length(b / vec2(0.32, 0.36)) - 1.0) * 0.35, max(abs(p.x) * al - 0.05, abs(p.y) - 0.5));   // mariposa
#endif
}
vec3 flotan(float s, float d, float lado, float largo, float tono) {
    vec3 L = vec3(0.0); vec2 tg = vec2(gN.y, -gN.x);
    for (int m_ = 0; m_ < 2; m_++) { float m = float(m_);
        float cw = (74.0 + 44.0 * m) * esc, ch = (92.0 + 46.0 * m) * esc, nx = floor(2.0 * largo / cw), x = fract(s * lado * 0.5 + 1.0) * nx, c0 = floor(x);
        for (int o_ = -1; o_ <= 1; o_++) { float o = float(o_);
            float col = resto(c0 + o + nx, nx), r = azar(vec2(col + 1.0, m * 17.0 + 3.0)), v = (17.0 + 32.0 * r) * esc, f0 = floor((d - t * v) / ch);
            for (int j_ = -1; j_ <= 1; j_++) { float j = float(j_);
                float cel = f0 + j; vec2 q = vec2(azar(vec2(col, cel + m * 31.0)), azar(vec2(cel + 9.0, col + m * 13.0))); float hondo = (cel + 0.5 + (q.y - 0.5) * 0.4) * ch + t * v;
                if (hondo < 0.0) continue; float naci = energia(s, lado, min(hondo / v * 120.0, 170.0)), viva = ss(0.03, 0.38, naci) * exp(-hondo / (grosor * 1.7)) * ss(0.0, 14.0 * esc, hondo) * (0.45 + 0.75 * chispas);
                vec2 w = tg * (x - c0 - o - 0.5 - (q.x - 0.5) * 0.45 - 0.16 * sin(t * 1.3 + q.x * 40.0)) * cw + gN * (d - hondo); float tam = (9.0 + 10.0 * q.y) * esc * (0.8 + 0.7 * naci), g = (q.x - 0.5) * 1.1 + 0.45 * sin(t * (0.6 + q.y) + q.x * 30.0); w = vec2(w.x * cos(g) - w.y * sin(g), w.x * sin(g) + w.y * cos(g)) / tam;
                float f = forma(w, q.x), rr = dot(w, w); vec3 c = color(tono + q.x * 0.55);
#if ESTILO == 18
                float an = exp(-poten(abs(f + 0.06) * 13.0, 2.0)); L += (mezcla(c, 1.0, 0.25) * an * 1.0 + c * ss(0.05, -0.8, f) * 0.10 + exp(-dot(w - vec2(-0.35, 0.38), w - vec2(-0.35, 0.38)) * 42.0) * 0.9 + c * ss(0.1, -0.3, f) * rr * 0.22) * viva * 1.5;
#elif ESTILO == 19
                float tt = poten(0.5 + 0.5 * sin(t * (1.4 + 2.0 * q.y) + q.x * 50.0), 3.0); L += (mezcla(c, 1.0, 0.5) * exp(-rr * 9.0) * 2.6 + c * exp(-rr * 0.9) * 0.55) * viva * tt;
#else
                float bo = 1.1 * esc / tam, den = ss(bo, -bo, f); L += (c * den * (0.75 + 0.45 * w.y) + mezcla(c, 1.0, 0.35) * ss(0.16, 0.02, abs(f + 0.07)) * den * 0.55 + c * exp(-rr * 1.1) * 0.16) * viva * 1.35;
#endif
            }
        }
    }
    return L;
}
#endif

vec3 estilo(float s, float d, float lado, float largo) {
    float ang = PI * s * lado; vec2 giro = vec2(cos(ang), sin(ang)); float tono = 0.5 + 0.34 * cos(ang + t * 0.13) + t * 0.012;
    float e = energia(s, lado, 0.0); vec3 L = vec3(0.0); float fondo = exp(-s * 5.0) * bombo;
#if ESTILO == 0  // MAREA: agua luminosa; las capas de atras son el sonido de hace un momento
    for (int k_ = 2; k_ >= 0; k_--) { float k = float(k_);
        float ek = energia(s, lado, k * 16.0), n = fbm(vec3(giro * (3.2 + k), t * 0.32 + k * 9.0));
        float alto = grosor * (0.10 + ek * 1.15 + (n - 0.35) * 0.55 * (0.35 + nivel) + fondo * 0.35) * (1.0 + k * 0.32) + 3.0 * esc;
        float x = d / alto, dentro = ss(1.02, 0.86, x), filo = exp(-poten((d - alto * 0.93) / (1.7 * esc + alto * 0.018), 2.0));
        vec3 c = color(tono + k * 0.17);
        L += c * dentro * (0.10 + 0.34 * poten(sat(x), 2.2)) * (1.0 - k * 0.22);          // cuerpo de cristal: mas claro hacia la superficie
        L += mezcla(c, 1.0, 0.12) * filo * (0.35 + ek * 1.5) * (k == 0.0 ? 1.0 : 0.42);              // la superficie
        L += c * exp(-max(d - alto, 0.0) / (grosor * 0.42)) * 0.16 * (0.3 + ek) * step(0.9, x);   // lo que ilumina fuera
    }
    L += color(tono) * exp(-d / (6.0 * esc)) * (0.5 + e);
#elif ESTILO == 1  // ECO: cada golpe sale del borde y viaja hacia dentro
    float edad = d / vel, a = energia(s, lado, edad), sube = energia(s, lado, max(edad - 3.0, 0.0)) - energia(s, lado, edad + 3.0);
    float cae = exp(-d / (grosor * 1.9));
    L += color(tono + d / (grosor * 9.0)) * poten(a, 1.5) * cae * 0.75;
    L += mezcla(color(tono + 0.2 + d / (grosor * 9.0)), 1.0, 0.4) * poten(sat(sube * 3.2), 1.6) * cae * 1.5;
    L += color(tono) * exp(-d / (5.0 * esc)) * (0.7 + 1.4 * e);
#elif ESTILO == 2  // AURORA: cortinas que suben desde el borde
    float w = fbm(vec3(giro * 2.6, t * 0.16)), v = ruido(vec3(giro * (20.0 + 9.0 * w), t * 0.42 + w * 5.0)), fino = ruido(vec3(giro * 74.0, t * 0.9));
    float alto = grosor * (0.35 + 1.7 * e * (0.45 + v) + 0.4 * w), cort = poten(v, 1.6) * (0.65 + 0.35 * fino);
    float sube2 = exp(-d / alto) * (1.0 - exp(-(d + 2.0) / (grosor * 0.10)));
    L += mezcla(color(tono), color(tono + 0.28), sat(d / (alto * 1.8))) * sube2 * (0.18 + 1.9 * cort) * (0.35 + 1.5 * e);
    L += color(tono) * exp(-d / (grosor * 0.16)) * (0.35 + 0.9 * e);
#elif ESTILO == 3  // FILAMENTO: hilos de plasma trenzados
    for (int i_ = 0; i_ < 4; i_++) { float i = float(i_);
        float ei = energia(sat(s + (i - 1.5) * 0.012), lado, i * 7.0), fase = i * 1.7;
        float ola = sin(ang * (14.0 + i * 3.0) + t * (1.3 + i * 0.4) + fase) * 0.5 + (ruido(vec3(giro * (9.0 + i * 4.0), t * 1.1 + i * 5.0)) - 0.5) * 1.5;
        float sitio = max(grosor * (0.34 + 0.09 * i + ola * (0.07 + 0.75 * ei)), (4.0 + 2.0 * i) * esc), w2 = (0.8 + 1.6 * ei + 0.8 * fondo) * esc, q = abs(d - sitio);
        L += mezcla(color(tono + i * 0.16), 1.0, 0.5 * exp(-q / w2)) * (exp(-q * q / (w2 * w2)) * 1.5 + 0.20 * w2 / (q + w2 * 1.5) * exp(-q / (grosor * 0.55))) * (0.4 + 1.6 * ei);
    }
#elif ESTILO == 4  // BRASAS: chispas que nacen con el sonido y conservan la fuerza con que nacieron
    vec3 c0 = color(tono); L += c0 * (exp(-d / (4.0 * esc)) * 0.9 + exp(-d / (grosor * 0.4)) * 0.45) * (0.3 + 1.7 * e);
    for (int m_ = 0; m_ < 3; m_++) { float m = float(m_);
        float lado2 = (26.0 + 17.0 * m) * esc, nx = floor(2.0 * largo / lado2), x = fract(s * lado * 0.5 + 1.0) * nx, col0 = floor(x);
        for (int o_ = -1; o_ <= 1; o_++) { float o = float(o_);
            float col = resto(col0 + o + nx, nx), r = azar(vec2(col + 1.0, m * 17.0 + 3.0)), v2 = (26.0 + 60.0 * r) * esc, y = (d - t * v2) / (lado2 * 3.2), cel = floor(y);
            vec2 q = vec2(azar(vec2(col, cel + m * 31.0)), azar(vec2(cel + 9.0, col + m * 13.0)));
            float hondo = d - (fract(y) - 0.15 - 0.7 * q.y) * lado2 * 3.2, nacio = energia(s, lado, hondo / v2 * 120.0), viva = poten(nacio, 1.6) * exp(-hondo / (grosor * (1.1 + r)));
            vec2 dist = vec2((x - col0 - o - 0.5 - (q.x - 0.5) * 0.7 - 0.2 * sin(t * 2.0 + q.x * 40.0)) * lado2, d - hondo); float w3 = (1.2 + 1.9 * q.y) * esc, rr = dot(dist, dist);
            L += mezcla(color(tono + q.x * 0.4), 1.0, 0.45) * viva * (exp(-rr / (w3 * w3)) * 3.2 + exp(-rr / (w3 * w3 * 22.0)) * 0.35) * (0.7 + 0.6 * platos) * (0.4 + chispas);
        }
    }
#elif ESTILO == 5  // VITRAL
    float tam = 46.0 * esc, nx = floor(2.0 * largo / tam); vec2 g = vec2(fract(s * lado * 0.5 + 1.0) * nx, d / tam), base = floor(g); float d1 = 9.0, d2 = 9.0; vec2 cual = vec2(0.0,0.0), centro = vec2(0.0,0.0);
    for (int yy_ = -1; yy_ <= 1; yy_++) { float yy = float(yy_);for (int xx_ = -1; xx_ <= 1; xx_++) { float xx = float(xx_);
        vec2 k = base + vec2(xx, yy), id = vec2(resto(k.x + nx, nx), k.y), o2 = 0.5 + 0.38 * sin(t * 0.35 + 6.28 * vec2(azar(id + 1.3), azar(id + 8.7))), q = k + o2 - g; float r2 = dot(q, q);
        if (r2 < d1) { d2 = d1; d1 = r2; cual = id; centro = k + o2; } else if (r2 < d2) d2 = r2;
    } }
    float sc = abs(fract(centro.x / nx + 0.5) - 0.5) * 2.0, hd = max(centro.y, 0.0) * tam, en = energia(sc, lado, hd / vel), plomo = ss(0.02, 0.10, sqrt(d2) - sqrt(d1));
    float cae2 = exp(-hd / (grosor * 0.95)), bisel = 0.55 + 0.45 * ss(0.5, 0.05, sqrt(d1));
    L += color(tono + azar(cual) * 0.45) * plomo * poten(en, 1.35) * cae2 * bisel * 1.9 + mezcla(color(tono), 1.0, 0.5) * (1.0 - plomo) * poten(en, 2.0) * cae2 * 0.5;
    L += color(tono) * exp(-d / (5.0 * esc)) * (0.4 + e);
#elif ESTILO == 6  // NEON: un tubo de cristal con sus tramos; alguno parpadea
    float u6 = s * lado * 0.5 + 0.5, n6 = 22.0, tr = floor(u6 * n6), en6 = abs(fract(u6 * n6) - 0.5) * 2.0, par = 1.0 - 0.65 * step(0.965, azar(vec2(floor(t * 13.0), tr))) * step(0.6, azar(vec2(tr, 3.0)));
    float q6 = abs(d - grosor * 0.42), w6 = 2.6 * esc, tubo = ss(0.985, 0.955, en6), pot = (0.45 + 1.7 * e + 0.5 * fondo) * par; vec3 c6 = color(tono + azar(vec2(tr, 9.0)) * 0.12);
    L += (mezcla(c6, 1.0, 0.45) * exp(-q6 * q6 / (w6 * w6)) * 2.2 + c6 * 0.55 * w6 * 2.0 / (q6 + w6 * 2.0) * exp(-q6 / (grosor * 0.8))) * tubo * pot + c6 * exp(-d / (grosor * 0.5)) * 0.18 * pot;
#elif ESTILO == 7  // TIRA: focos redondos en cuatro hileras; se encienden tantas como suba la nota
    float a7 = 20.0 * esc, n7 = floor(2.0 * largo / a7), x7 = fract(s * lado * 0.5 + 1.0) * n7, sc7 = abs(fract((floor(x7) + 0.5) / n7 + 0.5) - 0.5) * 2.0, e7 = energia(sc7, lado, 0.0), f7 = floor(d / a7);
    vec2 q7 = vec2(fract(x7) - 0.5, fract(d / a7) - 0.5); float r7 = length(q7), on = ss(f7 * 0.16 + 0.02, f7 * 0.16 + 0.14, e7 + 0.10 * step(f7, 0.5)) * step(f7, 5.5) * exp(-f7 * 0.12);
    vec3 c7 = color(tono + f7 * 0.07); L += mezcla(c7, 1.0, 0.35 * ss(0.3, 0.0, r7)) * ss(0.40, 0.24, r7) * (0.05 + 1.7 * on) * step(f7, 5.5) + c7 * on * exp(-r7 * r7 * 5.0) * 0.30;
#elif ESTILO == 8  // BARRAS: ecualizador que crece desde el borde, con el pico que cae despacio
    float a8 = 15.0 * esc, n8 = floor(2.0 * largo / a8), x8 = fract(s * lado * 0.5 + 1.0) * n8, sc8 = abs(fract((floor(x8) + 0.5) / n8 + 0.5) - 0.5) * 2.0, e8 = energia(sc8, lado, 0.0), top = 0.0;
    for (int k8_ = 0; k8_ < 9; k8_++) { float k8 = float(k8_);top = max(top, energia(sc8, lado, k8 * 9.0) - k8 * k8 * 0.012); }
    float h8 = grosor * (0.06 + 2.0 * e8), ph = grosor * (0.06 + 2.0 * top) + 5.0 * esc, m8 = ss(0.42, 0.34, abs(fract(x8) - 0.5)); vec3 c8 = color(tono + d / (grosor * 6.0));
    L += c8 * m8 * ss(h8 + esc, h8 - esc, d) * (0.45 + 0.9 * d / max(h8, 1.0)) + mezcla(c8, 1.0, 0.4) * m8 * ss(2.4 * esc, 1.2 * esc, abs(d - ph)) * 1.3 + c8 * exp(-max(d - h8, 0.0) / (grosor * 0.35)) * 0.12 * (0.3 + e8);
#elif ESTILO == 9  // HUMO
    vec2 z9 = vec2(fbm(vec3(giro * 4.0, t * 0.13 + d / (grosor * 2.6))), fbm(vec3(giro * 4.0 + 9.0, t * 0.11 - d / (grosor * 3.0)))) - 0.5; float n9 = fbm(vec3(giro * 5.5 + z9 * 2.6, d / (grosor * 1.25) - t * 0.30 + z9.x * 2.0));
    float al9 = grosor * (0.7 + 2.1 * e + 0.5 * fondo), den = ss(0.30, 0.78, n9 + 0.30 - 0.42 * d / al9) * exp(-d / (al9 * 1.5)); L += mezcla(color(tono), color(tono + 0.3), sat(n9 * 1.5 - 0.3)) * den * (0.5 + 1.1 * e) + color(tono) * exp(-d / (grosor * 0.18)) * 0.35;
#elif ESTILO == 10 // FUEGO: del color de la portada, no siempre naranja
    float ladeo = (fbm(vec3(giro * 5.0, t * 0.8)) - 0.5) * d / (grosor * 5.0), na = ruido(vec3(cos(ang + ladeo) * 17.0, sin(ang + ladeo) * 17.0, d / (150.0 * esc) - t * 1.5)), nb = fbm(vec3(giro * 30.0 + 5.0, d / (70.0 * esc) - t * 2.8)), al10 = grosor * (0.35 + 2.6 * e + 0.6 * fondo) * (0.30 + 1.35 * na), f10 = sat((1.0 - d / al10) * (0.75 + 0.75 * nb));
    vec3 ho = color(tono); L += ho * ss(0.0, 0.45, f10) * (0.35 + 0.8 * f10) + color(tono + 0.14) * ss(0.32, 0.75, f10) * 0.9 + mezcla(color(tono + 0.14), 1.0, 0.4) * ss(0.70, 1.0, f10) * 0.7 + ho * exp(-d / (al10 * 0.9 + 1.0)) * 0.16;
#elif ESTILO == 11 // TINTA en agua
    vec3 p11 = vec3(giro * 2.6, d / (grosor * 2.2) - t * 0.05); float a11 = fbm(p11 + t * 0.03), b11 = fbm(p11 * 1.7 + a11 * 2.4 + 4.0), g11 = fbm(p11 * 2.3 + vec3(b11, a11, b11) * 3.1), al11 = grosor * (0.65 + 1.9 * e);
    float cu = ss(0.0, 0.35, g11 * 1.35 - d / al11 * 0.55), ve = poten(1.0 - abs(2.0 * fract(g11 * 3.2 + a11) - 1.0), 7.0); L += (mezcla(color(tono + b11 * 0.6), color(tono + 0.35 + a11 * 0.4), ss(0.35, 0.65, g11)) * (0.32 + 0.5 * e) + color(tono + 0.1) * ve * 0.55 * (0.4 + e)) * cu * exp(-d / (al11 * 1.4));
#elif ESTILO == 12 // CUERDAS: vibran como las de un instrumento, cada una con su parte del sonido
    for (int k12_ = 0; k12_ < 6; k12_++) { float k12 = float(k12_);
        float ek = energia((k12 + 0.5) / 7.5, lado, k12 * 3.0), ek0 = energia((k12 + 0.5) / 7.5, 1.0, k12 * 3.0), am = mezcla(ek0, ek, ss(0.0, 0.12, s) * ss(1.0, 0.88, s)), nod = 6.0 + k12 * 3.0;
        float onda = sin(ang * nod) * sin(t * (17.0 + k12 * 5.3)) * am * grosor * 0.34, q12 = abs(d - grosor * (0.18 + 0.20 * k12) - onda), w12 = (1.5 - 0.13 * k12) * esc, estela = exp(-poten((d - grosor * (0.18 + 0.20 * k12)) / (abs(sin(ang * nod)) * am * grosor * 0.34 + 1.5 * esc), 2.0));
        vec3 c12 = color(tono + k12 * 0.13); L += mezcla(c12, 1.0, 0.3) * exp(-q12 * q12 / (w12 * w12)) * (0.5 + 1.8 * am) + c12 * estela * (0.05 + 0.42 * am);
    }
#elif ESTILO == 13 // GALAXIA
    vec3 p13 = vec3(giro * 3.0, d / (grosor * 2.4) + t * 0.02); float a13 = fbm(p13), b13 = fbm(p13 * 2.2 + a13 * 2.0), al13 = grosor * (1.0 + 1.6 * e); L += (color(tono) * poten(b13, 2.0) * 1.5 + color(tono + 0.4) * poten(a13, 3.0) * 1.6) * exp(-d / al13) * (0.4 + 1.1 * e);
    for (int m13_ = 0; m13_ < 2; m13_++) { float m13 = float(m13_); float c13 = (13.0 + 12.0 * m13) * esc; vec2 g13 = vec2(fract(s * lado * 0.5 + 1.0) * floor(2.0 * largo / c13), d / c13), i13 = floor(g13), h13 = vec2(azar(i13 + m13 * 7.0), azar(i13 + 31.0 + m13)); vec2 q13 = (g13 - i13 - 0.2 - 0.6 * h13) * c13; float br = poten(azar(i13 + 77.0), 5.0) * (0.5 + 0.5 * sin(t * (1.0 + 4.0 * h13.x) + h13.y * 40.0)); L += mezcla(color(tono + h13.x), 1.0, 0.6) * exp(-dot(q13, q13) / (1.3 * esc * esc * (1.0 + m13))) * br * 3.2 * exp(-d / (al13 * 1.3)) * (0.6 + platos); }
#elif ESTILO == 14 // RESPIRO: solo resplandor, el mas tranquilo
    float al14 = grosor * (0.16 + 0.55 * nivel + 0.30 * e + 0.16 * bombo); L += color(tono) * exp(-d / al14) * (0.55 + 0.9 * nivel + 0.4 * bombo) + color(tono + 0.3) * exp(-d / (al14 * 2.3)) * 0.22;
#elif ESTILO == 15 // COMETA: tres cabezas redondas que corren por el borde y dejan estela
    for (int k15_ = 0; k15_ < 3; k15_++) { float k15 = float(k15_);
        float dir = k15 == 1.0 ? -1.0 : 1.0, atras = fract(dir * (t * (0.055 + 0.013 * k15) - s * lado * 0.5) + k15 * 0.37), ra = atras > 0.9 ? atras - 1.0 : atras, dp = ra * 2.0 * largo, q15 = d - grosor * 0.34 - grosor * 0.10 * sin(ang * 8.0 + t + k15);
        float cola = ra < 0.0 ? 0.0 : exp(-ra * (7.5 - 3.0 * nivel)), afila = ss(0.0, grosor * 1.1, dp), w15 = grosor * (0.10 + 0.10 * e) * (0.25 + 0.75 * cola) + 0.6 * esc, rc = grosor * (0.13 + 0.05 * bombo); vec3 c15 = color(tono + k15 * 0.22 + max(ra, 0.0) * 0.4);
        L += c15 * cola * afila * (exp(-q15 * q15 / (w15 * w15)) * 1.1 + exp(-abs(q15) / (w15 * 2.2)) * 0.28) * (0.55 + 1.1 * e) + mezcla(c15, 1.0, 0.55) * exp(-(dp * dp + q15 * q15) / (rc * rc)) * 2.0 + c15 * exp(-sqrt(dp * dp + q15 * q15) / (rc * 2.4)) * 0.7;
        float gr = floor(dp / (11.0 * esc)), ch = azar(vec2(gr + floor(t * 9.0), k15)), qy = q15 - (azar(vec2(gr, k15 + 4.0)) - 0.5) * w15 * 5.0; L += mezcla(c15, 1.0, 0.5) * step(0.72, ch) * exp(-(qy * qy + poten(abs((fract(dp / (11.0 * esc)) - 0.5) * 11.0 * esc), 2.0)) / (1.7 * esc * esc)) * cola * afila * 1.5;   // chispas en la estela
    }
    L += color(tono) * exp(-d / (6.0 * esc)) * (0.25 + 0.6 * e);
#elif ESTILO == 16 // RELAMPAGO: salta con el bombo
    float se = floor(t * 11.0), br16 = bombo * bombo; for (int k16_ = 0; k16_ < 4; k16_++) { float k16 = float(k16_);
        vec3 b16 = vec3(giro * (7.0 + k16 * 3.0), se * 1.7 + k16 * 11.0); float of = (ruido(b16) - 0.5) + 0.5 * (ruido(b16 * 2.7) - 0.5) + 0.26 * (ruido(b16 * 7.3) - 0.5), on16 = ss(0.42, 0.62, ruido(vec3(giro * 2.2, se * 0.9 + k16 * 5.0))), q16 = abs(d - grosor * (0.5 + 0.12 * k16 + 1.15 * of)), w16 = (1.6 - 0.3 * k16) * esc;
        L += (mezcla(color(tono + k16 * 0.1), 1.0, 0.55) * exp(-q16 * q16 / (w16 * w16)) * 2.4 + color(tono + k16 * 0.1) * w16 * 1.6 / (q16 + w16 * 3.0) * exp(-q16 / (grosor * 0.6))) * on16 * br16;
    }
    L += color(tono) * (exp(-d / (grosor * 0.5)) * (0.22 + 0.9 * e + 0.5 * br16) + exp(-d / (4.0 * esc)) * 0.5);
#elif ESTILO == 17 // LLUVIA: cae por la pantalla de verdad y salpica abajo
    for (int m17_ = 0; m17_ < 3; m17_++) { float m17 = float(m17_);
        float c17 = (9.0 + 6.0 * m17) * esc, col17 = floor((gP.x + gP.y * 0.05) / c17), r17 = azar(vec2(col17, m17 * 5.0 + 1.0)), v17 = (520.0 + 420.0 * r17) * esc, al17 = (330.0 + 240.0 * r17) * esc, y17 = fract((gP.y - t * v17) / al17 + r17 * 7.0), vez = floor((gP.y - t * v17) / al17 + r17 * 7.0);
        float gota = ss(0.80, 0.995, y17) * ss(1.0, 0.995, y17) * step(0.45, azar(vec2(col17, vez + m17))), ax = abs(fract((gP.x + gP.y * 0.05) / c17) - 0.5) * c17; L += mezcla(color(tono + r17 * 0.3), 1.0, 0.25) * gota * exp(-ax * ax / (0.8 * esc * esc)) * (0.35 + 1.5 * e) * exp(-d / (grosor * 1.7));
    }
    float cs = 46.0 * esc, is = floor(gP.x / cs), rs = azar(vec2(is, 4.0)), fs = fract(t * (1.1 + rs) + rs * 9.0), ns = azar(vec2(is, floor(t * (1.1 + rs) + rs * 9.0))); vec2 ps17 = vec2(gP.x - (is + 0.2 + 0.6 * ns) * cs, (res.y - gP.y - 5.0 * esc) * 2.6);
    L += color(tono) * exp(-poten((length(ps17) - fs * 17.0 * esc) / (1.4 * esc), 2.0)) * (1.0 - fs) * 1.3 * (0.4 + e) + color(tono) * exp(-d / (5.0 * esc)) * (0.3 + 0.7 * e);
#elif ESTILO <= 25 // formas que flotan: nacen con el sonido
    L += color(tono) * (exp(-d / (5.0 * esc)) * 0.7 + exp(-d / (grosor * 0.5)) * 0.28) * (0.3 + 1.3 * e); L += flotan(s, d, lado, largo, tono);
#elif ESTILO == 26 // NIEVE: cae, y se amontona abajo con los graves
    for (int m26_ = 0; m26_ < 3; m26_++) { float m26 = float(m26_);
        float c26 = (96.0 - 20.0 * m26) * esc; vec2 g26 = vec2(gP.x + sin(t * 0.5 + gP.y * 0.006 + m26) * 16.0 * esc, gP.y - t * (62.0 - 13.0 * m26) * esc) / c26, i26 = floor(g26), h26 = vec2(azar(i26 + m26 * 9.0), azar(i26 + 40.0 + m26)), q26 = (g26 - i26 - 0.25 - 0.5 * h26) * c26; float r26 = (4.5 + 6.5 * h26.x) * (1.0 - 0.22 * m26) * esc, aa = atan(q26.y, q26.x) + t * (h26.y - 0.5), ra = length(q26) / r26, br26 = ss(0.16, 0.05, abs(fract(aa * 6.0 / 6.2832 + 0.5) - 0.5) * ra) * ss(1.0, 0.9, ra);
        L += mezcla(color(tono + h26.x * 0.3), 1.0, 0.55) * (br26 * 1.1 + exp(-ra * ra * 1.6) * 0.45) * exp(-d / (grosor * 1.9)) * step(0.35, azar(i26 + 13.0)) * (0.35 + 0.8 * e + 0.4 * platos);
    }
    float mon = step(res.y * 0.5, gP.y) * grosor * (0.10 + 0.55 * energia(s, lado, 6.0) + 0.16 * ruido(vec3(gP.x / (90.0 * esc), 3.0, t * 0.05))), y26 = res.y - gP.y; L += mezcla(color(tono), 1.0, 0.45) * ss(mon + 2.0 * esc, mon - 2.0 * esc, y26) * (0.35 + 0.5 * y26 / max(mon, 1.0)) + color(tono) * exp(-d / (6.0 * esc)) * 0.4;
#else // FUEGOS ARTIFICIALES
    for (int k27_ = 0; k27_ < 9; k27_++) { float k27 = float(k27_);
        float pe = 1.5 + 0.35 * k27, fa = t / pe + k27 * 0.37, id27 = floor(fa), f27 = fract(fa), u27 = azar(vec2(id27, k27 + 2.0)), hd = grosor * (0.9 + 0.9 * azar(vec2(k27, id27 + 6.0))), dx27 = (fract(s * lado * 0.5 - u27 + 0.5) - 0.5) * 2.0 * largo; vec2 q27 = vec2(dx27, d - hd);
        float fz = 0.22 + 0.78 * energia(abs(fract(u27 + 0.5) - 0.5) * 2.0, u27 < 0.5 ? 1.0 : -1.0, min(f27 * pe * 120.0, 200.0)), R27 = grosor * (0.65 + 1.0 * fz) * (1.0 - exp(-f27 * 5.0)), ap = (1.0 - f27) * (1.0 - f27) * ss(0.05, 0.3, fz); q27.y += f27 * f27 * grosor * 0.28;
        if (dot(q27, q27) < R27 * R27 * 2.2) { float an27 = atan(q27.y, q27.x), nr = 15.0 + 4.0 * k27, sec = (floor(an27 / 6.2832 * nr) + 0.5), a27 = sec / nr * 6.2832, r1 = R27 * (0.65 + 0.35 * azar(vec2(sec, id27))); vec2 dirr = vec2(cos(a27), sin(a27)); float al27 = dot(q27, dirr), pe27 = length(q27 - dirr * clamp(al27, r1 * 0.55, r1)); L += mezcla(color(tono + k27 * 0.17 + 0.1 * azar(vec2(sec, 5.0))), 1.0, 0.35) * (exp(-pe27 * pe27 / (3.2 * esc * esc)) * (0.25 + 0.75 * sat(al27 / r1)) + exp(-dot(q27 - dirr * r1, q27 - dirr * r1) / (9.0 * esc * esc)) * 1.4) * ap * 3.6; }
        L += color(tono + k27 * 0.17) * exp(-dot(q27, q27) / (R27 * R27 + 1.0)) * ap * 0.35;
    }
    L += color(tono) * (exp(-d / (5.0 * esc)) * 0.7 + exp(-d / (grosor * 0.6)) * 0.22) * (0.3 + 1.2 * e);
#endif
    return L;
}

