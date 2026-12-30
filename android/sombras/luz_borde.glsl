// Donde esta el pixel: s = 0 abajo al centro, 1 arriba al centro; d = hondura desde el borde. Sigue la esquina de verdad del telefono y rodea la camara.
void borde(vec2 p, out float s, out float d, out float lado, out float largo) {
    vec2 c = res * 0.5; lado = p.x < c.x ? -1.0 : 1.0; float R = esq.x, N = esq.y, x = abs(p.x - c.x), dx = c.x - x, yb = res.y - p.y; bool abajo = p.y > c.y; float dy = abajo ? yb : p.y;
    float Lh = c.x - R, Lv = res.y - 2.0 * R, Lc = R * 1.65; largo = 2.0 * Lh + Lv + 2.0 * Lc;
    if (dx < R && dy < R) { vec2 q = vec2(R - dx, R - dy) / R; float a = atan(q.x, q.y) / (PI / 2.0); d = R * (1.0 - pow(pow(max(q.x, 0.0), N) + pow(max(q.y, 0.0), N), 1.0 / N)); s = abajo ? Lh + a * Lc : Lh + Lc + Lv + (1.0 - a) * Lc; }
    else if (dy < dx) { d = dy; s = abajo ? x : largo - x; } else { d = dx; s = Lh + Lc + yb - R; }
    s /= largo; if (cam.z > 0.0) { float r = min(cam.z, cam.w), k = 26.0 * esc; vec2 q = abs(p - cam.xy) - cam.zw + r; float h = max(length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r, 0.0), m = max(k - abs(d - h), 0.0) / k; d = min(d, h) - m * m * k * 0.25; } d = max(d, 0.0);
}
vec3 lineal(vec3 lab); vec3 tinte(float x) { int i = int(x); float f = ss(0.0, 1.0, x - float(i)); return mix(pal(i % 5).xyz, pal((i + 1) % 5).xyz, f); }
