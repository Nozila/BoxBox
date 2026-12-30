# What the judge sees of a request and a screen. No word of a request has a rule of its own here: which words matter is what is learned.
import re, unicodedata, zlib
def plain(s): return ''.join(c for c in unicodedata.normalize('NFD', (s or '').lower()) if unicodedata.category(c) != 'Mn')
SMALL = set('o a os as um uma de do da dos das no na nos nas em por pra pro para e ou que se eu me meu minha seu sua com sem ta esta esse essa isso este isto aqui ai la ja so mais mas nao ao aos num numa pelo pela ele ela'.split())
def words(s): return [w for w in re.findall(r'[a-z0-9]+', plain(s)) if w not in SMALL]
def stem(w): return w if w.isdigit() else w[:5] if len(w) > 6 else w[:4]
def bag(s): return {stem(w) for w in words(s)}
def share(a, b): return len(a & b) / max(1, len(a))
ON = re.compile('^(?:selecionad|marcad|ligad|abert)'); DOES = ('botão', 'item', 'menu', 'aba', 'link', 'opção', 'caixa', 'lista')
NAMES = ['one', 'changed', 'title changed', 'things', 'buttons', 'texts', 'fields', 'marked', 'unmarked', 'request in title', 'in texts', 'in marked', 'in things to click', 'in new', 'new in request', 'share of new', 'number asked', 'number in text', 'number in button', 'number in marked', 'only text', 'one button', 'marked changed', 'title in request', 'negation', 'long request', 'said something', 'said in screen', 'said in request', 'said short', 'said a number', 'asks a number', 'number and number', 'best row', 'said in best row', 'rows as good']
def dense(o):
    r, t, i, s = o['p'], o['tela'], o['ini'], o['disse']; q = bag(r); it = t['i']; key = lambda x: x[1] + '=' + x[2]; was = {key(x) for x in i['i']}; mark = {key(x): x[3] for x in i['i']}
    txt = [x for x in it if x[0] in ('texto', 'escrito')]; act = [x for x in it if x[0] in DOES]; but = [x for x in it if x[0] == 'botão']; on = [x for x in it if ON.match(x[3])]; off = [x for x in it if x[3] and not ON.match(x[3])]; new = [x for x in it if key(x) not in was]
    j = lambda l: bag(' '.join(x[1] + ' ' + x[2] for x in l)); num = set(re.findall(r'\d+', r)); n = lambda l: float(bool(num & set(re.findall(r'\d+', ' '.join(x[1] + ' ' + x[2] for x in l)))))
    a = bag(s); rows = [bag(x[1] + ' ' + x[2]) for x in it]; score = [share(q, b) for b in rows]; top = max(score or [0]); best = [b for b, c in zip(rows, score) if c == top and c > 0]; ask = float(bool(re.search(r'\b(?:quant|hora|dia|quando|valor|preco|numero|telefone)', plain(r)))); sn = float(bool(re.search(r'\d', s)))
    return [1, float(t != i), float(t['t'] != i['t']), len(it) / 8, len(but) / 4, len(txt) / 4, float(any(x[0] == 'campo' for x in it)), len(on) / 2, len(off) / 2, share(q, bag(t['t'])), share(q, j(txt)), share(q, j(on)), share(q, j(act)), share(q, j(new)), share(j(new), q), len(new) / max(1, len(it)), float(bool(num)), n(txt), n(act), n(on), float(not act), float(len(but) == 1), float(any(mark.get(key(x), x[3]) != x[3] for x in it)), share(bag(t['t']), q), float(bool(re.search(r'\bnao\b|\bsem\b|\bso\b', plain(r)))), len(words(r)) / 10, float(s != ''), share(a, j(it) | bag(t['t'])), share(a, q), float(len(words(s)) < 3), sn, ask, ask * sn, top, float(any(share(a, b) > .6 for b in best)), min(3, len(best)) / 3]
DIM = 512
def spot(s): return zlib.crc32(s.encode()) % DIM
# the words by where they are: what is learned is that "salvar" on a button means there is something left to do, and "ligada" in a text means it was done
def hashed(o):
    t, was = o['tela'], {x[1] for x in o['ini']['i']}; f = set()
    for x in t['i']:
        k = 'b' if x[0] in DOES else 't'; k += '+' if ON.match(x[3]) else ''
        for w in bag(x[1]): f.add(k + w); f.add(k + ('n' if x[1] not in was else 'o') + w)
        for w in words(x[1]): f.add(k + '~' + w[-3:])
    f |= {'T' + w for w in bag(t['t'])}
    return sorted({spot(x) for x in f})
