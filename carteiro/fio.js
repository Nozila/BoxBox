// The server side of a WebSocket (RFC 6455), only what the relay uses. No package to install, so there is nothing of others to keep up to date.
import { createHash } from 'node:crypto';
export class Fio {
  constructor(socket, most) { this.s = socket; this.most = most; this.buf = []; this.size = 0; this.need = 2; this.parts = []; this.total = 0; this.kind = 0; this.over = false; this.onmessage = this.onclose = () => { }; socket.setNoDelay(true); socket.setTimeout(120000, () => this.close(1001)); socket.on('data', d => this.data(d)); socket.on('error', () => this.end()); socket.on('close', () => this.end()); }
  /** null when what came is not a WebSocket. */
  static accept(req, socket, head, most) { const k = req.headers['sec-websocket-key']; if (!/websocket/i.test(req.headers.upgrade || '') || !k || !/^[\w+/]{22}==$/.test(k) || req.headers['sec-websocket-version'] !== '13') return null; socket.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + createHash('sha1').update(k + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n'); const f = new Fio(socket, most); if (head.length) setImmediate(() => f.data(head)); return f; }
  data(d) {
    if (this.over) return; this.buf.push(d); this.size += d.length; if (this.size < this.need) return; let b = this.buf.length === 1 ? this.buf[0] : Buffer.concat(this.buf), at = 0;
    for (; ;) {
      const left = b.length - at; if (left < 2) { this.need = 2; break; } const one = b[at], two = b[at + 1], op = one & 15, end = one & 128; let n = two & 127, h = 2; if (one & 112 || !(two & 128)) return this.close(1002); if (n === 126) { h = 4; if (left < 4) { this.need = 4; break; } n = b.readUInt16BE(at + 2); } else if (n === 127) return this.close(1009); if (this.total + n > this.most) return this.close(1009); if (left < h + 4 + n) { this.need = h + 4 + n; break; }
      const mask = b.subarray(at + h, at + h + 4), p = Buffer.allocUnsafe(n), from = at + h + 4; for (let i = 0; i < n; i++) p[i] = b[from + i] ^ mask[i & 3]; at = from + n;
      if (op === 8) return this.close(1000); if (op === 9) { if (n > 125 || !end) return this.close(1002); this.frame(10, p); continue; } if (op === 10) continue; if (op === 0 ? !this.kind : op > 2 || this.kind) return this.close(1002); if (op) this.kind = op; this.parts.push(p); this.total += n; if (!end) { if (this.parts.length > 64) return this.close(1009); continue; }
      const all = this.parts.length === 1 ? p : Buffer.concat(this.parts), text = this.kind === 1; this.parts = []; this.total = this.kind = 0; this.onmessage(text ? all.toString('utf8') : all); if (this.over) return;
    }
    b = b.subarray(at); this.buf = b.length ? [b] : []; this.size = b.length;
  }
  frame(op, p) { if (this.over || this.s.destroyed) return; const h = p.length < 126 ? Buffer.from([128 | op, p.length]) : p.length < 65536 ? Buffer.from([128 | op, 126, p.length >> 8, p.length & 255]) : (() => { const x = Buffer.alloc(10); x[0] = 128 | op; x[1] = 127; x.writeUInt32BE(p.length, 6); return x; })(); this.s.cork(); this.s.write(h); this.s.write(p); this.s.uncork(); if (this.s.writableLength > 4 << 20) { this.s.destroy(); this.end(); } } // who does not read does not fill the memory here
  send(d) { typeof d === 'string' ? this.frame(1, Buffer.from(d)) : this.frame(2, d); }
  close(code) { if (this.over) return; const p = Buffer.alloc(2); p.writeUInt16BE(code); this.frame(8, p); this.s.end(); setTimeout(() => this.s.destroy(), 2000).unref(); this.end(); }
  end() { if (this.over) return; this.over = true; this.onclose(); }
}
