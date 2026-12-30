// Aparelhos e serviços de mentira, só nesta máquina: uma câmera ONVIF que gira (127.0.0.2), uma que só manda foto (127.0.0.1:8081) e a página de amigos da Steam, com nomes inventados.
import http from 'node:http'; import https from 'node:https'; import fs from 'node:fs';
const [, , pasta, saida] = process.argv, fotos = fs.readdirSync(pasta).filter(f => f.endsWith('.jpg')).sort().map(f => fs.readFileSync(`${pasta}/${f}`));
const diz = s => fs.appendFileSync(saida, `${s}\n`); let mexe = 0;
const foto = r => { const n = Date.now() < mexe ? Math.floor(Date.now() / 300) % fotos.length : 0; r.writeHead(200, { 'Content-Type': 'image/jpeg' }); r.end(fotos[n]); };
const corpo = q => new Promise(f => { let s = ''; q.on('data', x => s += x); q.on('end', () => f(s)); });
const soap = (r, x) => { r.writeHead(200, { 'Content-Type': 'application/soap+xml' }); r.end(`<?xml version="1.0"?><s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope" xmlns:t="http://www.onvif.org/ver10/schema" xmlns:d="http://www.onvif.org/ver10/device/wsdl" xmlns:m="http://www.onvif.org/ver10/media/wsdl" xmlns:p="http://www.onvif.org/ver20/ptz/wsdl"><s:Body>${x}</s:Body></s:Envelope>`); };
http.createServer(async (q, r) => {
  if (q.url.startsWith('/foto')) return foto(r); if (q.method !== 'POST') { r.writeHead(404); return r.end(); }
  const s = await corpo(q), d = new Date(), eu = 'http://127.0.0.2/onvif';
  if (s.includes('GetSystemDateAndTime')) return soap(r, `<d:GetSystemDateAndTimeResponse><d:SystemDateAndTime><t:UTCDateTime><t:Time><t:Hour>${d.getUTCHours()}</t:Hour><t:Minute>${d.getUTCMinutes()}</t:Minute><t:Second>${d.getUTCSeconds()}</t:Second></t:Time><t:Date><t:Year>${d.getUTCFullYear()}</t:Year><t:Month>${d.getUTCMonth() + 1}</t:Month><t:Day>${d.getUTCDate()}</t:Day></t:Date></t:UTCDateTime></d:SystemDateAndTime></d:GetSystemDateAndTimeResponse>`);
  if (s.includes('GetCapabilities')) return soap(r, `<d:GetCapabilitiesResponse><d:Capabilities><t:Media><t:XAddr>${eu}/media</t:XAddr></t:Media><t:PTZ><t:XAddr>${eu}/ptz</t:XAddr></t:PTZ></d:Capabilities></d:GetCapabilitiesResponse>`);
  if (s.includes('GetProfiles')) return soap(r, '<m:GetProfilesResponse><m:Profiles token="p1" fixed="true"><t:Name>Principal</t:Name><t:VideoEncoderConfiguration token="v1"><t:Encoding>JPEG</t:Encoding><t:Resolution><t:Width>640</t:Width><t:Height>360</t:Height></t:Resolution></t:VideoEncoderConfiguration><t:PTZConfiguration token="z1"><t:Name>Giro</t:Name></t:PTZConfiguration></m:Profiles></m:GetProfilesResponse>');
  if (s.includes('GetSnapshotUri')) return soap(r, '<m:GetSnapshotUriResponse><m:MediaUri><t:Uri>http://127.0.0.2/foto.jpg</t:Uri></m:MediaUri></m:GetSnapshotUriResponse>');
  if (s.includes('GetPresets')) return soap(r, '<p:GetPresetsResponse><p:Preset token="1"><t:Name>Portão</t:Name></p:Preset><p:Preset token="2"><t:Name>Garagem</t:Name></p:Preset></p:GetPresetsResponse>');
  const m = s.match(/<n:(ContinuousMove|Stop|GotoPreset)>/); if (m) { diz(`camera ${m[1]} ${(s.match(/<t:(?:PanTilt|Zoom)[^>]*>/g) || []).join(' ')} ${(s.match(/PresetToken>([^<]*)</) || [])[1] || ''}`.trim()); return soap(r, `<p:${m[1]}Response/>`); }
  soap(r, '<s:Fault><s:Reason><s:Text>sem isso</s:Text></s:Reason></s:Fault>');
}).listen(80, '127.0.0.2');
http.createServer((q, r) => { if (q.url === '/mexe') { mexe = Date.now() + 12000; return r.end('ok'); } foto(r); }).listen(8081, '127.0.0.1');
const amigos = ['Marina', 'Rafa', 'Leo'].map((n, i) => `<div class="selectable friend_block_v2 persona offline" id="fr_${i}" data-steamid="7656119796026${5740 + i}"><div class="player_avatar"></div><div class="friend_block_content">${n}<br><span class="friend_small_text"></span></div></div>`).join('');
https.createServer({ pfx: fs.readFileSync(`${pasta}/amigos.pfx`), passphrase: 'prova' }, (q, r) => { diz(`steam ${q.url}`); r.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' }); r.end(`<html><div id="friends_list" class="profile_friends">${amigos}</div></html>`); }).listen(443, '127.0.0.1');
fs.writeFileSync(`${pasta}/pronto.txt`, 'sim');
