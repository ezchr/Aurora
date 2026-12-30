uniform vec4 C[11]; uniform sampler2D H; uniform vec2 ori;
vec2 res; float t, presencia, grosor, brillo, bombo, platos, nivel, fila, vel, chispas, esc; vec4 mas, esq, cam;   // mas: alcance, zona; esq: radio y forma de las esquinas; cam: el hueco de la camara (centro y medio tamano)
vec4 pal(int i) { return C[4 + i]; }
vec2 sitioL() { return vec2(gl_FragCoord.x - ori.x, C[0].y - (gl_FragCoord.y - ori.y)); }
void lee() { res = C[0].xy; t = C[0].z; presencia = C[0].w; grosor = C[1].x; brillo = C[1].y; bombo = C[1].z; platos = C[1].w; nivel = C[2].x; fila = C[2].y; vel = C[2].z; chispas = C[2].w; esc = C[3].x; esq = vec4(C[3].yz, 0.0, 0.0); mas = vec4(C[3].w, C[10].z, 0.0, 0.0); cam = vec4(C[9]); }
