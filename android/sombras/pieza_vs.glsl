layout(location = 0) in vec4 o; layout(location = 1) in vec4 ex; layout(location = 2) in vec4 ey; layout(location = 3) in vec4 uv; layout(location = 4) in vec4 a; layout(location = 5) in vec4 b; layout(location = 6) in vec4 m;
out vec2 l; flat out vec4 vTam, vUv, vA, vB, vM; flat out vec2 vOt;
uniform vec4 C[10]; const float F = 1500.0;
void main() {
    vec2 res = C[0].xy; float asp = C[1].w; int id = gl_VertexID; vec2 u = vec2(id == 1 || id == 2 || id == 4 ? 1.0 : 0.0, id == 2 || id == 4 || id == 5 ? 1.0 : 0.0), cre = abs(m.xy) * 0.5; u = mix(-cre, 1.0 + cre, u);
    vec3 w = o.xyz + ex.xyz * u.x + ey.xyz * u.y; float h = 1.0 + w.z / F, hm = 1.0 + (o.z + min(0.0, ex.z) + min(0.0, ey.z)) / F; l = u; vTam = vec4(length(ex.xyz), length(ey.xyz), ex.w, ey.w); vUv = uv; vA = a; vB = b; vM = m; vOt = vec2(o.w, 0.0);
    if (min(h, hm) < 0.06) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); return; } float s = res.y / 1080.0 * asp; gl_Position = vec4(w.x * 2.0 * s / res.x, -w.y * 2.0 * s / res.y, 0.0, h);
}
