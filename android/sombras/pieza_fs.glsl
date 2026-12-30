in vec2 l; flat in vec4 vTam, vUv, vA, vB, vM; flat in vec2 vOt; out vec4 sal; uniform vec2 lamina;
float azar(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float ss(float a, float b, float x) { x = clamp((x - a) / (b - a), 0.0, 1.0); return x * x * (3.0 - 2.0 * x); }
// m.w: menos de 0, mas gorda; hasta 1, solo el contorno; de 1 a 2, el hilo de en medio del contorno; de 2 en adelante, mas flaca
float tapa(vec2 p, float w) { if (any(lessThan(p, vec2(0.0))) || any(greaterThan(p, vec2(1.0)))) return 0.0; float s = textureLod(T, mix(vUv.xy, vUv.zw, p), 0.0).r, b = vM.w, u = 0.5 + min(b, 0.0); if (b >= 2.0) return ss(b - 1.5 - w, b - 1.5 + w, s); if (b > 1.0) return ss(0.5 + 0.26 * (b - 1.0) - w, 0.5 + 0.26 * (b - 1.0) + w, s) - ss(0.5 + 0.74 * (b - 1.0) - w, 0.5 + 0.74 * (b - 1.0) + w, s); float a = ss(u - w, u + w, s); if (b > 0.0) a -= ss(0.5 + b - w, 0.5 + b + w, s); return a; }
float caja(vec2 L, float mar, vec2 r) { vec2 c = (l - 0.5) * L, d = abs(c) - (L * 0.5 - mar - r); return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - r.x; }
void main() {
    lee(); int tipo = int(vOt.x + 0.5); vec4 col = mix(vA, vB, clamp(l.y, 0.0, 1.0)); float a = 0.0, al = vTam.z, suave = vTam.w; vec2 px = fwidth(l), pos = sitio();
    if (tipo == 0) {   // letra
        vec2 tam = lamina * abs(vUv.zw - vUv.xy); float w = min(max(0.55 * max(px.x * tam.x, px.y * tam.y) / BORDE2, 0.004) + suave, 0.5);
        if (dot(vM.xy, vM.xy) < 1e-5) a = tapa(l, w); else { float re = azar(pos + fract(t) * 7.0); for (int i = 0; i < 12; i++) a += tapa(l + vM.xy * ((float(i) + re) / 12.0 - 0.5), w + 0.03); a = pow(a / 12.0, 0.8); }
    } else if (tipo == 1) {   // trazo o caja de puntas redondas: m.w = redondeo
        float s = caja(vTam.xy, vUv.x, vec2(vM.w)); if (vUv.y > 0.0) s = abs(s + vUv.y * 0.5) - vUv.y * 0.5; float e = max(length(px * vTam.xy) * 0.6, 0.35) + suave; a = ss(e, -e, s); if (vUv.w != 0.0) { float g = abs(vUv.w) > 1.5 ? l.x : l.y; a *= ss(0.0, 1.0, vUv.w < 0.0 ? 1.0 - g : g); }
    } else if (tipo == 3) {   // la portada, en redondo
        float r = length(l - 0.5) * vTam.x; a = ss(vTam.x * 0.5, vTam.x * 0.5 - 1.5, r); col.rgb = foto(l, 2.0).rgb;
    } else if (tipo == 4) {   // la portada con esquinas redondas: a.rgb la tine, b.r le quita color, uv = trozo que se ve
        float e = max(length(px * vTam.xy) * 0.6, 0.35), s = caja(vTam.xy, 0.0, vec2(vM.w)); a = ss(e, -e, s + e); vec2 p = mix(vUv.xy, vUv.zw, l); vec3 c = foto(p, max(log2(max(px.x * abs(vUv.z - vUv.x), px.y * abs(vUv.w - vUv.y)) * 900.0), 0.0) + suave).rgb; col = vec4(mix(c, vec3(dot(c, vec3(0.3, 0.59, 0.11))), vB.r) * vA.rgb, 0.0);
    } else if (tipo == 5) {   // cristal: lo de detras, desenfocado y mas claro, con brillo en el canto
        float e = max(length(px * vTam.xy) * 0.6, 0.35), s = caja(vTam.xy, vUv.x, vec2(vM.w)); a = ss(e, -e, s); vec2 u = pos / res; vec2 q = (u - 0.5) * vec2(0.55, 0.8) + 0.5; vec3 c = (foto(q, 5.2).rgb + foto(q + vec2(0.06, 0.03), 5.6).rgb + foto(q - vec2(0.05, 0.06), 5.6).rgb) / 3.0; float g = dot(c, vec3(0.3, 0.59, 0.11)); c = mix(vec3(g), c, 1.25) * min(1.0, 0.50 / max(g, 0.02));
        float canto = ss(-2.2, -0.6, s) * ss(e, -e, s), arriba = 0.5 + 0.5 * dot(normalize((l - 0.5) * vTam.xy + 1e-4), normalize(vec2(-0.5, -1.0))); c = c * vA.r + vA.g + vec3(0.55) * canto * (0.25 + 0.75 * arriba * arriba) + 0.05 * (1.0 - l.y) + 0.10 * ss(-26.0, -2.0, s) * arriba; col = vec4(c, 0.0);
    } else if (tipo == 6) {   // arco de un aro: uv = grosor, desde, hasta (vueltas desde arriba, como el reloj); m.w = radio
        vec2 c = (l - 0.5) * vTam.xy; float an = atan(c.x, -c.y) / 6.2831853; an = an < 0.0 ? an + 1.0 : an; float r = length(c), g = vUv.x * 0.5, e = max(length(px * vTam.xy) * 0.6, 0.35) + suave, s = abs(r - vM.w) - g; if (vUv.z - vUv.y < 0.9995) { float f = fract(an - vUv.y); if (f > vUv.z - vUv.y) { vec2 p0 = vec2(sin(vUv.y * 6.2831853), -cos(vUv.y * 6.2831853)) * vM.w, p1 = vec2(sin(vUv.z * 6.2831853), -cos(vUv.z * 6.2831853)) * vM.w; s = min(length(c - p0), length(c - p1)) - g; } } a = ss(e, -e, s);
    } else {   // dibujo: m.w = cuadricula, para deshacerse en pixeles
        vec2 p = l; if (vM.w > 1.0) p = (floor(p * vM.w) + 0.5) / vM.w; if (any(lessThan(p, vec2(0.0))) || any(greaterThan(p, vec2(1.0)))) { sal = vec4(0.0); return; } vec4 e = textureLod(E, mix(vUv.xy, vUv.zw, p), 0.0); e.rgb = mix(e.rgb, dot(e.rgb, vec3(0.3, 0.59, 0.11)) * vA.rgb * 1.5, vB.r); sal = e * al * alfa; return;
    }
    if (abs(vM.z) > 0.5) { vec2 w = (pos - res * 0.5) * 1080.0 / res.y / asp; a *= clamp((dot(w, plano.xy) - plano.z) * sign(vM.z) * res.y / 1080.0 + 0.5, 0.0, 1.0); }
    a *= al * alfa; sal = vec4(col.rgb * a, a * (1.0 - vB.a));
}
