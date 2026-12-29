// La cola de Spotify, tal como la recibe su propia página: la de ahora, la de antes y las que siguen de verdad, con aleatorio incluido.
// Solo se miran los mensajes que traen la lista de canciones; ni cuentas ni llaves, y no se cambia nada.
(() => {
  if (window.top !== window || window.__aureolaCola) return; const canal = window.chrome?.webview || window.__aureolaCanal; if (!canal) return; const yo = window.__aureolaCola = { ahora: '', oyen: [] }; /* oyen: pide_spotify.js, que lee listas y búsquedas */
  const corto = (s, n = 300) => String(s ?? '').slice(0, n);
  const una = t => { const m = t.metadata || {}, f = corto(m.image_url || m.image_large_url, 200); return { uri: corto(t.uri, 80), titulo: corto(m.title), artista: corto(m.artist_name), foto: f.startsWith('spotify:image:') ? 'https://i.scdn.co/image/' + f.slice(14) : f }; };
  /** Los mismos filtros que usa la página para enseñar su cola: fuera separadores, escondidas, quitadas y anuncios. */
  function valen(l, repite) { const r = []; let corte = false; for (const t of l || []) { const m = t?.metadata || {}, u = t?.uri || ''; if (u === 'spotify:delimiter' || u.startsWith('spotify:meta:')) { corte = true; continue; } if (corte && !repite || m.hidden === 'true' || m.hidden_in_queue === 'true' || t?.removed?.length || !/^spotify:(track|episode):[0-9A-Za-z]{22}$/.test(u)) continue; r.push(t); } return r; }
  let antes = '';
  function mira(o) {
    if (o?.data) for (const f of yo.oyen) try { f(o); } catch { }
    try {
      if (!o || typeof o !== 'object') return; const p = (o.player_state ? o : o.payloads?.[0]?.cluster || o.cluster)?.player_state; if (!p?.track?.uri || !Array.isArray(p.next_tracks)) return;
      yo.ahora = String(p.track.uri); const re = !!p.options?.repeating_context, x = { t: 'cola', ahora: una(p.track), anuncio: yo.ahora.startsWith('spotify:ad:'), antes: valen(p.prev_tracks, true).slice(-1).map(una), luego: valen(p.next_tracks, re).slice(0, 40).map(una) }, k = JSON.stringify(x); if (k !== antes) { antes = k; canal.postMessage(x); }
    } catch { }
  }
  const lee = JSON.parse; JSON.parse = function () { const r = lee.apply(this, arguments); if (r && typeof r === 'object') mira(r); return r; };
  const rj = Response.prototype.json; Response.prototype.json = function () { const r = rj.apply(this, arguments); r.then(mira, () => { }); return r; };
  const manda = XMLHttpRequest.prototype.send; XMLHttpRequest.prototype.send = function () { this.addEventListener('load', () => { if (this.responseType === 'json') mira(this.response); }); return manda.apply(this, arguments); };
})();
