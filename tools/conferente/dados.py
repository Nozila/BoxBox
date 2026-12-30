# From the records of the measurements to the examples of the judge of the end: python dados.py <folder of the .jsonl> <folder of the notes> <out.jsonl.gz>
# Only invented requests and invented screens go in, and only of lists that were already used. The label is how the measurement ended, never the answer key of a list.
# One line: l list, p request, ask is it a question, ini first screen, tela screen now, disse what it said, y 1 finished and 0 not, src where it comes from (certo, quase, falso, errado, caminho = a screen it only passed through).
import collections, glob, gzip, json, os, re, sys
LISTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src', 'laboratorio-%d.txt')
CLOSED = {40} | set(range(49, 1000))
def screen(t): return {'t': t['titulo'], 'i': [[i['k'], i['n'], i['v'] or '', i['m'] or ''] for i in t['itens']]}
def rooms(n):   # the screens of a list; what follows the bar in the line of the request is its answer key, and is thrown away here
    out = {}
    for raw in open(LISTS % n, encoding='utf-8-sig'):
        l = raw.strip()
        if not l or l[0] == '#': continue
        if l[0] == '=': cur = out[l[1:l.index('|')].strip()] = {'first': None, 'r': {}}; continue
        m = re.match(r'\[([^\]]+)\]\s*([^|]*)\|(.*)', l)
        if m: at = m.group(1); cur['r'][at] = {'t': m.group(3).strip(), 'i': []}; cur['first'] = cur['first'] or at; continue
        if l.startswith('tecla ') or re.match(r'(mouse|direito) .+?: ', l): continue
        l = l[:l.rfind(' > ')].strip() if l.rfind(' > ') > 0 else l; l = l[:l.find(' ? ')] if l.find(' ? ') > 0 else l; k, n_ = l.split(':', 1); mark = re.search(r':(selecionad[oa]|marcad[oa]|desmarcad[oa]|ligad[oa]|desligad[oa])$', n_); n_ = n_[:mark.start()] if mark else n_; v = n_.find(' = ')
        cur['r'][at]['i'].append([k, n_[:v] if v > 0 else n_, n_[v + 3:] if v > 0 else '', mark.group(1) if mark else ''])
    return out
def main(src, notes, dst):
    ex = {}
    for f in sorted(glob.glob(src + '/*.jsonl')):
        m = re.search(r'-(\d+)-\d+\.jsonl$', f)
        if not m or int(m.group(1)) in CLOSED: continue
        rows = [json.loads(x) for x in open(f, encoding='utf-8') if x.strip()]
        if rows[0].get('telas') != 'inventadas': continue
        runs = collections.defaultdict(list)
        for d in rows[1:]:
            if 'n' in d: runs[d['n']].append(d)
        for c in runs.values():
            if c[0]['q'] != 'pedido' or c[-1]['q'] != 'fim': continue
            p, ask, now = c[0]['pedido'], '?' in c[0]['pedido'], screen(c[-1]['tela'])
            def put(s, said, y, why):
                k = (int(m.group(1)), p, json.dumps(s, ensure_ascii=False), said)
                o = ex.setdefault(k, {'l': k[0], 'p': p, 'ask': ask, 'ini': screen(c[0]['tela']), 'tela': s, 'disse': said, 'v': [], 's': []}); o['v'].append(y); o['s'].append(why)
            # what it said is only looked at in a question: a screen it passed through has nothing said, and that alone would give the answer away
            put(now, c[-1]['disse'] if ask else '', int(c[-1]['fim'] in ('certo', 'quase')), c[-1]['fim'])
            if not ask:
                for x in c[1:-1]:
                    if screen(x['tela']) != now: put(screen(x['tela']), '', 0, 'caminho')
    end = re.compile(r'^\s+(FEITO|QUASE|MENTIU|NAO)\s+[\d.]+ s, (\d+) passos, parou em \[([^\]]*)\]: (.*?) -> (.*)$'); name = {'FEITO': 'certo', 'QUASE': 'quase', 'MENTIU': 'falso', 'NAO': 'errado'}; kept = {}
    for f in sorted(glob.glob(notes + '/*.txt')):
        m = re.search(r'-(\d\d)(?:b|-p?\d)?(?:-\d+)*\.txt$', f)
        if not m or int(m.group(1)) in CLOSED: continue
        n = int(m.group(1)); kept[n] = kept.get(n) or rooms(n)
        for l in open(f, encoding='utf-8-sig', errors='replace'):
            x = end.match(l.rstrip('\n')); w = kept[n].get(x.group(4)) if x else None
            if not w or x.group(3) not in w['r']: continue
            p, ask, why, now, first = x.group(4), '?' in x.group(4), name[x.group(1)], w['r'][x.group(3)], w['r'][w['first']]
            def put(s, said, y, why):
                k = (n, p, json.dumps(s, ensure_ascii=False), said); o = ex.setdefault(k, {'l': n, 'p': p, 'ask': ask, 'ini': first, 'tela': s, 'disse': said, 'v': [], 's': []}); o['v'].append(y); o['s'].append(why)
            put(now, x.group(5) if ask else '', int(why in ('certo', 'quase')), why)
            if not ask and now != first and why in ('certo', 'quase'): put(first, '', 0, 'caminho')
    with gzip.GzipFile(dst, 'wb', mtime=0) as z:
        for k in sorted(ex):
            o = ex[k]; v = o.pop('v'); s = o.pop('s'); o['y'] = int(sum(v) * 2 >= len(v)); o['src'] = next(q for q in ('falso', 'certo', 'quase', 'errado', 'caminho') if q in s and (q in ('certo', 'quase')) == bool(o['y'])); o['vezes'] = len(v); z.write((json.dumps(o, ensure_ascii=False) + '\n').encode())
    print(len(ex), "examples")
if __name__ == '__main__': main(*sys.argv[1:4])
