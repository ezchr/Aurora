chrome.runtime.sendMessage({ t: 'como' }).then(r => {
  const si = !!r?.conectada; document.getElementById('p').className = si ? 'si' : ''; document.getElementById('t').textContent = si ? 'Conectada con Aurora' : 'Aurora no está abierta';
  document.getElementById('d').textContent = si ? 'Tus listas están en Biblioteca, YouTube Music.' : 'Abre Aurora y se conecta sola en unos segundos.';
});
