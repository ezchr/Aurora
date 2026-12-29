// El enlace con Aureola, que escucha solo en esta PC (127.0.0.1). Aureola pregunta; aquí se busca y se contesta.
import { abrir, listasDe, pistasDe, masDe, halladas, todos } from './leer.js';
import { DENTRO } from './modo.js';
const PUERTOS = [47831, 47832, 47833], SITIO = 'https://music.youtube.com', LISTAS = 'FEmusic_liked_playlists', CANCIONES = 'EgWKAQIIAWoKEAkQBRAKEAMQBA%3D%3D';
const espera = ms => new Promise(r => setTimeout(r, ms)), esV = v => /^[\w-]{11}$/.test(v || ''), esLista = l => /^[\w-]{2,90}$/.test(l || '');
let ws = null, turno = 0, latido = 0, ultimo = null, manda = 0; const colas = new Map(); // la cola de cada pestaña; vale la de la última que cambió de estado
const mandarCola = () => { if (colas.has(manda)) enviar(colas.get(manda)); }, corto = (s, n) => String(s || '').slice(0, n);

function conectar() {
  if (ws && ws.readyState < 2) return; const s = ws = new WebSocket(`ws://127.0.0.1:${PUERTOS[turno % PUERTOS.length]}/aureola`);
  s.onopen = () => { enviar({ t: 'hola', version: chrome.runtime.getManifest().version, interno: DENTRO || !!navigator.userAgentData?.brands?.some(b => /WebView2/.test(b.brand)) }); if (ultimo) enviar(ultimo); mandarCola(); clearInterval(latido); latido = setInterval(() => enviar({ t: 'latido' }), 20000); };
  s.onmessage = e => atender(JSON.parse(e.data)); s.onclose = () => { if (ws !== s) return; ws = null; clearInterval(latido); turno++; if (turno % PUERTOS.length) conectar(); else setTimeout(conectar, 4000); };
}
const enviar = m => { if (ws?.readyState === 1) ws.send(JSON.stringify(m)); };

async function pestana() { const l = await chrome.tabs.query({ url: SITIO + '/*' }); return l.sort((a, b) => (b.audible - a.audible) || (b.active - a.active) || (b.lastAccessed || 0) - (a.lastAccessed || 0)).find(t => !t.discarded) || null; }
async function enPagina(que, datos, limite = 15000) { const t = await pestana(); if (!t) return null; try { const r = await Promise.race([chrome.tabs.sendMessage(t.id, { t: 'pagina', que, datos }), espera(limite)]); return r?.error ? null : r?.ok ?? null; } catch { return null; } }

/** Primero por la pestaña abierta (usa la cuenta que tengas elegida ahí); si no hay, leyendo la página como la leería el navegador. */
async function traer(ruta, cuerpo, url) {
  const c = await enPagina('cuenta', {}, 2500); if (c) { const d = await enPagina('pedir', { ruta, cuerpo }); if (d) return { sesion: c.sesion, datos: d }; }
  const r = await fetch(SITIO + url, { credentials: 'include' }); if (!r.ok) throw new Error(`YouTube Music contestó ${r.status}`); return abrir(await r.text());
}
/** Sigue pidiendo mientras haya más. Las listas largas y privadas solo se completan con una pestaña abierta. */
async function seguir(token, cada) { for (let i = 0; token && i < 60; i++) { const d = await enPagina('pedir', { ruta: '/browse', cuerpo: { continuation: token } }); if (!d) return false; const m = masDe(d); token = cada(d, m) ?? m.sigue; if (!m.pistas.length && !m.sigue) break; } return true; }

/** El navegador no reproduce en una pestaña que nunca se ha mirado: si se queda sin arrancar, se trae al frente. */
async function despertar() { for (let i = 0; i < 4; i++) { await espera(1200); const a = await enPagina('arranca', {}, 1500); if (a?.listo > 0) return; } const t = await pestana(); if (t && (await enPagina('arranca', {}, 1500))?.oculta) await chrome.tabs.update(t.id, { active: true }); }
async function hastaLista() { for (let i = 0; i < 40 && !(await enPagina('cuenta', {}, 1500)); i++) await espera(400); }

