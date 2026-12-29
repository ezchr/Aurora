// Cristal: F es lo que hay detras (con versiones borrosas), M la forma de las piezas. El canto dobla lo de detras como una lente.
cbuffer C : register(b0) { float2 res, ori; float2 pan; float t, esc; float esmeril, claro, bombo, modo; float4 tinte; float4 raton; };
Texture2D F : register(t0); Texture2D M : register(t1); SamplerState S : register(s0);
float4 VS(uint id : SV_VertexID) : SV_Position { float2 u = float2((id << 1) & 2, id & 2); return float4(u * float2(2, -2) + float2(-1, 1), 0, 1); }
float azar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

// El fondo de Windows, llenando la pantalla sin deformarse. pan.x / pan.y = proporcion de la imagen.
float4 PP(float4 pos : SV_Position) : SV_Target { float2 q = pos.xy / res - 0.5; float a = pan.x / pan.y, b = res.x / res.y; if (a > b) q.x *= b / a; else q.y *= a / b; return float4(F.SampleLevel(S, q + 0.5, 0).rgb, 1); }

float forma(float2 uv, float l) { return M.SampleLevel(S, uv, l).a; }
float3 detras(float2 p, float l) {   // 3x3 sobre la version borrosa: suave, sin cuadros
    float2 d; F.GetDimensions(d.x, d.y); float2 e = exp2(l) / d * 0.85, uv = p / pan; float3 c = 0; float w = 0;
    [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) { float k = (2 - abs(x)) * (2 - abs(y)); c += F.SampleLevel(S, uv + float2(x, y) * e, l).rgb * k; w += k; }
    return c / w;
}
float4 PS(float4 pos : SV_Position) : SV_Target {
    float2 uv = pos.xy / res, px = 1 / res; bool texto = modo > 0.5; float a = forma(uv, 0), so = max(forma(uv - float2(0, 9 * esc) * px, 4.4), forma(uv - float2(0, 3 * esc) * px, 2.6) * 0.8) * (texto ? 0.50 : 0.36);
    if (a <= 0.003) return float4(0, 0, 0, so);
    // El canto: cuanto falta para el borde y hacia donde esta, sacado de la forma borrosa.
    float l = (texto ? 1.7 : 3.1) + log2(max(esc, 0.05)), pa = exp2(max(l, 0)) * 0.9; l = max(l, 0); float2 g = float2(forma(uv + float2(pa, 0) * px, l) - forma(uv - float2(pa, 0) * px, l), forma(uv + float2(0, pa) * px, l) - forma(uv - float2(0, pa) * px, l));
    float den = forma(uv, l), canto = saturate((1 - den) * 2.1), fue = length(g); float2 n = fue > 1e-4 ? -g / fue : 0; canto *= saturate(fue * 5);
    float2 mundo = pos.xy + ori; float lente = canto * canto * (texto ? 22 : 52) * esc; float2 dob = -n * lente; float lod = esmeril * (texto ? 3.2 : 4.9) * (1 - 0.55 * canto);
    float3 c = detras(mundo + dob, lod); if (canto > 0.05) { c.r = detras(mundo + dob * 0.86, lod).r; c.b = detras(mundo + dob * 1.16, lod).b; }   // el canto separa un poco los colores
    float gris = dot(c, float3(0.3, 0.59, 0.11)); c = max(lerp(gris, c, 1.30), 0);
    // Para que lo blanco se lea siempre: si detras hay mucha luz, el cristal se ahuma solo.
    float amb = dot(F.SampleLevel(S, mundo / pan, 6.5).rgb, float3(0.3, 0.59, 0.11)); if (texto) { float osc = smoothstep(0.45, 0.05, amb); c = c * (1.0 + 0.35 * osc) + 0.13 + 0.20 * osc + 0.20 * claro; c = lerp(c, tinte.rgb * (0.70 + 0.5 * gris), 0.16); c *= lerp(1, 0.50, smoothstep(0.42, 0.80, amb)); } else { c *= lerp(0.92, 0.50, smoothstep(0.22, 0.72, amb)); c = lerp(c, tinte.rgb * (0.25 + gris), 0.09); c = lerp(c, 1, claro * 0.24); }
    // Luz de arriba a la izquierda; el canto opuesto recoge un reflejo. Con el raton cerca, la luz lo sigue.
    float2 luz = normalize(lerp(float2(-0.55, -0.83), normalize(raton.xy - pos.xy + 1e-3), raton.z * 0.7)); float de = dot(n, luz), filo = saturate(1 - forma(uv, max(0.9 + log2(max(esc, 0.05)), 0))) * 1.7; filo = saturate(filo) * a;
    float bri = pow(saturate(de), 1.6) * 0.85 + pow(saturate(-de), 2.2) * 0.34 + 0.10; c += bri * filo * (texto ? 1.25 : 0.95) + pow(saturate(de), 3) * canto * 0.13; c += tinte.rgb * canto * (0.05 + 0.30 * bombo);
    if (!texto) c += 0.055 * smoothstep(0.75, 0.0, uv.y) * (1 - canto);
    c += (azar(pos.xy) - 0.5) * (0.006 + 0.022 * esmeril * (texto ? 0 : 1));   // el grano fino del esmerilado
    float al = a + so * (1 - a); return float4(saturate(c) * a, al);
}
