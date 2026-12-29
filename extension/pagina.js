// Dentro de la página: usa lo que la propia página ya sabe hacer (pedir datos y tocar). No lee cookies ni contraseñas.
(() => {
  if (window.__aureola) return; window.__aureola = true;
  const app = () => document.querySelector('ytmusic-app'), rep = () => document.querySelector('#movie_player'), cfg = k => window.ytcfg?.get?.(k), dentro = () => { const x = cfg('LOGGED_IN'); return x === undefined ? null : !!x; }; // null = la página todavía no lo sabe
  const hacer = {
    async pedir({ ruta, cuerpo }) { const red = app()?.networkManager; if (!red) throw new Error('la página aún no está lista'); if (ruta !== '/browse' && ruta !== '/search') throw new Error('ruta no permitida'); return await red.fetch(ruta, cuerpo); },
    async tocar({ v, lista, azar }) {
      const e = azar && lista ? { watchPlaylistEndpoint: { playlistId: lista, params: 'wAEB8gECKAE%3D' } } : v ? { watchEndpoint: { videoId: v, ...(lista ? { playlistId: lista } : {}) } } : { watchPlaylistEndpoint: { playlistId: lista } };
      app().dispatchEvent(new CustomEvent('yt-navigate', { bubbles: true, composed: true, detail: { endpoint: e } })); return true;
    },
    // La cola se cambia con las mismas órdenes que usa la página al arrastrar una canción. Solo cambia lo que va a sonar; ninguna lista de tu cuenta.
    async cambiar({ que, v, tras }) {
      const e = document.querySelector('ytmusic-player-queue')?.queue?.store?.store, q = e?.getState?.()?.queue; if (!q?.items) throw new Error('la página aún no tiene cola'); const i = q.selectedItemIndex, busca = x => { for (let k = i + 1; k < q.items.length; k++) if (una(q.items[k])?.v === x) return k; return -1; }, de = busca(v);
      if (de < 0) throw new Error('esa canción ya no está en la cola'); if (que === 'ir') e.dispatch({ type: 'SET_INDEX', payload: de }); else if (que === 'quitar') e.dispatch({ type: 'REMOVE_ITEM', payload: de }); else { let a = tras ? busca(tras) : i; if (tras && a < 0) a = i; e.dispatch({ type: 'MOVE_ITEM', payload: { fromIndex: de, toIndex: de < a ? a : a + 1 } }); } return true;
    },
    async pausar() { rep()?.pauseVideo?.(); return true; },
    async arranca() { const v = document.querySelector('video'); return { listo: v?.readyState || 0, oculta: document.visibilityState === 'hidden' }; },
    async cuenta() { if (dentro() === null || !app()?.networkManager) throw new Error('la página aún no está lista'); return { sesion: dentro() }; }
  };
  window.addEventListener('message', async e => {
    const m = e.data; if (e.source !== window || m?.aureola !== 'pedir' || !Object.hasOwn(hacer, m.que)) return; let r;
    try { r = { ok: await hacer[m.que](m.datos || {}) }; } catch (x) { r = { error: String(x?.message || x) }; }
    window.postMessage({ aureola: 'respuesta', id: m.id, ...r }, location.origin);
  });
  // La cola tal como la tiene la página, con azar, radios y mezclas: la de ahora, la de antes y las que siguen.
  const texto = t => t?.runs?.map(r => r.text).join('') || t?.simpleText || '';
  const una = i => { const r = i?.playlistPanelVideoRenderer || i?.playlistPanelVideoWrapperRenderer?.primaryRenderer?.playlistPanelVideoRenderer; if (!r?.videoId) return null; const f = r.thumbnail?.thumbnails || []; return { v: r.videoId, titulo: texto(r.title), artista: texto(r.shortBylineText), foto: (f.find(x => x.width >= 220) || f[f.length - 1])?.url || '', dur: texto(r.lengthText).split(':').reduce((a, b) => a * 60 + +b, 0) || 0 }; };
  function cola() {
    const q = document.querySelector('ytmusic-player-queue')?.queue?.store?.store?.getState?.()?.queue, i = q?.selectedItemIndex; if (!(i >= 0) || !q.items?.length) return { hayAntes: false, pistas: [] };
    const l = [...q.items, ...(q.automixItems || [])], ahora = una(l[i]), ant = una(l[i - 1]), luego = l.slice(i + 1, i + 51); if (q.repeatMode === 'ALL' && luego.length < 8) luego.push(...q.items.slice(0, Math.min(i, 8 - luego.length)));
    return ahora ? { hayAntes: !!ant, pistas: [ahora, ant, ...luego.map(una)].filter(Boolean) } : { hayAntes: false, pistas: [] };
  }
  let antes = '', colaAntes = '';
  setInterval(() => {
    const p = rep(); if (!p?.getVideoData) return; const d = p.getVideoData() || {}, x = { v: d.video_id || '', lista: d.list || '', sonando: (() => { const y = document.querySelector('video'); return !!y && !y.paused && y.readyState > 1; })(), anuncio: !!p.classList?.contains('ad-showing'), sesion: dentro() }, k = JSON.stringify(x);
    if (k !== antes) { antes = k; window.postMessage({ aureola: 'estado', ...x }, location.origin); }
    let c; try { c = cola(); } catch { return; } const kc = JSON.stringify(c); if (kc !== colaAntes) { colaAntes = kc; window.postMessage({ aureola: 'cola', ...c }, location.origin); }
  }, 700);
})();
