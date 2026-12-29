// Entiende lo que YouTube Music manda dentro de sus propias páginas. Solo lee: no sabe nada de cuentas ni de cookies.
export function todos(o, clave, r = []) { if (o && typeof o === 'object') for (const k in o) { if (k === clave) r.push(o[k]); todos(o[k], clave, r); } return r; }
const limpio = s => s.replace(/\\x([0-9a-f]{2})/gi, (_, x) => String.fromCharCode(parseInt(x, 16))).replace(/\\([\\'"/])/g, '$1');
const texto = t => (t?.runs || []).map(r => r.text).join('') || t?.simpleText || '';

/** Los datos que trae una página: si hay sesión, y el contenido principal ya leído. */
export function abrir(html) {
  const sesion = /"LOGGED_IN":\s*(true|false)/.exec(html)?.[1]; let datos = null, m;
  const re = /initialData\.push\(\{path:\s*'((?:[^'\\]|\\.)*)',\s*params:\s*JSON\.parse\('(?:[^'\\]|\\.)*'\),\s*data:\s*'((?:[^'\\]|\\.)*)'\}\)/g;
  while ((m = re.exec(html))) { if (limpio(m[1]) === '/guide') continue; try { datos = JSON.parse(limpio(m[2])); } catch { /* un trozo que no es nuestro */ } }
  return { sesion: sesion === undefined ? null : sesion === 'true', datos };
}

/** La portada más parecida a 300 px, en JPEG. */
function foto(o) {
  const l = todos(o, 'thumbnails')[0]; if (!l?.length) return ''; const u = (l.find(x => x.width >= 220) || l[l.length - 1]).url; return u.replace(/=w\d+-h\d+[^?]*$/, '=w300-h300-l90-rj').replace(/^\/\//, 'https://');
}

/** Las listas que aparecen en una página (tu biblioteca, o cualquier otra). */
export function listasDe(datos) {
  const r = new Map();
  for (const x of todos(datos, 'musicTwoRowItemRenderer').concat(todos(datos, 'musicResponsiveListItemRenderer'))) {
    const id = x.navigationEndpoint?.browseEndpoint?.browseId; if (!id?.startsWith('VL') || id === 'VLSE' || r.has(id)) continue;
    const c = (x.flexColumns || []).map(f => texto(f.musicResponsiveListItemFlexColumnRenderer?.text));
    r.set(id, { id: id.slice(2), titulo: x.title ? texto(x.title) : c[0] || '', sub: (x.subtitle ? texto(x.subtitle) : c[1] || '').replace(/^(playlist|lista( de reproducción)?)\s*•\s*/i, ''), foto: foto(x.thumbnailRenderer || x.thumbnail) });
  }
  return [...r.values()].filter(l => l.titulo);
}

const segundos = s => s.split(':').reduce((a, b) => a * 60 + +b, 0), hora = /^\d{1,2}(:\d{2}){1,2}$/;
const pagina = e => e?.browseEndpoint?.browseEndpointContextSupportedConfigs?.browseEndpointContextMusicConfig?.pageType || '';

function pista(x) {
  const ve = todos(x.overlay, 'watchEndpoint')[0] || todos(x.flexColumns?.[0], 'watchEndpoint')[0], v = x.playlistItemData?.videoId || ve?.videoId || '';
  const col = (x.flexColumns || []).map(f => f.musicResponsiveListItemFlexColumnRenderer?.text?.runs || []); const p = { v, titulo: col[0]?.map(r => r.text).join('') || '', artista: '', album: '', dur: 0, foto: foto(x.thumbnail) };
  const artistas = [], sueltos = [];
  for (const run of col.slice(1).flat()) { const t = run.text.trim(), g = pagina(run.navigationEndpoint); if (!t || t === '•' || t === '&' || t === ',') continue; if (/ALBUM/.test(g)) p.album = t; else if (/ARTIST|USER_CHANNEL/.test(g)) artistas.push(t); else if (hora.test(t)) p.dur = segundos(t); else sueltos.push(t); }
  p.artista = artistas.join(', ') || sueltos.find(t => !/^(canci[oó]n|v[ií]deo|video|song|episodio|episode|single|sencillo|m[uú]sica)$/i.test(t) && !/\d.*(vistas|views|reproducciones|plays)/i.test(t)) || '';
  for (const f of x.fixedColumns || []) { const t = texto(f.musicResponsiveListItemFixedColumnRenderer?.text); if (hora.test(t)) p.dur = segundos(t); }
  if (!p.v || /GREY_OUT/.test(x.musicItemRendererDisplayPolicy || '')) p.falta = true; return p;
}
const sigue = o => todos(o, 'continuationItemRenderer').map(c => todos(c, 'continuationCommand')[0]?.token).find(Boolean) || null;

/** Las canciones de una lista abierta, sin las sugerencias de abajo. `sigue` = hay más. */
export function pistasDe(datos) {
  const est = todos(datos, 'musicPlaylistShelfRenderer')[0] || todos(datos, 'musicShelfRenderer')[0]; const cab = todos(datos, 'musicResponsiveHeaderRenderer')[0];
  return { titulo: cab ? texto(cab.title) : '', sub: cab ? texto(cab.secondSubtitle) : '', foto: cab ? foto(cab.thumbnail) : '', pistas: todos(est, 'musicResponsiveListItemRenderer').map(pista).filter(p => p.titulo), sigue: sigue(est) };
}
/** Las que llegan al pedir más. */
export function masDe(resp) { const l = todos(resp, 'continuationItems')[0] || todos(resp, 'musicPlaylistShelfContinuation')[0] || []; return { pistas: todos(l, 'musicResponsiveListItemRenderer').map(pista).filter(p => p.titulo), sigue: sigue(l) }; }
/** Canciones de una búsqueda. */
export function halladas(datos) { const ya = new Set(); return todos(datos, 'musicResponsiveListItemRenderer').map(pista).filter(p => !p.falta && p.artista && !ya.has(p.v) && ya.add(p.v)); }