const pedidos = {
  async listas() {
    const { sesion, datos } = await traer('/browse', { browseId: LISTAS }, '/library/playlists'); if (sesion === false) return { sesion: false, listas: [] }; if (!datos) return { sesion, listas: [], abrir: true };
    const l = new Map(listasDe(datos).map(x => [x.id, x])), re = todos(datos, 'gridRenderer')[0]; let t = todos(re, 'continuationCommand')[0]?.token || todos(re, 'nextContinuationData')[0]?.continuation;
    for (let i = 0; t && i < 20; i++) { const d = await enPagina('pedir', { ruta: '/browse', cuerpo: { continuation: t } }); if (!d) break; const n = l.size; for (const x of listasDe(d)) l.set(x.id, x); t = l.size > n ? todos(d, 'continuationCommand')[0]?.token || todos(d, 'nextContinuationData')[0]?.continuation : null; }
    return { sesion: true, listas: [...l.values()] };
  },
  async pistas({ lista }, parte) {
    if (!esLista(lista)) throw new Error('lista no válida'); const { datos } = await traer('/browse', { browseId: 'VL' + lista }, '/playlist?list=' + lista); if (!datos) return { pistas: [], abrir: true };
    const p = pistasDe(datos); if (!p.sigue) return { pistas: p.pistas, titulo: p.titulo, sub: p.sub }; parte({ pistas: p.pistas, titulo: p.titulo, sub: p.sub }); if (await pestana()) await hastaLista(); const todo = await seguir(p.sigue, (_, m) => { parte({ pistas: m.pistas }); }); return { pistas: [], abrir: !todo };
  },
  async buscar({ texto }) { const q = String(texto || '').slice(0, 120); const { datos } = await traer('/search', { query: q, params: decodeURIComponent(CANCIONES) }, '/search?q=' + encodeURIComponent(q)); return { pistas: datos ? halladas(datos).slice(0, 25) : [] }; },
  async tocar({ v, lista, azar }) {
    if ((v && !esV(v)) || (lista && !esLista(lista)) || !(v || lista)) throw new Error('canción no válida'); if (await enPagina('tocar', { v, lista, azar })) { despertar(); return {}; }
    if (azar && lista) { await chrome.tabs.create({ url: SITIO, active: true }); await hastaLista(); if (await enPagina('tocar', { v, lista, azar })) return { abierta: true }; } // la mezcla la hace la página, y para eso tiene que estar abierta
    await chrome.tabs.create({ url: `${SITIO}/watch?${[v && 'v=' + v, lista && 'list=' + lista].filter(Boolean).join('&')}`, active: true }); return { abierta: true };
  },
  async cambiar({ que, v, tras }) { if (!['mover', 'quitar', 'ir'].includes(que) || !esV(v) || (tras && !esV(tras))) throw new Error('orden no válida'); if (!await enPagina('cambiar', { que, v, tras })) throw new Error('no hay página abierta'); return {}; },
  async pausar() { await enPagina('pausar'); return {}; },
  async abrir() { if (await pestana()) return {}; await chrome.tabs.create({ url: SITIO, active: false }); await hastaLista(); return {}; }
};
/** En el Brave de Aureola: los botones, y llevar la pestaña a la página de entrar con la cuenta. */
async function mando({ que, x }) { const t = await pestana(); if (!t && que !== 'navega') return; if (que === 'navega') { const u = new URL(String(x)); if (u.protocol !== 'https:' || !['music.youtube.com', 'accounts.google.com'].includes(u.host)) return; const l = t ? [t] : await chrome.tabs.query({}); if (l[0]) await chrome.tabs.update(l[0].id, { url: u.href, active: true }); return; } chrome.tabs.sendMessage(t.id, { t: 'mando', que, x }).catch(() => { }); }
async function atender(m) { if (DENTRO && m?.t === 'mando') { try { await mando(m); } catch { } return; } if (!Object.hasOwn(pedidos, m?.t)) return; try { enviar({ r: m.r, fin: true, ...(await pedidos[m.t](m, x => enviar({ r: m.r, ...x }))) }); } catch (e) { enviar({ r: m.r, fin: true, error: String(e?.message || e) }); } }

chrome.runtime.onMessage.addListener((m, de, responde) => {
  if (m?.t === 'estado' && de.tab) { ultimo = { t: 'estado', v: esV(m.v) ? m.v : '', lista: esLista(m.lista) ? m.lista : '', sonando: !!m.sonando, anuncio: !!m.anuncio, sesion: typeof m.sesion === 'boolean' ? m.sesion : null }; conectar(); enviar(ultimo); if (manda !== de.tab.id) { manda = de.tab.id; mandarCola(); } }
  else if (m?.t === 'cola' && de.tab && Array.isArray(m.pistas)) { manda ||= de.tab.id; colas.set(de.tab.id, { t: 'cola', hayAntes: !!m.hayAntes, pistas: m.pistas.slice(0, 54).filter(p => esV(p?.v)).map(p => ({ v: p.v, titulo: corto(p.titulo, 300), artista: corto(p.artista, 300), foto: corto(p.foto, 800), dur: +p.dur || 0 })) }); if (de.tab.id === manda) mandarCola(); }
  else if (DENTRO && m?.t === 'web' && de.tab && (m.dato?.t === 'sonando' || m.dato?.t === 'factor')) { conectar(); enviar(m.dato); }
  else if (m?.t === 'como') responde({ conectada: ws?.readyState === 1 });
});
chrome.runtime.onInstalled.addListener(async () => { // las pestañas que ya estaban abiertas también valen, sin recargarlas
  for (const t of await chrome.tabs.query({ url: SITIO + '/*' })) { try { await chrome.scripting.executeScript({ target: { tabId: t.id }, files: ['pagina.js'], world: 'MAIN' }); await chrome.scripting.executeScript({ target: { tabId: t.id }, files: ['puente.js'] }); } catch { } } conectar();
});
chrome.tabs.onRemoved.addListener(id => colas.delete(id)); chrome.runtime.onStartup.addListener(conectar); chrome.alarms.create('buscar-aureola', { periodInMinutes: 0.5 }); chrome.alarms.onAlarm.addListener(conectar); conectar();
/** Si la página se abrió antes que la extensión, le falta el adaptador, y tiene que estar desde el principio: se recarga una vez. */
if (DENTRO) (async () => { for (let i = 0; i < 40; i++) { const l = await chrome.tabs.query({ url: SITIO + '/*' }); if (l.length) { for (const t of l) { try { const [r] = await chrome.scripting.executeScript({ target: { tabId: t.id }, world: 'MAIN', func: () => !!window.__aureolaWeb }); if (r?.result === false) await chrome.tabs.reload(t.id); } catch { } } return; } await espera(200); } })();
