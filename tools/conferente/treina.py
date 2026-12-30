# Trains and judges the judge of the end, on the processor: python treina.py <examples.jsonl.gz> [out for the program]
# Whole lists are left out, one at a time; what has to be chosen is chosen with the others only.
import collections, gzip, json, sys, time
import numpy as np
from sinais import dense, hashed, DIM, NAMES
sys.stdout.reconfigure(encoding='utf-8', line_buffering=True)
def load(p): return [json.loads(x) for x in gzip.open(p, 'rt', encoding='utf-8')]
def table(ex, words=True):
    X = np.zeros((len(ex), len(NAMES) + (DIM if words else 0)))
    for i, o in enumerate(ex):
        X[i, :len(NAMES)] = dense(o)
        if words: h = hashed(o); X[i, len(NAMES) + np.array(h, int)] = 1 / max(1, len(h)) ** .5 * 2
    return X
def line(X, y, w, l2):   # logistic regression, Newton
    b = np.zeros(X.shape[1]); R = np.eye(X.shape[1]) * l2; R[0, 0] = 1e-6
    for _ in range(25):
        p = 1 / (1 + np.exp(-np.clip(X @ b, -30, 30))); g = X.T @ (w * (p - y)) + R @ b; H = (X * (w * p * (1 - p))[:, None]).T @ X + R; s = np.linalg.solve(H, g); b -= s
        if abs(s).max() < 1e-5: break
    return lambda Z: Z @ b, b
def auc(s, y):
    if y.min() == y.max(): return float('nan')
    a, b = s[y == 1], s[y == 0]; return float(np.mean([(a > v).mean() + .5 * (a == v).mean() for v in b]))
def outside(X, y, w, g, fit, l2):
    s = np.zeros(len(y))
    for part in np.array_split(np.unique(g), 5): m = np.isin(g, part); s[m] = fit(X[~m], y[~m], w[~m], l2)[0](X[m])
    return s
GRID = {'reta': (line, [.03, .1, .3, 1, 4, 16])}
def judge(X, y, w, g, said, kind, bar=.05):
    """Scores of each list by who never saw it, and the cut: at most `bar` of the right ones held back, by the lists used to train."""
    fit, grid = GRID[kind]; s = np.zeros(len(y)); cut = np.zeros(len(y)); used = collections.Counter()
    for n in np.unique(g):
        m = g != n; best = max(((outside(X[m], y[m], w[m], g[m], fit, l), l) for l in grid), key=lambda z: auc(z[0][said[m]], y[m][said[m]])); used[best[1]] += 1; ok = best[0][said[m] & (y[m] == 1)]; s[~m] = fit(X[m], y[m], w[m], best[1])[0](X[~m]); cut[~m] = np.quantile(ok, bar)
    return s, cut, used
def show(name, held, y, said):
    bad, good = said & (y == 0), said & (y == 1); print('   %-42s falsos barrados %3d de %3d (%3.0f%%) | certos barrados %3d de %3d (%3.0f%%)' % (name, held[bad].sum(), bad.sum(), 100 * held[bad].mean(), held[good].sum(), good.sum(), 100 * held[good].mean()))
def main(p):
    every = load(p)
    for ask in (False, True):
        ex = [o for o in every if o['ask'] == ask]; y = np.array([o['y'] for o in ex], float); g = np.array([o['l'] for o in ex]); said = np.array([o['src'] in ('certo', 'falso') for o in ex]); print('\n==', 'PERGUNTAS' if ask else 'ORDENS', len(ex), 'exemplos,', len({(o['l'], o['p']) for o in ex}), 'pedidos,', len(set(g)), 'listas; ditos prontos:', int(said.sum()), 'dos quais falsos', int((said & (y == 0)).sum()))
        w = np.where(y == 1, .5 / y.mean(), .5 / (1 - y.mean())); D = table(ex, False); W = table(ex, True); i = {n: k for k, n in enumerate(NAMES)}
        for name, h in (('chute: nunca barra', np.zeros(len(y), bool)), ('chute: barra se a tela é a primeira', D[:, i['changed']] == 0), ('chute: barra se há mais de um botão', D[:, i['buttons']] > .25), ('chute: barra se nada do pedido está na tela', D[:, i['best row']] == 0)): show(name, h, y, said)
        one = max(range(1, len(NAMES)), key=lambda k: abs(auc(D[said, k], y[said]) - .5)); print('   melhor sinal sozinho:', NAMES[one], 'AUC %.2f' % auc(D[said, one], y[said]))
        for kind in GRID:
            for what, X in (('sinais', D), ('sinais e palavras', W)):
                t = time.time(); s, cut, used = judge(X, y, w, g, said, kind); print('   %s, %s: AUC em todos %.3f, nos ditos prontos %.3f, ajuste %s (%.0f s)' % (kind, what, auc(s, y), auc(s[said], y[said]), dict(used), time.time() - t)); show('  corte de 5%', s < cut, y, said)
if __name__ == '__main__': main(sys.argv[1])
