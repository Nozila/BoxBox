// Uma IA de mentira, só para as provas na tela: fala o formato de conversa que os serviços usam e responde o que o roteiro manda.
// Ela prova o que o PROGRAMA faz com uma resposta. Não prova nada sobre a inteligência de modelo nenhum.
// uso: node ia-de-mentira.mjs <porta> <arquivo do registro>
//   POST /roteiro  { agente: [[linhas], ...], fim: [linhas], conversa: [{ se, diz | usa, com }], formas: [{ campo, se, valor }], demora, passo, erro }
//                  regras: [{ se, linhas | diz }] vêm antes de tudo e olham o sistema e a última mensagem, em qualquer tipo de pedido
//   GET  /pedidos  tudo o que já foi pedido
import http from 'node:http'; import fs from 'node:fs';
const porta = +process.argv[2], registro = process.argv[3]; let roteiro = {}, vez = 0; const pedidos = [];
process.on('uncaughtException', e => fs.appendFileSync(registro, JSON.stringify({ hora: new Date().toISOString(), tipo: 'defeito', sistema: String(e.stack), mensagens: [] }) + '\n')); // a IA de mentira não cai no meio das provas
const dorme = ms => new Promise(ok => setTimeout(ok, ms));
const texto = c => typeof c === 'string' ? c : Array.isArray(c) ? c.map(p => p.text ?? (p.image_url ? '[imagem]' : '')).join('\n') : '';
// "{botão:Salvar}" vira o número e o nome que estão na tela de agora. O que não está na tela fica só com o nome.
function numera(linha, tela) {
  return linha.replace(/\{([^:}]+):([^}]*)\}/g, (_, tipo, nome) => {
    const acha = tela.split('\n').map(l => l.match(/^\s*(\d+) (\S+) ?(.*)$/)).find(m => m && m[2] === tipo && m[3].replace(/ = ".*$| \[.*$/g, '').startsWith(nome));
    return acha ? `${acha[1]} "${nome}"` : `"${nome}"`;
  });
}
function forma(props, tudo) {
  const r = {}; for (const [k, v] of Object.entries(props)) r[k] = v.type === 'boolean' ? false : v.type === 'integer' || v.type === 'number' ? 0 : v.type === 'array' ? [] : v.type === 'object' ? {} : v.enum ? v.enum[v.enum.length - 1] : '';
  for (const f of roteiro.formas ?? []) if (f.campo in props && (!f.se || new RegExp(f.se, 'is').test(tudo))) { for (const [k, v] of Object.entries(f.valor)) if (k in props) r[k] = v; break; }
  return r;
}
http.createServer(async (q, s) => {
  let corpo = ''; for await (const p of q) corpo += p; const manda = (o, c = 200) => { s.writeHead(c, { 'content-type': 'application/json; charset=utf-8' }); s.end(JSON.stringify(o)); };
  if (q.url === '/roteiro') { roteiro = JSON.parse(corpo); vez = 0; return manda({ ok: true }); }
  if (q.url === '/pedidos') return manda(pedidos);
  if (q.url.endsWith('/models')) { pedidos.push({ hora: new Date().toISOString(), tipo: 'lista' }); return manda({ object: 'list', data: [{ id: 'roteiro', object: 'model' }] }); }
  if (!q.url.endsWith('/chat/completions')) return manda({ error: { message: 'não existe aqui' } }, 404);
  const o = JSON.parse(corpo), msgs = o.messages ?? [], tudo = msgs.map(m => texto(m.content)).join('\n'), ultima = texto(msgs.filter(m => m.role === 'user').at(-1)?.content), props = o.response_format?.json_schema?.schema?.properties;
  const p = { hora: new Date().toISOString(), modelo: o.model, tipo: o.stream ? 'agente' : props ? 'forma' : 'conversa', campos: props && Object.keys(props), ferramentas: o.tools?.length, nomes: o.tools?.map(t => t.function.name + '(' + Object.keys(t.function.parameters?.properties ?? {}) + ')').join(' '), sistema: texto(msgs[0]?.content).slice(0, 160), mensagens: msgs.slice(1).map(m => ({ de: m.role, texto: texto(m.content).slice(0, 6000), chama: m.tool_calls })) }; pedidos.push(p);
  let caiu = false; s.on('close', () => { if (!s.writableEnded) { caiu = true; p.cortado = true; } });
  const guarda = r => { if (caiu) p.cortado = true; p.resposta = r; p.fim = new Date().toISOString(); fs.appendFileSync(registro, JSON.stringify(p) + '\n'); };
  if (roteiro.demora) await dorme(roteiro.demora); if (caiu) return guarda(null);
  if (roteiro.erro) { guarda('erro ' + roteiro.erro); return manda({ error: { message: 'erro de mentira' } }, roteiro.erro); }
  const regra = (roteiro.regras ?? []).find(x => new RegExp(x.se, 'is').test(texto(msgs[0]?.content) + '\n' + ultima));
  if (o.stream) {
    if (!regra) vez++; const linhas = (regra ? regra.linhas ?? regra.diz.split('\n') : roteiro.agente?.[vez - 1] ?? roteiro.fim ?? ['desisto o roteiro acabou']).flat(3).map(l => numera(l, ultima));
    s.writeHead(200, { 'content-type': 'text/event-stream; charset=utf-8' });
    for (const l of linhas) { if (caiu) break; s.write('data: ' + JSON.stringify({ choices: [{ delta: { content: l + '\n' } }] }) + '\n\n'); await dorme(roteiro.passo ?? 60); }
    s.end('data: [DONE]\n\n'); return guarda(linhas);
  }
  let m; if (regra) m = { role: 'assistant', content: regra.diz ?? regra.linhas.join('\n') }; else if (props) m = { role: 'assistant', content: JSON.stringify(forma(props, tudo)) };
  else {
    const jaUsou = msgs.at(-1)?.role === 'tool', c = (roteiro.conversa ?? []).find(x => (x.se ? new RegExp(x.se, 'is').test(ultima) : true) && !(x.usa && jaUsou)) ?? { diz: 'Resposta de mentira.' };
    m = c.usa ? { role: 'assistant', content: null, tool_calls: [{ id: 'c' + pedidos.length, type: 'function', function: { name: c.usa, arguments: JSON.stringify(c.com ?? { tarefa: ultima }) } }] } : { role: 'assistant', content: c.diz };
  }
  guarda(m.content ?? m.tool_calls); manda({ choices: [{ message: m, finish_reason: 'stop' }], usage: { prompt_tokens: 10, completion_tokens: 5, total_tokens: 15 } });
}).listen(porta, '127.0.0.1', () => console.log('ouvindo em ' + porta));
