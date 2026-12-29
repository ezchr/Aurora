// Se pone en la web de música que elijas. Solo mira qué suena y le pasa los botones: no toca cuentas, contraseñas ni anuncios.
(() => {
  if (window.top !== window || window.__aureolaWeb) return; const canal = window.chrome?.webview || window.__aureolaCanal; if (!canal) return; const yo = window.__aureolaWeb = {};
  const mandos = {}, medios = new Set(); let marca = null, factor = 1, nivel = 1;
  const MS = window.MediaSession?.prototype;
  if (MS) {
    const poner = MS.setActionHandler, sitio = MS.setPositionState;
    MS.setActionHandler = function (q, f) { mandos[q] = f; return poner.call(this, q, f); };
    MS.setPositionState = function (x) { marca = x?.duration ? { pos: x.position || 0, dur: x.duration, vel: x.playbackRate || 1, en: performance.now() } : null; return sitio.apply(this, arguments); };
  }
  const HM = HTMLMediaElement.prototype, tocar = HM.play, vol = Object.getOwnPropertyDescriptor(HM, 'volume'), quiere = new WeakMap();
  // Con los efectos puestos, la web suena bajito y Aureola saca el sonido ya mezclado. La web no se entera y nada queda guardado.
  Object.defineProperty(HM, 'volume', { configurable: true, enumerable: true, get() { return quiere.has(this) ? quiere.get(this) : vol.get.call(this); }, set(v) { vol.set.call(this, v * factor * nivel); quiere.set(this, v); medios.add(this); } });
  HM.play = function () { medios.add(this); bajar(this); return tocar.apply(this, arguments); };
  function ponerFactor(f) { for (const m of todos()) if (!quiere.has(m)) quiere.set(m, vol.get.call(m)); factor = f; for (const m of todos()) vol.set.call(m, quiere.get(m) * factor * nivel); canal.postMessage({ t: 'factor', x: factor, v: nivel }); }
  /** Un sonido que la web acaba de crear: que nazca ya con el volumen puesto en Aureola. */
  function bajar(m) { if (factor * nivel !== 1 && !quiere.has(m)) { quiere.set(m, vol.get.call(m)); vol.set.call(m, quiere.get(m) * factor * nivel); } }
  function todos() { for (const m of document.querySelectorAll('video,audio')) medios.add(m); return [...medios]; }
  const suena = m => !m.paused && !m.ended && m.readyState > 1, elige = () => { const l = todos().filter(m => m.readyState > 0); return l.filter(suena).sort((a, b) => (b.duration || 0) - (a.duration || 0))[0] || l.sort((a, b) => (b.duration || 0) - (a.duration || 0))[0]; };
  const limpio = s => String(s || '').slice(0, 300);
  function mira() {
    const md = navigator.mediaSession?.metadata, m = elige(), toca = m ? suena(m) : navigator.mediaSession?.playbackState === 'playing', foto = [...(md?.artwork || [])].sort((a, b) => (parseInt(b.sizes) || 0) - (parseInt(a.sizes) || 0))[0]?.src || '';
    let pos = m?.currentTime || 0, dur = isFinite(m?.duration) ? m.duration : 0; if (marca) { dur = marca.dur; pos = marca.pos + (toca ? (performance.now() - marca.en) / 1000 * marca.vel : 0); if (m && isFinite(m.duration) && Math.abs(m.duration - dur) < 1.5) pos = m.currentTime; }
    return { t: 'sonando', titulo: limpio(md?.title), artista: limpio(md?.artist), album: limpio(md?.album), foto: /^https:/.test(foto) ? foto.slice(0, 900) : '', pos: Math.min(pos, dur || pos), dur, toca: !!toca, medio: !!m && suena(m), anuncio: !!document.querySelector('#movie_player.ad-showing') };
  }
  document.addEventListener('play', e => { if (e.target instanceof HTMLMediaElement) bajar(e.target); }, true);
  let antes = '', espera = 0, ultima = 0;
  setInterval(() => {
    for (const m of todos()) bajar(m);
    let x; try { x = mira(); } catch { return; } const k = [x.titulo, x.artista, x.foto, x.toca, x.anuncio, Math.round(x.dur)].join('|'), ya = performance.now(), salto = Math.abs(x.pos - (ultima + (x.toca ? (ya - espera) / 1000 : 0))) > 0.12;
    if (k !== antes || salto || ya - espera > (x.titulo ? 2000 : 1500)) { antes = k; ultima = x.pos; espera = ya; canal.postMessage(x); }
  }, 350);
  const ir = s => { const m = elige(); if (mandos.seekto) mandos.seekto({ action: 'seekto', seekTime: s }); else if (m) m.currentTime = s; };
  yo.mira = mira; yo.ir = ir; // para pide_spotify.js
  const hacer = {
    pausa() { const x = mira(), q = x.toca ? 'pause' : 'play', m = elige(); if (mandos[q]) mandos[q]({ action: q }); else if (m) x.toca ? m.pause() : m.play(); },
    parar() { if (mira().toca) hacer.pausa(); },
    sig() { mandos.nexttrack?.({ action: 'nexttrack' }); }, ant() { mandos.previoustrack?.({ action: 'previoustrack' }); },
    antes() { if (mira().pos > 2.5) { ir(0); setTimeout(hacer.ant, 350); } else hacer.ant(); }, ir(x) { const d = mira().dur; if (d > 0) ir(d * x); }, factor(x) { ponerFactor(Math.min(1, Math.max(0.001, x))); }, volumen(x) { nivel = Math.min(1, Math.max(0, x)); ponerFactor(factor); }
  };
  setTimeout(() => canal.postMessage({ t: 'factor', x: factor, v: nivel }), 400); // página nueva: su volumen está sin bajar
  canal.addEventListener('message', e => { const q = e.data?.que; if (q === 'ruta') { const u = new URL(String(e.data.x), location.origin); if (u.origin === location.origin) { history.pushState({}, '', u.pathname + u.search); window.dispatchEvent(new PopStateEvent('popstate', { state: {} })); } return; } if (Object.hasOwn(hacer, q)) try { hacer[q](+e.data.x || 0); } catch { } });
})();
