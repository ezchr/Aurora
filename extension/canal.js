// Solo en el Brave de Aurora: el cable entre el adaptador de la página y la extensión.
(() => {
  if (window.top !== window || window.__auroraCanal) return; const oyen = [];
  window.__auroraCanal = { postMessage: x => window.postMessage({ aurora: 'web', dato: x }, location.origin), addEventListener: (_, f) => oyen.push(f) };
  window.addEventListener('message', e => { const m = e.data; if (e.source === window && m?.aurora === 'mando') for (const f of oyen) f({ data: { que: m.que, x: m.x } }); });
})();
