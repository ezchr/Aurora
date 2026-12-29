// Pasa mensajes entre la página y la extensión. Nada más.
(() => {
  window.__aureolaFuera?.(); // si ya había otra copia en esta página, se quita: dos copias darían cada orden dos veces
  const pend = new Map(); let n = 0;
  const oye = e => {
    const m = e.data; if (e.source !== window || e.origin !== location.origin || !m) return;
    if (m.aureola === 'respuesta' && pend.has(m.id)) { pend.get(m.id)({ ok: m.ok, error: m.error }); pend.delete(m.id); }
    else if (m.aureola === 'web') { try { chrome.runtime.sendMessage({ t: 'web', dato: m.dato }).catch(() => { }); } catch { } }
    else if (m.aureola === 'cola') { try { chrome.runtime.sendMessage({ t: 'cola', hayAntes: m.hayAntes, pistas: m.pistas }).catch(() => { }); } catch { } }
    else if (m.aureola === 'estado') { try { chrome.runtime.sendMessage({ t: 'estado', v: m.v, lista: m.lista, sonando: m.sonando, anuncio: m.anuncio, sesion: m.sesion }).catch(() => { }); } catch { /* la extensión se actualizó: esta copia ya no sirve */ } }
  }, atiende = (m, _, responde) => {
    if (m?.t === 'mando') { window.postMessage({ aureola: 'mando', que: m.que, x: m.x }, location.origin); return; }
    if (m?.t !== 'pagina') return; const id = `${Date.now()}_${++n}`; pend.set(id, responde); window.postMessage({ aureola: 'pedir', id, que: m.que, datos: m.datos }, location.origin);
    setTimeout(() => { if (pend.delete(id)) responde({ error: 'la página no respondió' }); }, 14000); return true;
  };
  window.addEventListener('message', oye); chrome.runtime.onMessage.addListener(atiende); window.__aureolaFuera = () => { window.removeEventListener('message', oye); try { chrome.runtime.onMessage.removeListener(atiende); } catch { } };
})();
