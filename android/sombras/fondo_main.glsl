vec3 fluido(vec2 uv) {   // la portada convertida en corriente
    vec2 p = (uv - 0.5) * vec2(res.x / res.y, 1.0) * (res.x < res.y ? 1.5 : 0.9); float k = t * 0.32;
    for (int i = 0; i < 5; i++) { float n = float(i); p += vec2(sin(p.y * (1.7 + n * 0.9) + k * (0.55 + 0.13 * n) + n * 1.9), cos(p.x * (1.5 + n * 0.8) - k * (0.47 + 0.11 * n) + n * 2.7)) * (0.40 / (n + 1.6)) * (1.0 + 0.10 * nivel); }
    vec2 q = p * 0.42 + 0.5; vec3 c = (foto(q + vec2(-0.025, -0.025), 4.6).rgb + foto(q + vec2(0.025, -0.025), 4.6).rgb + foto(q + vec2(-0.025, 0.025), 4.6).rgb + foto(q + vec2(0.025, 0.025), 4.6).rgb) * 0.25;
    float g = dot(c, vec3(0.3, 0.59, 0.11)); c = max(mix(vec3(g), c, 1.28), 0.0); float luz = 0.5 + 0.5 * sin(p.x * 2.3 + p.y * 1.7 + k); return c * (0.80 + 0.30 * luz + 0.10 * bombo);
}
out vec4 sal;
void main() {
    lee(); vec2 pos = sitio(), uv = pos / res, q = (pos - res * 0.5) / res.y / asp; vec3 c;
#if MODO == 0
    c = cartel(uv, q);
#elif MODO == 1
    c = papel(uv, q);
#elif MODO == 2
    c = torre(uv, q);
#elif MODO == 3
    c = una(uv, q);
#elif MODO == 4
    c = caras(uv, q, pos);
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
    c = cuarto(uv, q, pos);
#elif MODO == 13
    c = c0.rgb;
#elif MODO == 14
    c = mix(c0.rgb, c1.rgb, sat((dot(q * 1080.0, plano.xy) - plano.z) * res.y / 1080.0 + 0.5));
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
#elif MODO == 21
    // mas: cuanto se oscurece; velo hacia abajo (donde van los botones) y hacia arriba (donde va la hora)
    c = fluido(uv); { float g = dot(c, vec3(0.3, 0.59, 0.11)); float ba = mix(1.0, min(1.0, 0.42 / max(g, 0.01)), 0.75) * (1.0 - mas.x), am = sat((min(c.r, c.g) - c.b) / max(max(c.r, c.g), 0.02)) * sat((1.0 - ba) * 1.8 + 0.35); c *= vec3(1.0 + 0.12 * am, 1.0 - 0.40 * am, 1.0 + 0.10 * am) * mix(1.0, min(1.0, 0.42 / max(g, 0.01)), 0.75); } c *= (1.0 - mas.x) * (1.0 - mas.y * ss(0.52, 1.0, uv.y)) * (1.0 - mas.z * ss(0.40, 0.0, uv.y)) * (1.0 - 0.40 * ss(0.35, 1.0, length((uv - 0.5) * vec2(0.9, 1.1))));
#elif MODO == 23
    // casi negro, con un rastro del color de la portada: para el reloj y la luz sola
    { float n = nube(q * 1.1 + t * 0.03) * nube(q * 1.7 - t * 0.025 + 5.0), y = uv.y; c = mix(c0.rgb, c1.rgb, ss(0.0, 1.0, y + 0.5 * (n - 0.25))) * (0.35 + 1.5 * n); c *= 1.0 - mas.x; }
#else
    c = vec3(0.0);
#endif
    c += (azar(pos + fract(t)) - 0.5) / (MODO == 22 ? 1e9 : 180.0); sal = vec4(sat(c), 1.0) * alfa;
}
