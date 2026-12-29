// Solo en el Brave de Aureola: el cable entre el adaptador de la página y la extensión.
(() => {
  if (window.top !== window || window.__aureolaCanal) return; const oyen = [];
  window.__aureolaCanal = { postMessage: x => window.postMessage({ aureola: 'web', dato: x }, location.origin), addEventListener: (_, f) => oyen.push(f) };
  window.addEventListener('message', e => { const m = e.data; if (e.source === window && m?.aureola === 'mando') for (const f of oyen) f({ data: { que: m.que, x: m.x } }); });
})();
