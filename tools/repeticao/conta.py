# The totals of a replay. SEM: the rules went to a screen the model was never asked about, so nobody knows; it counts neither way.
import collections, glob, sys
sys.stdout.reconfigure(encoding='utf-8'); by = collections.defaultdict(collections.Counter); cost = collections.defaultdict(list)
for f in glob.glob((sys.argv[1] if len(sys.argv) > 1 else '.') + '/repeticao-*.txt'):
    for l in open(f, encoding='utf-8-sig'):
        p = l.rstrip('\n').split('|')
        if p[0].startswith('FALHA') or 'faltou' in p[0]: print(l.strip())
        if p[0] != 'R': continue
        for k in (int(p[1]), 'total'): by[k][p[4]] += 1; cost[k].append((float(p[5]), int(p[6]), int(p[7])))
for k in sorted(by, key=str):
    c, n = by[k], sum(by[k].values()); known = n - c['SEM']; print('%5s: %3d de %3d sabidos (%.0f%%), %d mentiu, %d quase, %d nao, %d sem gravação; %.1f s, %.1f olhadas, %.1f perguntas por pedido' % (k, c['FEITO'], known, 100.0 * c['FEITO'] / max(1, known), c['MENTIU'], c['QUASE'], c['NAO'], c['SEM'], sum(x[0] for x in cost[k]) / n, sum(x[1] for x in cost[k]) / n, sum(x[2] for x in cost[k]) / n))
