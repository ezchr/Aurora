chrome.runtime.sendMessage({ t: 'como' }).then(r => {
  const si = !!r?.conectada; document.getElementById('p').className = si ? 'si' : ''; document.getElementById('t').textContent = si ? 'Conectada con Aureola' : 'Aureola no está abierta';
  document.getElementById('d').textContent = si ? 'Tus listas están en Biblioteca, YouTube Music.' : 'Abre Aureola y se conecta sola en unos segundos.';
});
