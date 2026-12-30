out vec4 sal;
void main() {
    lee(); vec2 pos = sitioL(); gP = pos; gN = adentro(gP); float s, d, lado, largo; borde(gP, s, d, lado, largo); if (d > mas.x || presencia < 0.002) { sal = vec4(0.0); return; }
    vec3 L = estilo(s, d, lado, largo) * brillo * presencia * ss(mas.x, mas.x * (ESTILO == 2 ? 0.05 : 0.4), d);
    float m = max(L.r, max(L.g, L.b)) + 1e-5; vec3 c = L * ((1.0 - exp(-m * 1.35)) / m); c = mix(c, vec3(max(c.r, max(c.g, c.b))), 0.45 * ss(1.6, 5.0, m));   // guarda el tono: solo lo muy fuerte tira a blanco
    c = mix(1.055 * pow(max(c, 1e-6), vec3(1.0 / 2.4)) - 0.055, 12.92 * c, vec3(lessThanEqual(c, vec3(0.0031308)))); float a = sat(max(c.r, max(c.g, c.b)) * 0.8), g = (azar(pos + fract(t)) - 0.5) / 255.0; sal = vec4(sat(c + g * (a > 0.004 ? 1.0 : 0.0)), a);
}
