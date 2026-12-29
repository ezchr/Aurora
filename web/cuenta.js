// ¿Hay una cuenta dentro? Se mira solo si la página enseña su botón de iniciar sesión. Ni nombres, ni correos, ni contraseñas.
(() => {
  if (window.top !== window || window.__aureolaCuenta) return; const canal = window.chrome?.webview || window.__aureolaCanal; if (!canal) return; window.__aureolaCuenta = true;
  const B = [['aureola.example', '[data-testid="login-button"]'], ['spotify.com', '[data-testid="login-button"]'], ['soundcloud.com', '.loginButton, a[href="/signin"]'], ['music.amazon.', '#signInButton, [href*="forceSignIn"]'], ['music.apple.com', '[data-testid="sign-in-button"], button.signin'], ['deezer.com', '#topbar-login-button, #burger-login-link']], sel = B.find(([h]) => location.hostname.includes(h))?.[1]; if (!sel) return;
  const boton = () => [...document.querySelectorAll(sel)].find(e => e.getClientRects().length) || document.querySelector(sel); let dicho = '', desde = 0;
  setInterval(() => { if (document.readyState !== 'complete' || document.querySelectorAll('*').length < 40) return; desde ||= performance.now(); const x = boton() ? 'no' : performance.now() - desde > 6000 ? 'si' : ''; if (x && x !== dicho) { dicho = x; canal.postMessage({ t: 'cuenta', cuenta: x }); } }, 500);
  /** El mismo botón que pulsarías tú para entrar. */
  canal.addEventListener('message', async e => { if (e.data?.que !== 'entrar') return; for (let i = 0; i < 60; i++) { const b = boton(); if (b) { const u = b.getAttribute?.('href'); if (u && /^(https:|\/)/.test(u)) location.href = new URL(u, location.href).href; else b.click(); return; } await new Promise(r => setTimeout(r, 250)); } });
})();
