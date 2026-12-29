// Lo que Aureola le pide a la página de Spotify: buscar una canción, abrirla y darle a reproducir, y leer una lista entera.
// Usa los mismos botones y las mismas páginas que usarías tú, con tu sesión tal como está. No ve contraseñas ni llaves, y los anuncios suenan como siempre.
(() => {
  if (window.top !== window || window.__aureolaPide) return; const canal = window.chrome?.webview || window.__aureolaCanal, W = window.__aureolaWeb, C = window.__aureolaCola; if (!canal || !W?.mira || !C?.oyen) return; window.__aureolaPide = true;
  const q = s => document.querySelector(s), qs = s => [...document.querySelectorAll(s)], duerme = ms => new Promise(r => setTimeout(r, ms)), corto = (s, n = 300) => String(s ?? '').slice(0, n), ya = () => performance.now();
  const camino = () => location.pathname.replace(/^\/intl-[a-z-]+(?=\/|$)/i, '') || '/', boton = () => q('main [data-testid="action-bar-row"] [data-testid="play-button"]'), titulo = () => q('main [data-testid="entityTitle"]')?.innerText || '';
  const ruta = p => { if (decodeURI(camino()) === decodeURI(p)) return false; history.pushState({}, '', p); window.dispatchEvent(new PopStateEvent('popstate', { state: {} })); return true; };
  const hasta = async (f, ms, cada = 60) => { for (const t = ya(); ;) { const x = f(); if (x) return x; if (ya() - t > ms) return null; await duerme(cada); } };
  const sinCuenta = () => !!q('[data-testid="login-button"]');

  // ---- lo que la página recibe y aquí interesa: canciones de listas, discos y búsquedas, y los nombres de tus listas ----
  const foto = l => corto((l || []).filter(x => /^https:/.test(x?.url || '')).sort((a, b) => Math.abs((a.width || 300) - 300) - Math.abs((b.width || 300) - 300))[0]?.url, 300);
  function cancion(t, disco) {
    const d = t?.itemV2?.data || t?.item?.data || t?.track?.data || t?.track || t?.data || {}, uri = corto(d.uri || t?.itemV2?._uri || t?.item?._uri || t?.track?._uri, 200), al = d.albumOfTrack || disco || {}, ms = (d.trackDuration || d.duration)?.totalMilliseconds;
    return { uri, titulo: corto(d.name), artista: corto((d.artists?.items || []).map(a => a?.profile?.name).filter(Boolean).join(', ') || d.podcastV2?.data?.name || ''), album: corto(al.name), foto: foto(al.coverArt?.sources || d.coverArt?.sources), dur: ms > 0 ? ms / 1000 : 0, vale: /^spotify:track:[0-9A-Za-z]{22}$/.test(uri) && d.playability?.playable !== false };
  }
  const vistas = new Map(), mias = new Map(); let totalMias = 0, hallazgo = null, abiertas = new Set();
  function vista(clave) { let v = vistas.get(clave); if (!v) { vistas.set(clave, v = { nombre: '', foto: '', de: '', total: null, rev: '', C: new Map(), mal: '' }); if (vistas.size > 8) vistas.delete(vistas.keys().next().value); } return v; }
  function llena(v, c, disco) {
    const l = c?.items; if (!Array.isArray(l)) return; if (Number.isFinite(c.totalCount)) { if (v.total !== null && v.total !== c.totalCount) v.C.clear(); v.total = c.totalCount; }
    let de = c.pagingInfo?.offset; if (!Number.isFinite(de)) { const u = new Set([...v.C.values()].map(x => x.uid)); if (l.some(x => x?.uid && u.has(x.uid))) return; de = v.C.size; } l.forEach((t, i) => v.C.set(de + i, { ...cancion(t, disco), uid: t?.uid }));
  }
  function tuyas(o, n = 0) {
    if (!o || typeof o !== 'object' || n > 7) return; if (Array.isArray(o)) { for (const x of o) tuyas(x, n + 1); return; }
    const u = String(o.uri || o._uri || ''), m = /^spotify:(?:user:[^:]+:)?(playlist:[0-9A-Za-z]{22}|collection(?::tracks)?)$/.exec(u); if (m && typeof o.name === 'string' && o.name) { const id = m[1].startsWith('playlist') ? 'playlist/' + m[1].slice(9) : 'collection/tracks'; mias.set(id, { id, titulo: corto(o.name, 200), sub: corto(o.ownerV2?.data?.name || '', 100), foto: foto(o.images?.items?.[0]?.sources || o.image?.sources) }); return; }
    for (const k in o) if (o[k] && typeof o[k] === 'object') tuyas(o[k], n + 1);
  }
  /** El inicio de Spotify: lo que él mismo elige para esta cuenta y este lugar. Aquí no se pide ningún país. */
  let casa = [], casaEn = 0;
  function inicio(h) {
    const l = []; for (const s of h.sectionContainer?.sections?.items || []) { const g = { titulo: corto(s?.data?.title?.transformedLabel || s?.data?.title?.text, 120), canciones: [], listas: [] }; for (const x of s?.sectionItems?.items || []) { const c = x?.content?.data, u = String(c?.uri || x?.uri || ''); if (!c) continue; if (u.startsWith('spotify:track:')) { const t = cancion({ data: { ...c, uri: u } }); if (t.vale && t.titulo) g.canciones.push(t); continue; } const m = /^spotify:(?:user:[^:]+:)?(playlist|album):([0-9A-Za-z]{22})$/.exec(u) || (/^spotify:(?:user:[^:]+:)?collection/.test(u) ? [0, 'collection', 'tracks'] : null); if (m && c.name) g.listas.push({ id: m[1] + '/' + m[2], titulo: corto(c.name, 200), sub: corto(m[1] === 'album' ? (c.artists?.items || []).map(a => a?.profile?.name).filter(Boolean).join(', ') : String(c.description || '').replace(/<[^>]*>/g, '') || c.ownerV2?.data?.name, 160), foto: foto(c.images?.items?.[0]?.sources || c.coverArt?.sources || c.image?.sources) }); } if (g.canciones.length || g.listas.length) l.push(g); } if (l.length) { casa = l; casaEn = ya(); }
  }
  /** El mismo inicio, leído de las tarjetas que se ven: con la página ya usada, a veces lo saca de su memoria y el dato no pasa. */
  const tarjetas = () => camino() !== '/' ? [] : qs('main section[data-testid="component-shelf"]').map(s => { const g = { titulo: corto(s.getAttribute('aria-label') || s.querySelector('h2')?.innerText, 120), canciones: [], listas: [] }; for (const c of s.querySelectorAll('[id^="card-title-spotify:"]')) { const m = /^card-title-spotify:(track|playlist|album|collection)(?::([0-9A-Za-z]{22}))?/.exec(c.id); if (!m) continue; const ca = c.closest('[role="listitem"], li') || c.parentElement?.parentElement?.parentElement, t = corto(c.getAttribute('title') || c.innerText, 200), sub = corto(s.querySelector('[id="' + c.id.replace('card-title', 'card-subtitle') + '"]')?.innerText, 160), f = corto(ca?.querySelector('img')?.src, 300); if (!t) continue; if (m[1] === 'track') g.canciones.push({ uri: 'spotify:track:' + m[2], titulo: t, artista: sub, album: '', foto: f, dur: 0, vale: true }); else g.listas.push({ id: m[1] === 'collection' ? 'collection/tracks' : m[1] + '/' + m[2], titulo: t, sub, foto: f }); } return g; }).filter(g => g.canciones.length || g.listas.length);
  C.oyen.push(o => {
    const d = o?.data; if (!d || typeof d !== 'object') return; if (d.home) inicio(d.home);
    const p = d.playlistV2; if (p) { const u = /playlist:([0-9A-Za-z]{22})/.exec(p.uri || '')?.[1] || /^\/playlist\/([0-9A-Za-z]{22})/.exec(camino())?.[1]; if (u) { const v = vista('playlist/' + u); if (/NotFound|Error|Restricted/.test(p.__typename || '')) { if (v.total === null) v.mal = 'no existe'; } else if (p.content) v.mal = ''; if (p.revisionId && p.uri) { if (v.rev && v.rev !== p.revisionId) v.C.clear(); v.rev = p.revisionId; } if (p.uri && p.name) { v.nombre = corto(p.name, 200); v.foto = foto(p.images?.items?.[0]?.sources) || v.foto; v.de = corto(p.ownerV2?.data?.name, 100); abiertas.add('playlist/' + u); } llena(v, p.content); } }
    const a = d.albumUnion; if (a?.tracksV2) { const u = /album:([0-9A-Za-z]{22})/.exec(a.uri || '')?.[1] || /^\/album\/([0-9A-Za-z]{22})/.exec(camino())?.[1]; if (u) { const v = vista('album/' + u); if (a.name) { v.nombre = corto(a.name, 200); v.foto = foto(a.coverArt?.sources); v.de = corto(a.artists?.items?.[0]?.profile?.name, 100); abiertas.add('album/' + u); } llena(v, a.tracksV2, a.name ? a : { name: v.nombre, coverArt: { sources: [{ url: v.foto, width: 300 }] } }); } }
    const t = d.trackUnion; if (t?.uri) abiertas.add('track/' + String(t.uri).slice(14));
    const g = d.me?.library?.tracks; if (g?.items) { const v = vista('collection/tracks'); v.nombre ||= 'Tus me gusta'; abiertas.add('collection/tracks'); llena(v, g); }
    if (d.me?.libraryV3) { if (d.me.libraryV3.totalCount > totalMias) totalMias = d.me.libraryV3.totalCount; tuyas(d.me.libraryV3); }
  });
  // Los resultados de una búsqueda llegan cuando quieren, a veces después de haber pedido otra: cada respuesta se junta con lo que se buscó.
  const baja = s => String(s || '').toLowerCase().replace(/\s+/g, ' ').trim(), trae = window.fetch; window.fetch = function (u, i) {
    const p = trae.apply(this, arguments); try { const b = typeof i?.body === 'string' ? i.body : ''; if (!b.includes('searchTerm')) return p; const x = JSON.parse(b)?.variables?.searchTerm; if (typeof x !== 'string') return p; return p.then(r => { const lee = r.json; r.json = function () { const o = lee.apply(r, arguments); o.then(d => { const l = d?.data?.searchV2?.tracksV2?.items; if (Array.isArray(l)) hallazgo?.(l, baja(x)); }, () => { }); return o; }; return r; }); } catch { return p; }
  };

  /** Va a una página de Spotify y espera a que su botón de reproducir sea el de esa página, no el de la anterior. */
  async function abre(clave, vivo) {
    const antes = titulo(), t = ya(); abiertas.delete(clave); let hueco = !boton(); const nueva = ruta('/' + clave); if (!nueva) return hasta(() => (vivo(), boton()), 14000);
    const b = await hasta(() => { vivo(); const b = boton(); if (!b) { hueco = true; return null; } return hueco || abiertas.has(clave) || titulo() !== antes || ya() - t > 2500 ? b : null; }, 14000); if (b) await duerme(140); vivo(); return boton();
  }
  /** Pulsa y comprueba que de verdad cambió lo que suena. */
  async function pulsa(b, vivo) {
    for (let vez = 0; vez < 2; vez++) {
      const a = W.mira(), a0 = C.ahora, pagina = corto(titulo()); (typeof b === 'function' ? b() : b)?.click();
      const r = await hasta(() => { vivo(); if (sinCuenta() && q('[data-testid="dialog-root"]')) return 'cuenta'; const m = W.mira(); return m.toca && (!a.toca || m.titulo !== a.titulo || C.ahora !== a0 || m.pos + 3 < a.pos) ? 'si' : null; }, vez ? 9000 : 6000);
      if (r === 'cuenta') return { ok: false, por: 'cuenta' }; if (r) { const m = await hasta(() => { vivo(); const m = W.mira(); return m.toca && m.titulo !== a.titulo ? m : null; }, 2500) || W.mira(); return { ok: true, titulo: m.titulo, artista: m.artista, pagina }; }
    }
    return { ok: false, por: sinCuenta() ? 'cuenta' : 'no suena' };
  }
  /** Se pregunta antes de ir a una página, y dice cuándo las filas que se ven son ya las suyas y no las de la anterior. */
  const FILA = 'main [role="row"][aria-rowindex] [data-testid="tracklist-row"]', firma = () => qs(FILA + ' a[href*="/track/"]').slice(0, 4).map(a => a.href).join();
  const paginaDe = id => { const alli = decodeURI(camino()) === '/' + id, t0 = titulo(), f0 = firma(); let hueco = alli || !q(FILA); return () => { const f = q(FILA); if (!f) { hueco = true; return null; } return decodeURI(camino()) === '/' + id && (hueco || titulo() !== t0 && firma() !== f0) ? f : null; }; };
  /** La caja que se desplaza y contiene la lista. */
  const caja = () => { const m = q('main'); return m?.closest('[data-overlayscrollbars-viewport]') || qs('[data-overlayscrollbars-viewport]').find(e => m && e.contains(m)) || q('[data-aureola-caja]'); };
  function haciaFila(i) { const c = caja(), l = q('main [data-testid="playlist-tracklist"], main [data-testid="track-list"]'), f = q('main [role="row"] [data-testid="tracklist-row"]')?.parentElement; if (!c || !l) return; const alto = f?.offsetHeight || 56; c.scrollTop = l.getBoundingClientRect().top - c.getBoundingClientRect().top + c.scrollTop + Math.max(0, i) * alto - 90; }

  const sabe = {
    async nada() { return { ok: true }; },
    /** Busca canciones por nombre: las primeras que da Spotify. */
    async busca(o, vivo) {
      const txt = corto(o.texto, 120).replace(/[\/\\%?#]+/g, ' ').trim(); let l = null, vacia = 0; hallazgo = (s, de) => { if (de !== baja(txt)) return; if (s.length) { if (!l || s.length > l.length) l = s; } else vacia ||= ya(); }; const t = ya(), antes = qs('main [data-testid="tracklist-row"] a[href*="/track/"]').map(a => a.href).join(), nueva = ruta('/search/' + encodeURIComponent(txt) + '/tracks');
      const filas = () => qs('main [data-testid="tracklist-row"]').map(f => { const a = f.querySelector('a[href*="/track/"]'), s = /(\d+):(\d\d)\s*$/.exec(f.innerText.trim()); return { uri: 'spotify:track:' + (/track\/([0-9A-Za-z]{22})/.exec(a?.href || '')?.[1] || ''), titulo: corto(a?.innerText), artista: [...new Set([...f.querySelectorAll('a[href*="/artist/"]')].map(x => x.innerText))].join(', '), album: corto(f.querySelector('a[href*="/album/"]')?.innerText), foto: corto(f.querySelector('img')?.src).replace('00004851', '00001e02'), dur: s ? s[1] * 60 + +s[2] : 0, vale: true }; }).filter(x => x.uri.length === 36), cambiada = () => qs('main [data-testid="tracklist-row"] a[href*="/track/"]').map(a => a.href).join() !== antes;
      try { const r = await hasta(() => { vivo(); if (l) return l.map(x => cancion(x)); if (vacia && ya() - vacia > 1500) return []; if (!nueva || ya() - t > 3000 && cambiada()) { const f = filas(); if (f.length) return f; } return null; }, 11000); return r ? { ok: true, via: l ? 'datos' : 'filas', canciones: r.filter(x => x.vale && x.titulo).slice(0, 30) } : { ok: false, por: 'sin respuesta' }; } finally { hallazgo = null; }
    },
    /** Pone una canción. Con «espera», la deja preparada y pulsa justo cuando acaba la que suena. */
    async toca(o, vivo) {
      const clave = 'track/' + o.id; if (o.misma && C.ahora === 'spotify:track:' + o.id && W.mira().toca) { W.ir(0); return { ok: true, pagina: W.mira().titulo }; }
      if (!await abre(clave, vivo)) return { ok: false, por: sinCuenta() ? 'cuenta' : 'no abre' };
      if (o.espera) {
        canal.postMessage({ t: 'pide', n: o.n, paso: 'preparada' }); const de = W.mira().titulo; let resta = 99;
        for (; ;) { vivo(); const m = W.mira(); if (m.titulo !== de) { if (resta > 2) return { ok: false, por: 'cambio' }; break; } if (!m.toca) { if (m.dur > 0 && m.dur - m.pos < 0.6) break; await duerme(200); continue; } resta = m.dur - m.pos; if (resta <= 0.42) break; await duerme(Math.min(300, Math.max(25, (resta - 0.42) * 1000))); }
        if (camino() !== '/' + clave && !await abre(clave, vivo)) return { ok: false, por: 'no abre' };
      }
      return pulsa(boton, vivo);
    },
    /** Pone una lista o un disco tal cual, desde la canción que se diga. Desde ahí la cola ya es la de Spotify. */
    async lista(o, vivo) {
      if (!await abre(o.id, vivo)) return { ok: false, por: sinCuenta() ? 'cuenta' : 'no abre' }; const az = q('[data-testid="control-button-shuffle"]'); if (az && !az.disabled && (az.getAttribute('aria-checked') === 'true') !== !!o.azar) { az.click(); await duerme(250); }
      if (!o.pista) return pulsa(boton, vivo); const fila = () => { const f = qs('main [role="row"][aria-rowindex]').filter(r => r.querySelector('a[href*="/track/' + o.pista + '"]')); return f.sort((a, b) => Math.abs(a.getAttribute('aria-rowindex') - 2 - o.indice) - Math.abs(b.getAttribute('aria-rowindex') - 2 - o.indice))[0]; };
      let f = fila(); for (let k = 0; !f && k < 4; k++) { haciaFila(o.indice + [0, -6, 6, 0][k]); f = await hasta(() => (vivo(), fila()), 2500); } if (!f) return { ok: false, por: 'no esta en la lista' }; return pulsa(() => fila()?.querySelector('[role="gridcell"] button'), vivo);
    },
    /** Lee una lista entera en su orden: baja por ella hasta que la página ha recibido todas las canciones. */
    async copia(o, vivo) {
      const v = vista(o.id), fila = paginaDe(o.id); ruta('/' + o.id); let t = ya(); /* la pagina hace varias preguntas a la vez y alguna falla sin que la lista este mal: solo se cree si no llega nada mas */ const datos = () => v.total !== null && (v.C.size || !v.total) || v.mal && ya() - t > 5000 && !fila(); if (o.filas || !await hasta(() => (vivo(), fila(), datos() || ya() - t > 6000 && fila()), 16000)) if (!o.filas) return { ok: false, por: sinCuenta() ? 'cuenta' : 'sin respuesta' }; if (o.filas || !datos()) return sabe.filas(o, vivo, fila); if (v.mal && v.total === null) { vistas.delete(o.id); return { ok: false, por: v.mal }; }
      const cab = () => ({ t: 'pide', n: o.n, nombre: v.nombre, foto: v.foto, de: v.de, total: v.total }); canal.postMessage(cab()); let mal = 0, dadas = 0; const falta = () => { for (let i = 0; i < v.total; i++) if (!v.C.has(i)) return i; return -1; };
      const da = () => { const h = falta() < 0 ? v.total : falta(); while (dadas < h) { const l = []; for (; dadas < h && l.length < 100; dadas++) { const { uid, ...c } = v.C.get(dadas); l.push(c); } canal.postMessage({ t: 'pide', n: o.n, canciones: l, van: dadas, total: v.total }); } };
      for (let i; da(), (i = falta()) >= 0;) { vivo(); const n = v.C.size; haciaFila(i + (mal ? mal * 7 : 0)); if (await hasta(() => (vivo(), v.C.size !== n), 2600)) { mal = 0; await duerme(120); } else if (++mal > 5) break; }
      const c = caja(); if (c) c.scrollTop = 0; canal.postMessage(cab()); return { ok: falta() < 0, por: falta() < 0 ? '' : 'a medias', van: dadas };
    },
    /** Lo mismo, pero leyendo las filas que se ven en la página. Sirve para las listas cuyos datos llegan de otra forma. */
    async filas(o, vivo, fila) {
      if (!await hasta(() => (vivo(), fila()), 14000)) return { ok: false, por: sinCuenta() ? 'cuenta' : 'sin respuesta' }; const M = new Map(), rejilla = () => q('main [role="grid"][aria-rowcount]'), total = Math.max(0, (+rejilla()?.getAttribute('aria-rowcount') || 0) - 1), img = q('main [data-testid="entity-header"] img, main section img');
      const lee = () => { for (const r of qs('main [role="row"][aria-rowindex]')) { const i = r.getAttribute('aria-rowindex') - 2, a = r.querySelector('a[href*="/track/"]'), f = r.querySelector('[data-testid="tracklist-row"]'); if (i >= 0 && !f && !M.has(i) && o.id.startsWith('album/') && r.innerText.trim()) M.set(i, null); /* «Disco 1» ocupa una fila y no es una canción */ if (i < 0 || !f || M.has(i)) continue; const id = /track\/([0-9A-Za-z]{22})/.exec(a?.href || '')?.[1], s = /(\d+):(\d\d)\s*$/.exec(f.innerText.trim()), t = corto(a?.innerText || f.querySelector('[data-encore-id="text"][dir="auto"]')?.innerText); if (!t) continue; M.set(i, { uri: id ? 'spotify:track:' + id : '', titulo: t, artista: [...new Set([...f.querySelectorAll('a[href*="/artist/"]')].map(x => x.innerText))].join(', '), album: corto(f.querySelector('a[href*="/album/"]')?.innerText), foto: corto(f.querySelector('img')?.src).replace('00004851', '00001e02'), dur: s ? s[1] * 60 + +s[2] : 0, vale: !!id }); } };
      const falta = () => { for (let i = 0; i < total; i++) if (!M.has(i)) return i; return -1; }; canal.postMessage({ t: 'pide', n: o.n, nombre: corto(titulo(), 200), foto: corto(img?.src, 300), de: corto(q('main [data-testid="creator-link"]')?.innerText, 100), total }); let mal = 0, dadas = 0; lee();
      for (let i; (i = falta()) >= 0;) { vivo(); const n = M.size; haciaFila(i + mal * 3); if (await hasta(() => (vivo(), lee(), M.size !== n), 2500, 90)) mal = 0; else if (o.id.startsWith('album/') && (M.has(i + 1) || M.has(i + 2))) M.set(i, null); else if (++mal > 5) break; const h = falta() < 0 ? total : falta(), l = []; for (; dadas < h; dadas++) if (M.get(dadas)) l.push(M.get(dadas)); if (l.length) canal.postMessage({ t: 'pide', n: o.n, canciones: l, van: dadas, total }); }
      const h = falta() < 0 ? total || M.size : falta(), l = []; for (; dadas < h; dadas++) if (M.get(dadas)) l.push(M.get(dadas)); if (l.length) canal.postMessage({ t: 'pide', n: o.n, canciones: l, van: dadas, total }); const c = caja(); if (c) c.scrollTop = 0; return { ok: M.size > 0 && falta() < 0, por: falta() < 0 ? '' : 'a medias', via: 'filas', van: dadas };
    },
    /** Lo que Spotify enseña al entrar. Ya llegó al abrir la página; si es viejo, se vuelve a mirar. */
    async casa(o, vivo) {
      if (!casa.length || ya() - casaEn > 1800000) { const de = casaEn, t = ya(); if (camino() === '/' && casa.length) { ruta('/search'); await duerme(500); vivo(); } ruta('/'); await hasta(() => (vivo(), casaEn !== de || !casa.length && ya() - t > 2500 && tarjetas().length), casa.length ? 6000 : 14000); }
      let g = casa; if (!g.length) { const M = new Map(), junta = () => { for (const x of tarjetas()) { const y = M.get(x.titulo); if (!y || y.canciones.length + y.listas.length < x.canciones.length + x.listas.length) M.set(x.titulo, x); } }, c = caja(); junta(); for (let k = 0; k < 9 && !casa.length; k++) { vivo(); if (c) c.scrollTop += c.clientHeight * 0.8; await duerme(380); junta(); } if (c) c.scrollTop = 0; g = casa.length ? casa : [...M.values()]; } return g.length ? { ok: true, via: casa.length ? 'datos' : 'tarjetas', grupos: g.slice(0, 20) } : { ok: false, por: sinCuenta() ? 'cuenta' : 'sin respuesta' };
    },
    /** Tus listas, las de la columna de la izquierda de Spotify. */
    async mias(o, vivo) {
      if (sinCuenta()) return { ok: false, por: 'cuenta' }; const lee = () => { for (const e of qs('[id^="listrow-title-spotify:playlist:"]')) { const id = 'playlist/' + e.id.split(':')[2].slice(0, 22); if (!mias.has(id) && e.innerText) mias.set(id, { id, titulo: corto(e.innerText, 200), sub: '', foto: corto(e.closest('[role="row"],li,[data-encore-id="listRow"]')?.querySelector('img')?.src) }); } };
      const izq = () => q('#Desktop_LeftSidebar_Id [data-overlayscrollbars-viewport]') || q('nav [data-overlayscrollbars-viewport]'); await hasta(() => (vivo(), lee(), mias.size > 0), 12000); const c = izq(); if (c) { for (let k = 0, quieta = 0; k < 60 && quieta < 3; k++) { vivo(); const n = mias.size, y = c.scrollTop; c.scrollTop = y + c.clientHeight * 0.9; await duerme(320); lee(); quieta = mias.size === n && c.scrollTop === y ? quieta + 1 : mias.size === n ? quieta + 0.34 : 0; } c.scrollTop = 0; }
      return { ok: mias.size > 0, por: mias.size ? '' : 'sin respuesta', listas: [...mias.values()].slice(0, 400) };
    }
  };

  let turno = 0; const quita = n => () => { if (turno !== n) throw 'otro'; };
  canal.addEventListener('message', async e => {
    if (e.data?.que !== 'pide') return; const o = e.data.x || {}, n = turno = o.n; if (!Object.hasOwn(sabe, o.que)) return; let r;
    try { r = await sabe[o.que](o, quita(n)); } catch (x) { r = { ok: false, por: x === 'otro' ? 'otro' : 'error ' + corto(x?.message, 120) }; } canal.postMessage({ t: 'pide', n, fin: true, ...r });
  });
  // Avisa de cuándo la página está lista para pedirle cosas, y de si hay cuenta.
  let dicho = '', desde = 0; const avisa = () => { const lista = !!q('main') && document.readyState !== 'loading'; if (lista && !desde) desde = ya(); const cuenta = sinCuenta() ? 'no' : q('[data-testid="user-widget-link"]') || lista && ya() - desde > 6000 ? 'si' : '', k = lista + cuenta; if (k !== dicho) { dicho = k; canal.postMessage({ t: 'pide', listo: lista, cuenta }); } }; canal.postMessage({ t: 'pide', nace: true }); setInterval(avisa, 400);
})();
