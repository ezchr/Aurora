// El reproductor oficial de Spotify (Web Playback SDK). La llave la da Aureola y no se guarda aquí.
const mandar = x => window.chrome.webview.postMessage(x), pide = []; let rep = null, estado = null, en = 0; const de = id => document.getElementById(id);
const pista = t => t && { uri: t.uri || '', titulo: t.name || '', artista: (t.artists || []).map(a => a.name).join(', '), album: t.album?.name || '', foto: [...(t.album?.images || [])].sort((a, b) => Math.abs((a.width || 300) - 300) - Math.abs((b.width || 300) - 300))[0]?.url || '', dur: (t.duration_ms || 0) / 1000 };
function contar() {
  const s = estado, w = s?.track_window, p = pista(w?.current_track); if (!p) { mandar({ t: 'sonando', titulo: '' }); return; }
  mandar({ t: 'sonando', ...p, dur: (s.duration || 0) / 1000 || p.dur, pos: (s.position + (s.paused ? 0 : performance.now() - en)) / 1000, toca: !s.paused && !s.loading, medio: false, anuncio: false, lista: s.context?.uri || '', antes: w.previous_tracks.map(pista).slice(-1), luego: w.next_tracks.map(pista) });
  de('titulo').textContent = p.titulo; de('artista').textContent = p.artista; de('foto').hidden = !p.foto; de('foto').src = p.foto; de('enlace').hidden = false; de('enlace').href = 'https://open.spotify.com/track/' + p.uri.split(':').pop();
}
window.onSpotifyWebPlaybackSDKReady = () => {
  rep = new Spotify.Player({ name: 'Aureola', volume: 1, getOAuthToken: f => { pide.push(f); mandar({ t: 'llave' }); } });
  rep.addListener('ready', x => { mandar({ t: 'listo', aparato: x.device_id }); de('artista').textContent = 'Elige una canción en la biblioteca de Aureola'; }); rep.addListener('not_ready', () => mandar({ t: 'fuera' }));
  for (const [e, m] of [['initialization_error', 'arranque'], ['authentication_error', 'cuenta'], ['account_error', 'premium'], ['playback_error', 'tocar']]) rep.addListener(e, x => mandar({ t: 'error', cual: m, texto: String(x.message || '').slice(0, 200) }));
  rep.addListener('player_state_changed', s => { estado = s; en = performance.now(); contar(); }); rep.connect();
};
setInterval(() => { if (estado && !estado.paused) contar(); }, 4000);
window.chrome.webview.addEventListener('message', async e => {
  const { que, x } = e.data || {}; if (que === 'llave') { for (const f of pide.splice(0)) f(String(x)); return; } if (!rep) return;
  if (que === 'pausa') rep.togglePlay(); else if (que === 'parar') rep.pause(); else if (que === 'sig') rep.nextTrack(); else if (que === 'ant') rep.previousTrack(); else if (que === 'antes') { await rep.seek(0); rep.previousTrack(); } else if (que === 'ir' && estado) rep.seek(Math.round(estado.duration * x)); else if (que === 'volumen') rep.setVolume(Math.min(1, Math.max(0, +x || 0))); else if (que === 'activar') rep.activateElement?.();
});
