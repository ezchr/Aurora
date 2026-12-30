// Lo comun a fondos y piezas. C es el bloque de datos que en Windows es el cbuffer.
uniform vec4 C[10]; uniform sampler2D P, Q, T, E;
vec2 res; float t, alfa, modo, bombo, nivel, asp; vec4 c0, c1, c2, c3, plano, mas, ex_;   // ex_: cuanto de la portada nueva, 0, 0, 0
void lee() { res = C[0].xy; t = C[0].z; alfa = C[0].w; modo = C[1].x; bombo = C[1].y; nivel = C[1].z; asp = C[1].w; c0 = C[2]; c1 = C[3]; c2 = C[4]; c3 = C[5]; plano = C[6]; mas = C[7]; ex_ = C[8]; }
uniform vec2 ori;   // esquina de abajo a la izquierda de donde se pinta
vec2 sitio() { return vec2(gl_FragCoord.x - ori.x, res.y - (gl_FragCoord.y - ori.y)); }
vec4 foto(vec2 p, float n) { vec4 a = textureLod(P, p, n); return ex_.x < 0.999 ? mix(textureLod(Q, p, n), a, ex_.x) : a; }
vec4 fotoG(vec2 p) { vec4 a = texture(P, p); return ex_.x < 0.999 ? mix(texture(Q, p), a, ex_.x) : a; }
