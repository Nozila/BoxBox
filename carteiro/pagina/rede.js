'use strict';
// The network of Box Box, on the side of the phone. The introduction follows the Noise framework (IK, and IKpsk1 for the first time) and every calculation is done by the browser itself.
// The other side is src/Net.cs. The relay in the middle only sees packets that it cannot open.
globalThis.Rede = (() => {
  const S = crypto.subtle, enc = new TextEncoder(), dec = new TextDecoder(), CURVE = { name: 'ECDH', namedCurve: 'P-256' }, PIECE = 32768, AHEAD = 32, STEP = 128;
  const join = (...p) => { const r = new Uint8Array(p.reduce((n, x) => n + x.length, 0)); let at = 0; for (const x of p) { r.set(x, at); at += x.length; } return r; };
  const short = b => btoa(String.fromCharCode(...b)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_'), long = s => Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0));
  const sha = async d => new Uint8Array(await S.digest('SHA-256', d));
  const hmac = async (key, ...parts) => new Uint8Array(await S.sign('HMAC', await S.importKey('raw', key, { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']), join(...parts)));
  const raw = async k => new Uint8Array(await S.exportKey('raw', k)), number = n => { const b = new Uint8Array(12); new DataView(b.buffer).setBigUint64(4, BigInt(n)); return b; };
  const fault = (why, say) => Object.assign(new Error(say || why), { why });
  const fresh = keep => S.generateKey(CURVE, !!keep, ['deriveBits']);

  /** The phone calls and the computer answers. secret is null when they already know each other. */
  class Greeting {
    async start(me, other, secret, about) {
      this.me = me; this.other = await S.importKey('raw', other, CURVE, false, []); this.secret = secret; this.all = new Uint8Array(32); this.all.set(enc.encode(secret ? 'Noise_IKpsk1_P256_AESGCM_SHA256' : 'Noise_IK_P256_AESGCM_SHA256')); this.chain = this.all;
      await this.hash(about); await this.hash(other); this.passing = await fresh(); return this;
    }
    async hash(d) { this.all = await sha(join(this.all, d)); }
    async mixed(t) { this.chain = await hmac(t, [1]); this.key = await hmac(t, this.chain, [2]); this.count = 0; }
    async mix(mine, other) { await this.mixed(await hmac(this.chain, new Uint8Array(await S.deriveBits({ name: 'ECDH', public: other }, mine.privateKey, 256)))); }
    async pass(p) { await this.hash(p); if (this.secret) await this.mixed(await hmac(this.chain, p)); }
    async aes(use) { return S.importKey('raw', this.key, 'AES-GCM', false, [use]); }
    async put(text) { const r = new Uint8Array(await S.encrypt({ name: 'AES-GCM', iv: number(this.count++), additionalData: this.all }, await this.aes('encrypt'), text)); await this.hash(r); return r; }
    async get(shut) { const r = new Uint8Array(await S.decrypt({ name: 'AES-GCM', iv: number(this.count++), additionalData: this.all }, await this.aes('decrypt'), shut)); await this.hash(shut); return r; }
    async call(text) {
      const e = await raw(this.passing.publicKey); await this.pass(e); await this.mix(this.passing, this.other); const s = await this.put(await raw(this.me.publicKey)); await this.mix(this.me, this.other);
      if (this.secret) { const t = await hmac(this.chain, this.secret); this.chain = await hmac(t, [1]); const h = await hmac(t, this.chain, [2]); this.key = await hmac(t, h, [3]); this.count = 0; await this.hash(h); } return join(e, s, await this.put(text || new Uint8Array(0)));
    }
    async heard(m) { const e = m.slice(0, 65), o = await S.importKey('raw', e, CURVE, false, []); await this.pass(e); await this.mix(this.passing, o); await this.mix(this.me, o); return this.get(m.slice(65)); }
    async done() { const t = await hmac(this.chain, []), a = await hmac(t, [1]), b = await hmac(t, a, [2]), r = new Tunnel(); r.mine = await S.importKey('raw', a, 'AES-GCM', false, ['encrypt']); r.other = await S.importKey('raw', b, 'AES-GCM', false, ['decrypt']); this.key = this.chain = null; return r; }
  }
  /** Both sides count the messages and never send the number: one repeated, lost, swapped or changed does not open. */
  class Tunnel {
    sent = 0; got = 0;
    async shut(text) { const t = new Uint8Array((Math.floor(text.length / STEP) + 1) * STEP); t.set(text); t[text.length] = 0x80; return new Uint8Array(await S.encrypt({ name: 'AES-GCM', iv: number(this.sent++) }, this.mine, t)); }
    async open(m) { const t = new Uint8Array(await S.decrypt({ name: 'AES-GCM', iv: number(this.got++) }, this.other, m)); let n = t.length - 1; while (n >= 0 && !t[n]) n--; if (n < 0 || t[n] !== 0x80) throw fault('torta'); return t.slice(0, n); }
  }

  /** What goes in the QR code: the print of the keys of the computer, a secret worth 15 minutes and where the relay is. */
  function invitation(text) { const m = String(text).trim().match(/(?:#n=|^)([\w-]{43})\.([\w-]{22})\.((?:ws:\/\/)?[\w.:\/-]{3,200})$/); return m && { print: m[1], secret: m[2], relay: m[3] }; }
  const address = (relay, box) => { const u = new URL(/^ws:\/\/(127\.0\.0\.1|localhost)(:|\/|$)/.test(relay) ? relay : 'wss://' + relay.replace(/^\w+:\/\//, '')); return u.href.replace(/\/$/, '') + '/cel/' + box; };

  class Line {
    /** me: the pair of keys of this phone; print and relay: where the computer is; secret and who: only the first time. */
    constructor(o) { Object.assign(this, o); this.turn = 0; this.waits = new Map(); this.link = null; }
    get on() { return !!this.tunnel; }
    ready() { return this.tunnel ? Promise.resolve() : this.link || (this.link = this.connect().finally(() => this.link = null)); }
    connect() {
      return new Promise((good, bad) => {
        const print = long(this.print), box = short(print.slice(0, 16)), w = this.wire(box); w.binaryType = 'arraybuffer'; let greeting = null, tunnel = null, coming = Promise.resolve(), ended = false;
        const end = e => { if (ended) return; ended = true; clearTimeout(late); if (this.socket === w) { this.tunnel = this.socket = null; for (const x of this.waits.values()) x.bad(e); this.waits.clear(); } try { w.close(); } catch (x) { } bad(e); }, late = setTimeout(() => end(fault('mudo', 'O computador não respondeu.')), 10000);
        const heard = async d => {
          if (typeof d === 'string') { if (d === 'pong') return; if (greeting) return; const c = JSON.parse(d); this.card = d; const key = long(c.key), seal = long(c.seal); if (short(await sha(join(key, seal))) !== this.print) throw fault('impostor', 'Esse não é o seu computador.'); greeting = await new Greeting().start(this.me, key, this.secret ? long(this.secret) : null, enc.encode('box-box 1 ' + box)); w.send(join([this.secret ? 1 : 2], await greeting.call())); return; }
          const m = new Uint8Array(d); if (!tunnel) { if (!greeting) throw fault('torta'); await greeting.heard(m); tunnel = await greeting.done(); this.out = Promise.resolve(); this.socket = w; this.put(tunnel, enc.encode(JSON.stringify({ who: this.who || '' }))); return; }
          const t = await tunnel.open(m), id = new DataView(t.buffer).getUint32(0, true); if (!id) { clearTimeout(late); this.tunnel = tunnel; this.secret = null; good(); return; }
          const x = this.waits.get(id); if (!x) return; x.parts.push(t.slice(5)); if (t[4] === 1) { this.waits.delete(id); x.good(join(...x.parts)); } else if (x.parts.length % (AHEAD / 2) === 0) this.say(id, 2, new Uint8Array(0));
        };
        w.onmessage = e => { this.last = Date.now(); coming = coming.then(() => ended ? null : heard(e.data)).catch(x => end(x.why ? x : fault('mexida', 'Uma mensagem chegou alterada. Cortei a conexão.'))); };
        w.onclose = e => coming.then(() => end(e.code === 4404 ? fault('fora', 'O computador está desligado ou sem internet.') : e.code === 4001 ? fault('desconhecido', 'Este aparelho foi desconectado no computador.') : e.code === 4002 ? fault('venceu', 'Esse convite venceu. Crie outro no computador.') : e.code === 4003 ? fault('recusou', 'O computador não aceitou a conexão.') : fault('caiu', 'A conexão caiu.')));
      });
    }
    wire(box) { return new WebSocket(address(this.relay, box)); }
    /** Tries the straight way, in the background and only when the computer lets it. While it does not open, and if it falls, everything goes by the relay. */
    approach() { if (!this.may || !this.card || !globalThis.RTCPeerConnection || this.near && (this.near.on || this.near.link) || Date.now() < (this.next || 0)) return; this.tries = (this.tries || 0) + 1; this.next = Date.now() + Math.min(600000, 15000 * 2 ** this.tries); const n = this.near = new Near({ me: this.me, print: this.print, over: this }); n.ready().then(() => { this.tries = 0; }, () => { }); }
    put(tunnel, text) { const w = this.socket; return this.out = this.out.then(async () => { const m = await tunnel.shut(text); if (!w || w.readyState !== 1) return false; w.send(m); return true; }); }
    async say(id, kind, body) { const t = new Uint8Array(5 + body.length); new DataView(t.buffer).setUint32(0, id, true); t[4] = kind; t.set(body, 5); return this.tunnel ? this.put(this.tunnel, t) : false; }
    /** Works like fetch, but the request goes through the tunnel. */
    async fetch(path, init = {}) {
      const n = this.near; if (n && n.on && this.may) try { const r = await n.fetch(path, init); this.last = Date.now(); return r; } catch (e) { if (!e.early && init.method && init.method !== 'GET') throw e; /* it may have been done already, so only what just reads is asked again by the relay */ } if (path !== '/api/straight') this.approach();
      await this.ready().catch(e => { throw Object.assign(e, { early: true }); }); /* early: nothing left this phone */ const id = ++this.turn, num = String(init.headers && init.headers['X-Num'] || '').match(/^[\w-]{12,24}$/), method = init.method || 'GET', body = enc.encode(init.body || ''), all = join(enc.encode(method + ' ' + path + ' HTTP/1.1\r\nHost: box\r\nX-Box: 1\r\nContent-Length: ' + body.length + (num ? '\r\nX-Num: ' + num[0] : '') + '\r\n\r\n'), body); let late, idle = 0; const x = { parts: [] }, answer = new Promise((g, b) => { x.good = g; x.bad = b; }); answer.catch(() => { }); this.waits.set(id, x);
      const most = init.patience || 25000, since = Date.now(), watch = () => { late = setTimeout(() => { if (x.parts.length === idle && Date.now() - since < 25000 && Date.now() - this.last < most) watch(); /* other answers are coming, so the line is alive and only busy */ else if (x.parts.length === idle) this.drop(fault('mudo', 'O computador parou de responder.')); else { idle = x.parts.length; watch(); } }, most); };
      try { for (let at = 0; ;) { const n = Math.min(PIECE, all.length - at), last = at + n >= all.length; while (this.socket && this.socket.bufferedAmount > 1 << 20) await new Promise(r => setTimeout(r, 40)); if (!await this.say(id, last ? 1 : 0, all.subarray(at, at + n))) throw Object.assign(fault('caiu', 'A conexão caiu.'), { early: !at }); at += n; if (last) break; } watch(); const r = await answer; let end = 3; while (!(r[end] === 10 && r[end - 1] === 13 && r[end - 2] === 10 && r[end - 3] === 13)) if (++end >= r.length) throw fault('torta'); const l = dec.decode(r.subarray(0, end - 3)).split('\r\n'), h = new Headers(); for (const s of l.slice(1)) { const c = s.indexOf(':'); if (/^content-(type|disposition)$/i.test(s.slice(0, c))) h.set(s.slice(0, c), s.slice(c + 1).trim()); } return new Response(r.slice(end + 1), { status: +l[0].split(' ')[1], headers: h }); }
      finally { clearTimeout(late); this.waits.delete(id); }
    }
    drop(e) { if (this.near) { this.near.drop(e); this.near = null; this.next = 0; } for (const x of this.waits.values()) x.bad(e); this.waits.clear(); const w = this.socket; this.tunnel = this.socket = null; if (w) w.close(); }
  }
  // ---- without the relay in the middle
  /** What the browser would write about the other side, made from the few things that the computer said. */
  const other = (a, mid) => ['v=0', 'o=- 1 2 IN IP4 127.0.0.1', 's=-', 't=0 0', 'a=group:BUNDLE ' + mid, 'm=application 9 UDP/DTLS/SCTP webrtc-datachannel', 'c=IN IP4 0.0.0.0', 'a=ice-ufrag:' + a.name, 'a=ice-pwd:' + a.word, 'a=fingerprint:sha-256 ' + a.print, 'a=setup:passive', 'a=mid:' + mid, 'a=sctp-port:5000', 'a=max-message-size:262144', ...a.ways.map((w, i) => 'a=candidate:' + (i + 1) + ' 1 udp ' + ((w[2] === 'host' ? 2130706431 : 1694498815) - i) + ' ' + w[0] + ' ' + w[1] + ' typ ' + w[2] + (w[2] === 'host' ? '' : ' raddr 0.0.0.0 rport 0')), 'a=end-of-candidates', ''].join('\r\n');
  /** The same conversation, with its own introduction, by a channel that goes from one to the other. The computer proves again that it is itself, so whoever is on the way has nothing to open. */
  class Near extends Line {
    wire() {
      const p = new RTCPeerConnection({ iceServers: [{ urls: 'stun:stun.cloudflare.com:3478' }] }), c = p.createDataChannel('box', { negotiated: true, id: 0 }); c.binaryType = 'arraybuffer'; let over = false;
      const w = { send: m => c.send(m), get readyState() { return c.readyState === 'open' ? 1 : 0; }, get bufferedAmount() { return c.bufferedAmount; }, close() { if (over) return; over = true; clearTimeout(late); try { p.close(); } catch (e) { } if (w.onclose) w.onclose({ code: 4000 }); } }, late = setTimeout(() => { if (c.readyState !== 'open') w.close(); }, 14000);
      c.onmessage = e => { if (w.onmessage) w.onmessage(e); }; c.onclose = c.onerror = () => w.close(); c.onopen = () => w.onmessage({ data: this.over.card }); p.onconnectionstatechange = () => { if (/failed|disconnected/.test(p.connectionState)) w.close(); };
      (async () => {
        await p.setLocalDescription(await p.createOffer()); await new Promise(r => { const t = setTimeout(r, 1500); p.onicecandidate = e => { if (!e.candidate) { clearTimeout(t); r(); } }; }); const s = p.localDescription.sdp, say = n => s.match(new RegExp('a=' + n + ':(.+)'))[1].trim(), ways = [...s.matchAll(/a=candidate:\S+ 1 udp \d+ (\S+) (\d+)/gi)].map(m => [m[1], +m[2]]);
        const r = await this.over.fetch('/api/straight', { method: 'POST', body: JSON.stringify({ name: say('ice-ufrag'), word: say('ice-pwd'), ways }) }); if (!r.ok) throw fault('fora'); await p.setRemoteDescription({ type: 'answer', sdp: other(await r.json(), say('mid')) });
      })().catch(() => w.close()); return w;
    }
  }
  // ---- with the computer off
  /** Closed for the computer, exactly like the first message of a conversation, so it knows that it came from this phone. */
  const letter = async (me, pc, box, o) => (await new Greeting().start(me, long(pc), null, enc.encode('box-box recado 1 ' + box))).call(enc.encode(JSON.stringify(o)));
  /** Leaves things at the relay: bytes are letters, texts are notices with a time. */
  const leave = (o, pass, things) => new Promise((good, bad) => {
    const box = short(long(o.print).slice(0, 16)), w = new WebSocket(address(o.relay, box).replace('/cel/', '/recado/')), late = setTimeout(() => w.close(), 15000); let at = -1; w.binaryType = 'arraybuffer'; w.onopen = () => w.send(pass);
    w.onmessage = e => { if (e.data !== 'ok') { bad(fault('cheio')); w.close(); return; } if (++at < things.length) w.send(things[at]); else { good(); w.close(); } }; w.onclose = () => { clearTimeout(late); bad(fault('caiu')); };
  });
  /** A notice that only this phone opens (RFC 8291), with the signature that the service asks for (RFC 8292). This phone writes it to itself. */
  const bell = async (to, text, at) => {
    const me = await fresh(), mine = await raw(me.publicKey), other = long(to.key), salt = crypto.getRandomValues(new Uint8Array(16)), prk = await hmac(long(to.auth), new Uint8Array(await S.deriveBits({ name: 'ECDH', public: await S.importKey('raw', other, CURVE, false, []) }, me.privateKey, 256))), key = await hmac(salt, await hmac(prk, enc.encode('WebPush: info\0'), other, mine, [1])), cek = (await hmac(key, enc.encode('Content-Encoding: aes128gcm\0'), [1])).slice(0, 16), nonce = (await hmac(key, enc.encode('Content-Encoding: nonce\0'), [1])).slice(0, 12);
    const body = join(salt, [0, 0, 16, 0, 65], mine, new Uint8Array(await S.encrypt({ name: 'AES-GCM', iv: nonce }, await S.importKey('raw', cek, 'AES-GCM', false, ['encrypt']), join(enc.encode(JSON.stringify({ t: 'Box Box', b: text, p: 'day' }).padEnd(256)), [2])))), part = o => short(enc.encode(JSON.stringify(o)));
    const said = part({ typ: 'JWT', alg: 'ES256' }) + '.' + part({ aud: new URL(to.url).origin, exp: Math.floor(at / 1000) + 21600, sub: 'https://github.com/Nozila/BoxBox' }), pen = await S.importKey('jwk', { kty: 'EC', crv: 'P-256', x: to.x, y: to.y, d: to.d }, { name: 'ECDSA', namedCurve: 'P-256' }, false, ['sign']), sign = new Uint8Array(await S.sign({ name: 'ECDSA', hash: 'SHA-256' }, pen, enc.encode(said)));
    return { at, url: to.url, auth: 'vapid t=' + said + '.' + short(sign) + ', k=' + short(join([4], long(to.x), long(to.y))), body: short(body) };
  };
  // The keys of this phone stay in the browser, which does not let even this page read the private one.
  const store = (mode, act) => new Promise((good, bad) => { const r = indexedDB.open('box', 1); r.onupgradeneeded = () => r.result.createObjectStore('eu'); r.onerror = () => bad(r.error); r.onsuccess = () => { const t = r.result.transaction('eu', mode), q = act(t.objectStore('eu')); t.oncomplete = () => { r.result.close(); good(q.result); }; t.onerror = t.onabort = () => { r.result.close(); bad(t.error); }; }; });
  const kept = (k = 'eu') => store('readonly', s => s.get(k)), keep = (o, k = 'eu') => store('readwrite', s => o == null ? s.delete(k) : s.put(o, k)), forget = () => store('readwrite', s => s.clear());
  /** More than one computer: the one in use is 'eu', and the others wait in 'pcs' with what each one had left here. */
  const REST = ['longe', 'foto', 'saida'], others = async () => await kept('pcs') || [];
  const aside = async () => { const k = await kept(); if (!k) return; const all = (await others()).filter(x => x.print !== k.print), rest = {}; for (const n of REST) { rest[n] = await kept(n) || null; await keep(null, n); } all.push({ ...k, rest }); await keep(all, 'pcs'); await keep(null); };
  const swap = async print => { const one = (await others()).find(x => x.print === print); if (!one) return false; await aside(); await keep((await others()).filter(x => x.print !== print), 'pcs'); const { rest, ...k } = one; for (const n of REST) await keep(rest && rest[n] || null, n); await keep(k); return true; };
  /** Forgets the computer in use, and only it. */
  const leaveOne = async () => { const all = await others(); await forget(); if (all.length) await keep(all, 'pcs'); };
  return { others, aside, swap, leaveOne, Line, Greeting, Tunnel, letter, leave, bell, kept, keep, forget, invitation, fresh, address, short, long, join, sha };
})();
