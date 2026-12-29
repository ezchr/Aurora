// Traduce con Bergamot, el motor de Firefox (Mozilla, MPL 2.0). Todo pasa en esta PC: la letra no sale de aqui.
importScripts('bergamot-translator.js');
let motor = null, servicio = null; const modelos = new Map();
const arranca = () => motor ??= new Promise((si, no) => { const m = loadBergamot({ INITIAL_MEMORY: 234291200, print() { }, printErr() { }, onAbort: () => no(new Error('el motor se cerro')), locateFile: f => f, onRuntimeInitialized() { servicio = new m.BlockingService({ cacheSize: 0 }); si(m); } }); });
async function memoria(B, url, al) { const r = await fetch(url); if (!r.ok) throw new Error('falta ' + url); const b = new Uint8Array(await r.arrayBuffer()), a = new B.AlignedMemory(b.length, al); a.getByteArrayView().set(b); return a; }
async function modelo(B, p) {
  if (modelos.has(p.par)) return modelos.get(p.par); if (modelos.size >= 3) { const [k, v] = modelos.entries().next().value; v.delete(); modelos.delete(k); }
  const [de, a] = p.par.split('>'), voc = new B.AlignedMemoryList(); for (const v of p.vocab) voc.push_back(await memoria(B, v, 64));
  const cfg = Object.entries({ 'beam-size': '1', normalize: '1.0', 'word-penalty': '0', 'max-length-break': '128', 'mini-batch-words': '1024', workspace: '128', 'max-length-factor': '2.0', 'skip-cost': 'true', 'cpu-threads': '0', quiet: 'true', 'quiet-translation': 'true', 'gemm-precision': p.suma ? 'int8shiftAll' : 'int8shiftAlphaAll', alignment: 'soft' }).map(([k, v]) => k + ': ' + v).join('\n');
  const m = new B.TranslationModel(de, a, cfg, await memoria(B, p.modelo, 256), p.lex ? await memoria(B, p.lex, 64) : null, voc, null); modelos.set(p.par, m); return m;
}
let cola = Promise.resolve(); onmessage = e => { const x = e.data; cola = cola.then(async () => {
  try {
    const B = await arranca(), ms = []; for (const p of x.pasos) ms.push(await modelo(B, p)); const sale = [];
    for (let i = 0; i < x.lineas.length; i += 8) { // de ocho en ocho, para ir ensenando
      const l = x.lineas.slice(i, i + 8), t = new B.VectorString(), o = new B.VectorResponseOptions(); for (const s of l) { t.push_back(s); o.push_back({ qualityScores: false, alignment: false, html: false }); }
      const r = ms.length > 1 ? servicio.translateViaPivoting(ms[0], ms[1], t, o) : servicio.translate(ms[0], t, o); for (let j = 0; j < r.size(); j++) sale.push(r.get(j).getTranslatedText()); r.delete?.(); t.delete(); o.delete();
    }
    postMessage({ n: x.n, ok: true, lineas: sale });
  } catch (z) { postMessage({ n: x.n, ok: false, por: String(z?.message || z) }); }
}); };
