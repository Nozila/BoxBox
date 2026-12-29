'use strict';
// Talking by voice, hands free. The microphone only opens when the person taps the button and closes with this screen. Each sentence goes to their computer, which understands it and answers with its own voice.
/** Cuts what the microphone gives into sentences: it starts when somebody speaks and ends with a moment of silence. */
class Ear {
  constructor(rate) { this.rate = rate; this.floor = .004; this.reset(); }
  reset() { this.before = []; this.parts = null; this.loud = this.quiet = 0; }
  /** Takes a piece of sound. Gives the whole sentence when it ends, null before that. */
  feed(piece) {
    let e = 0; for (const x of piece) e += x * x; const level = Math.sqrt(e / piece.length), long = piece.length / this.rate, voice = level > Math.max(.01, this.floor * 3); this.level = Math.min(1, level * 9);
    if (!voice) this.floor += (level - this.floor) * .08; const mine = Float32Array.from(piece);
    if (!this.parts) { this.before.push(mine); if (this.before.length * long > .45 && this.before.length > 1) this.before.shift(); this.loud = voice ? this.loud + long : 0; if (this.loud < .12) return null; this.parts = this.before; this.before = []; this.said = this.loud; this.quiet = 0; return null; }
    this.parts.push(mine); if (voice) { this.said += long; this.quiet = 0; } else this.quiet += long; const all = this.parts.length * long; if (this.quiet < .85 && all < 30) return null; const enough = this.said >= .25, parts = this.parts; this.reset(); if (!enough) return null;
    const o = new Float32Array(parts.reduce((n, p) => n + p.length, 0)); let at = 0; for (const p of parts) { o.set(p, at); at += p.length; } return o;
  }
}
/** The sound as a file, at 16 thousand samples a second, which is what understanding speech needs. */
function wav(s, rate) {
  const to = 16000, n = Math.floor(s.length * to / rate), b = new DataView(new ArrayBuffer(44 + n * 2)), put = (at, t) => [...t].forEach((c, i) => b.setUint8(at + i, c.charCodeAt(0))), step = rate / to; put(0, 'RIFF'); b.setUint32(4, 36 + n * 2, true); put(8, 'WAVEfmt '); b.setUint32(16, 16, true); b.setUint16(20, 1, true); b.setUint16(22, 1, true); b.setUint32(24, to, true); b.setUint32(28, to * 2, true); b.setUint16(32, 2, true); b.setUint16(34, 16, true); put(36, 'data'); b.setUint32(40, n * 2, true);
  for (let i = 0; i < n; i++) { const from = Math.floor(i * step), end = Math.max(from + 1, Math.min(s.length, Math.floor((i + 1) * step))); let v = 0; for (let k = from; k < end; k++) v += s[k]; b.setInt16(44 + i * 2, Math.max(-1, Math.min(1, v / (end - from))) * 32767, true); } return new Uint8Array(b.buffer);
}
const Live = {
  on: false, is: '', line: [], after: '', turn: 0,
  ready() { const m = $('mic'); $('smic').hidden = m.hidden = !(isSecureContext && navigator.mediaDevices && navigator.mediaDevices.getUserMedia && (window.AudioContext || window.webkitAudioContext)); m.onclick = () => this.open(); $('liveend').onclick = () => this.close(); $('orb').onclick = () => { if (this.is === 'speak') this.hush(); }; document.addEventListener('visibilitychange', () => { if (document.hidden) this.close(); }); addEventListener('keydown', e => { if (e.key === 'Escape') this.close(); }); },
  show(is, said) { this.is = is; const d = $('live'); d.dataset.is = is; $('livenow').textContent = L(is === 'listen' ? 'Ouvindo' : is === 'think' ? 'Pensando' : 'Falando'); $('livehow').textContent = L(is === 'speak' ? 'Toque no círculo para interromper.' : is === 'listen' ? 'Fale quando quiser. O microfone só fica aberto com esta tela aberta.' : ''); if (said != null) $('livesaid').textContent = said; },
  async open() {
    if (this.on) return; if (off) { toast(L('A voz precisa do computador ligado.')); return; } this.on = true; const turn = ++this.turn, sound = this.sound = new (window.AudioContext || window.webkitAudioContext)(); sound.resume(); let mic; try { mic = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true, channelCount: 1 } }); } catch (e) { this.on = false; sound.close(); toast(L('O celular não deixou usar o microfone. Libere nos ajustes dele.')); return; }
    if (turn !== this.turn || !this.on) { mic.getTracks().forEach(t => t.stop()); return; } this.mic = mic; const ear = new Ear(sound.sampleRate), from = sound.createMediaStreamSource(mic), node = this.node = sound.createScriptProcessor(4096, 1, 1); node.onaudioprocess = e => { if (this.is !== 'listen') { ear.reset(); return; } const s = ear.feed(e.inputBuffer.getChannelData(0)); $('orb').style.setProperty('--loud', ear.level.toFixed(2)); if (s) this.heard(s, sound.sampleRate); }; from.connect(node); node.connect(sound.destination);
    this.line = []; this.after = heard.length ? heard[heard.length - 1].time + heard[heard.length - 1].text : ''; $('live').hidden = false; this.show('listen', ''); $('liveend').focus(); if (navigator.wakeLock) navigator.wakeLock.request('screen').then(w => { if (this.on && turn === this.turn) this.awake = w; else w.release(); }).catch(() => { });
  },
  close() { if (!this.on) return; this.on = false; this.turn++; this.is = ''; this.hush(); if (this.node) this.node.onaudioprocess = null; if (this.mic) this.mic.getTracks().forEach(t => t.stop()); if (this.sound) this.sound.close().catch(() => { }); if (this.awake) this.awake.release().catch(() => { }); this.node = this.mic = this.sound = this.awake = null; $('live').hidden = true; $(standing ? 'smic' : 'mic').focus(); },
  async heard(s, rate) {
    const turn = this.turn; this.show('think'); $('orb').style.setProperty('--loud', 0); try { const b = wav(s, rate); let t = ''; for (let i = 0; i < b.length; i += 8192) t += String.fromCharCode(...b.subarray(i, i + 8192)); const r = await send('/api/voice', { sound: btoa(t) }); if (turn !== this.turn) return; if (r.status === 409) { this.close(); toast(L('Falta o pacote de voz no computador, ou a chave do Google Gemini. Está em Ajustes, Voz e IA.')); return; } if (!r.ok) { this.show('listen', L('O computador não conseguiu ouvir isso. Pode repetir?')); return; } const said = r.ok ? (await r.json()).text : ''; if (turn !== this.turn) return; if (!said) { this.show('listen', L('Não entendi. Pode repetir?')); return; } this.show('think', said); this.since = Date.now(); if (await act('/api/say', { text: said }) === false && turn === this.turn) this.show('listen', L('O computador não recebeu esse pedido.')); }
    catch (e) { if (turn !== this.turn) return; if (e.message === 'pair') { this.close(); return; } this.show('listen', L('Não consegui falar com o computador.')); }
  },
  /** Every time the conversation changes: what is new and is not from the person gets spoken, in order. */
  reply(all) { if (!this.on) return; const at = all.map(l => l.time + l.text).lastIndexOf(this.after), fresh = at < 0 ? all.slice(-1) : all.slice(at + 1); if (!fresh.length) return; const l = all[all.length - 1]; this.after = l.time + l.text; this.line.push(...fresh.filter(x => !x.mine)); if (this.line.length && !this.saying) this.speak(); },
  /** Called at every look at the computer: with nothing left to say or to wait for, it listens again. */
  rest(s) { if (this.on && this.is === 'think' && !this.saying && !this.line.length && !s.think && (!s.agent || s.agent.ask) && Date.now() - this.since > 2500) this.show('listen'); },
  async speak() {
    this.saying = true; const turn = this.turn; try { while (this.on && turn === this.turn && this.line.length) { const l = this.line.shift(); this.show('speak', l.text); await this.voice(l); } } finally { this.saying = false; } if (this.on && turn === this.turn) this.show(state && (state.think || state.agent && !state.agent.ask) ? 'think' : 'listen');
  },
  async voice(l) {
    let b = null; try { const r = await send('/api/speak', { time: l.time, text: l.text }); if (r.status === 200) b = await this.sound.decodeAudioData(await r.arrayBuffer()); } catch (e) { } if (!this.on || this.is !== 'speak') return;
    if (b) return new Promise(good => { const p = this.sound.createBufferSource(); p.buffer = b; p.connect(this.sound.destination); this.end = () => { this.end = null; try { p.stop(); } catch (e) { } good(); }; p.onended = () => { if (this.end) this.end(); }; p.start(); });
    const own = window.speechSynthesis && speechSynthesis.getVoices().find(v => v.localService && v.lang.replace('_', '-').toLowerCase().startsWith(LOC().slice(0, 2))); if (!own) return new Promise(good => { const t = setTimeout(good, Math.min(9000, 1200 + l.text.length * 55)); this.end = () => { this.end = null; clearTimeout(t); good(); }; });
    return new Promise(good => { const u = new SpeechSynthesisUtterance(l.text.replace(/https?:\/\/\S+/g, '').slice(0, 1200)); u.voice = own; u.lang = own.lang; this.end = () => { this.end = null; speechSynthesis.cancel(); good(); }; u.onend = u.onerror = () => { if (this.end) this.end(); }; speechSynthesis.speak(u); });
  },
  hush() { this.line = []; if (this.end) this.end(); }
};
window.Live = Live;
