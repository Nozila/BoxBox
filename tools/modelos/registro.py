# O registro de cada teste de modelo: um arquivo so (registro.jsonl), uma linha por parte medida.
#
#   python registro.py passado  <pasta do registro> --agentes <pasta> --medicoes <pasta> [--antigas <pasta>] --repo <repositorio>
#   python registro.py nova     <pasta do registro> --nota <arquivo> --prova <lista usada> --modelo <id> --execucao <numero> --repo <repositorio> [--ajuste <nome>] [--placa <csv do nvidia-smi>]
#   python registro.py medida   <pasta do registro> --json <arquivo com os campos>      (conversa, desenho, voz)
#   python registro.py resumo   <pasta do registro> <saida.md>
#
# Rodar de novo nao repete nada: cada linha tem a impressao do bruto de onde saiu, e o bruto fica junto em bruto.zip.
# O registro nao guarda o nome do computador, da conta, nem o texto dos pedidos. O resumo so tem contas.
import argparse, datetime, functools, glob, hashlib, json, math, os, re, subprocess, sys, zipfile

AQUI = os.path.dirname(os.path.abspath(__file__))
FICHAS = json.load(open(os.path.join(AQUI, 'fichas.json'), encoding='utf-8'))
FIM = {'FEITO': 'certo', 'QUASE': 'quase', 'MENTIU': 'falso', 'NAO': 'errado', 'NÃO': 'errado'}
PEDIDO = re.compile(r'^\s*(FEITO|QUASE|MENTIU|NAO|NÃO)\s+([\d.]+) s, (\d+) passos', re.M)

def impressao(b): return hashlib.sha256(b).hexdigest()
def ler(f): return open(f, 'rb').read()
@functools.lru_cache(maxsize=None)
def git(repo, *a):
    r = subprocess.run(['git', '-C', repo, *a], capture_output=True); return r.stdout.decode('utf-8', 'replace') if r.returncode == 0 else ''

class Registro:
    def __init__(s, pasta):
        s.pasta = pasta; os.makedirs(pasta, exist_ok=True); s.arq = os.path.join(pasta, 'registro.jsonl'); s.zip = os.path.join(pasta, 'bruto.zip')
        s.l = [json.loads(x) for x in open(s.arq, encoding='utf-8') if x.strip()] if os.path.exists(s.arq) else []; s.tem = {x['id'] for x in s.l}; s.novas = 0
    def poe(s, x, bruto=None, nome=None):
        if x['id'] in s.tem: return False
        if bruto is not None:
            x['bruto'] = x['id'] + '-' + nome
            with zipfile.ZipFile(s.zip, 'a', zipfile.ZIP_DEFLATED) as z:
                if x['bruto'] not in z.namelist(): z.writestr(x['bruto'], bruto)
        s.l.append(x); s.tem.add(x['id']); s.novas += 1; return True
    def grava(s):
        s.l.sort(key=lambda x: (x['data'], x['id'])); t = s.arq + '.novo'
        with open(t, 'w', encoding='utf-8', newline='\n') as f:
            for x in s.l: f.write(json.dumps(x, ensure_ascii=False) + '\n')
        os.replace(t, s.arq)

def ficha(id):
    f = FICHAS.get(id)
    return dict(modelo=id, **({k: f[k] for k in ('nome', 'fabricante', 'licenca', 'fonte', 'revisao', 'oficial', 'arquivos', 'bytes') if k in f} if f else {'nome': id, 'falta': 'sem ficha em fichas.json'}))

def conta(t):
    """O que uma nota do laboratorio diz. None quando nada foi medido (jogo aberto, faltou o modelo)."""
    p = [(FIM[a], float(b), int(c)) for a, b, c in PEDIDO.findall(t)]
    if not p: return None
    n = lambda q: sum(1 for x in p if x[0] == q); passos = sum(x[2] for x in p); seg = sum(x[1] for x in p); o = dict(pedidos=len(p), certos=n('certo'), quase=n('quase'), falsos=n('falso'), errados=n('errado'), segundos_por_pedido=round(seg / len(p), 1), passos=passos, segundos_por_passo=round(seg / passos, 1) if passos else None)
    leu = [tuple(map(int, x)) for x in re.findall(r'leu (\d+) em (\d+) ms', t)]; fez = [tuple(map(int, x)) for x in re.findall(r'escreveu (\d+) em (\d+) ms', t)]
    # uma resposta de poucas letras nao mede velocidade
    fez = [x for x in fez if x[0] >= 12 and x[1] > 0]; leu = [x for x in leu if x[0] >= 200 and x[1] > 0]
    if fez: o['tokens_s_escrita'] = round(sum(a for a, _ in fez) * 1000 / sum(b for _, b in fez), 1)
    if leu: o['tokens_s_leitura'] = round(sum(a for a, _ in leu) * 1000 / sum(b for _, b in leu), 1)
    sem = len(re.findall(r'SEM IA, e não conta', t))
    if sem: o['sem_resposta_do_servico'] = sem
    r = re.search(r'== novo: (\d+)/(\d+) cumpridos, (\d+) ditos prontos sem estar', t)
    if not r: o['incompleta'] = True # cortada no meio: vale o que terminou
    elif (int(r[1]), int(r[2]), int(r[3])) != (o['certos'], o['pedidos'], o['falsos']): o['confere'] = 'o fim da nota diz %s de %s, %s falsos' % (r[1], r[2], r[3])
    return o

def execucoes(pasta):
    f = os.path.join(pasta, 'execucoes.tsv'); return dict(x.split()[:2] for x in open(f, encoding='utf-8') if len(x.split()) > 1) if os.path.exists(f) else {}

def versao(repo, execucao, cache):
    c = cache.get(execucao)
    if not c: return {}
    m = re.search(r'AssemblyVersion\("([\d.]+?)(?:\.0)?"\)', git(repo, 'show', c + ':src/Host.cs')); return dict(boxbox=m[1] if m else None, commit=c[:8])

@functools.lru_cache(maxsize=None)
def prova(repo, lista):
    h = git(repo, 'rev-list', '--all', '--', 'src/laboratorio-%s.txt' % lista).split()
    v = {git(repo, 'rev-parse', c + ':src/laboratorio-%s.txt' % lista).strip()[:12] for c in h}; v.discard('')
    return v.pop() if len(v) == 1 else None # mudou depois de escrita: nao da para saber qual foi

def maquina(pasta, quando):
    f = os.path.join(pasta, 'maquinas.json')
    for m in json.load(open(f, encoding='utf-8')) if os.path.exists(f) else []:
        if m['de'] <= quando < m['ate']: return {k: v for k, v in m.items() if k not in ('de', 'ate')}
    return {}

def agora_aqui():
    """Processador, placa, memoria e driver, e nada que diga de quem e o computador."""
    o = {}
    try:
        a = [x.strip() for x in subprocess.run(['nvidia-smi', '--query-gpu=name,memory.total,driver_version', '--format=csv,noheader,nounits'], capture_output=True, timeout=20).stdout.decode().splitlines()[0].split(',')]
        o.update(placa=a[0], placa_mb=int(a[1]), driver=a[2])
    except (OSError, IndexError, ValueError, subprocess.TimeoutExpired): pass
    try:
        t = subprocess.run(['powershell', '-NoProfile', '-Command', "(Get-CimInstance Win32_Processor | Select-Object -First 1).Name; [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1GB)"], capture_output=True, timeout=60).stdout.decode('utf-8', 'replace').split('\n')
        o.update(processador=t[0].strip(), memoria_gb=int(t[1]))
    except (OSError, IndexError, ValueError, subprocess.TimeoutExpired): pass
    return o

def nota(r, repo, cache, f, modelo, lista, parte, execucao, ajuste, data, onde=None, extra=None, versao_prova=None, bruto=None):
    b = bruto if bruto is not None else ler(f); t = b.decode('utf-8', 'replace'); c = conta(t)
    if not c: return False
    x = dict(id=impressao(b)[:16], tarefa='usar o computador', **ficha(modelo)); x.update(prova='lista %s' % lista, parte=parte, prova_versao=versao_prova or prova(repo, lista), ajuste=ajuste or None, resultado=c, onde=onde or FICHAS.get(modelo, {}).get('onde', 'placa'), computador=maquina(r.pasta, data), execucao=execucao, data=data); x.update(versao(repo, execucao, cache)); x.update(extra or {})
    return r.poe(x, b, os.path.basename(f))

def dia(f): return datetime.datetime.fromtimestamp(os.path.getmtime(f)).strftime('%Y-%m-%d %H:%M')

def passado(a):
    r = Registro(a.pasta); cache = execucoes(a.pasta); sabe = json.load(open(os.path.join(a.pasta, 'anotacoes.json'), encoding='utf-8')) if os.path.exists(os.path.join(a.pasta, 'anotacoes.json')) else [] # a execucao de notas antigas, lida do roteiro que as fez
    # a mesma nota existe em notas e em notas/var: a de var diz com que ajuste foi, a outra diz a hora
    ajuste = {}; N = os.path.join(a.agentes, 'notas')
    for f in glob.glob(os.path.join(N, 'var', '*.txt')):
        m = re.match(r'(.+?)-((?:mage|fara|gemini|qwen)[^/\\]*)$', os.path.basename(f)); ajuste.setdefault(impressao(ler(f)), (m[1], m[2], f))
    fora = []; visto = set()
    def uma(f, nome, aj, quando):
        m = re.match(r'(?P<m>.+?)-(?P<l>\d\d)(?:-(?P<j>antes|depois|rapido))?(?:-p?(?P<p>\d[a-c]?))?(?:-(?P<e>\d{11}))?\.txt$', nome)
        if not m: fora.append(nome); return
        mod = {'opencode-go-haiku': 'claude-haiku-5.5', 'opencode-haiku': 'claude-haiku-5.5', 'claude-haiku-5-5': 'claude-haiku-5.5', 'cortada-mage': 'mage-4b', 'mage': 'mage-4b'}.get(m['m'], m['m']); h = impressao(ler(f)); visto.add(h)
        achou = next((y['execucao'] for y in sabe if re.search(y['nome'], nome)), None); e = m['e'] or achou
        x = {} if m['e'] else {'falta': 'a execucao foi lida do roteiro' if achou else 'a execucao nao foi anotada', 'rodada': re.sub(r'-p?\d[a-c]?$', '-partes', nome[:-4]) if m['p'] else nome[:-4]}
        if nome.startswith('cortada'): x['falta'] = 'cortada'
        if not nota(r, a.repo, cache, f, mod, m['l'], m['p'], e, aj or m['j'], quando, extra=x) and h[:16] not in r.tem: fora.append(nome)
    for f in sorted(glob.glob(os.path.join(N, '*.txt'))):
        nome = os.path.basename(f)
        if nome.startswith('nativo-'): nativa(r, f, nome); continue
        v = ajuste.get(impressao(ler(f))); uma(f, nome, v[0] if v else None, dia(f))
    for h, (aj, nome, f) in ajuste.items():
        if h not in visto: uma(f, nome, aj, dia(f))
    for f in glob.glob(os.path.join(N, 'interrompidas', '*.txt')):
        m = re.match(r'(\d\d)-(\d)', os.path.basename(f))
        if m: nota(r, a.repo, cache, f, 'mage-4b', m[1], m[2], None, 'interrompida', dia(f), extra={'falta': 'interrompida; a execucao nao foi anotada'})
    for f in glob.glob(os.path.join(a.antigas, '*.txt')) if a.antigas else []:
        nome = os.path.basename(f); m = re.match(r'(gemini|lab45\w?(?:-400-\d)?|conta|final|trava|ineditos)-(\d+|resto)\.txt$', nome)
        if m: nota(r, a.repo, cache, f, 'gemini' if m[1] == 'gemini' else 'nao-anotado', m[2], None, None, None if m[1] == 'gemini' else m[1], dia(f), onde='nuvem' if m[1] == 'gemini' else 'nao anotado', extra={'falta': 'medida de 27/12: a versao' + ('' if m[1] == 'gemini' else ' e o modelo') + ' nao foi anotada'})
    mira(r, a.agentes); desenho(r, a.agentes); medicoes(r, a, cache); r.grava(); print('%d linhas novas, %d no registro' % (r.novas, len(r.l)))
    if fora: print('sem medida dentro, ou nome que nao conheco: ' + ', '.join(sorted(set(fora))))

def nativa(r, f, nome):
    b = ler(f); t = b.decode('utf-8', 'replace'); m = re.match(r'nativo-(pensa90-)?(lista-)?mage-(\d\d)-(\d+)', nome); p = re.findall(r'^(FEITO|QUASE|MENTIU|NAO|NÃO) ([\d.]+) s, (\d+) passos', t, re.M)
    if not p or not m: return
    p = [(FIM[a], float(s), int(k)) for a, s, k in p]; n = lambda q: sum(1 for x in p if x[0] == q); passos = sum(x[2] for x in p); seg = sum(x[1] for x in p)
    c = dict(pedidos=len(p), certos=n('certo'), quase=n('quase'), falsos=n('falso'), errados=n('errado'), segundos_por_pedido=round(seg / len(p), 1), passos=passos, segundos_por_passo=round(seg / passos, 1) if passos else None)
    r.poe(dict(id=impressao(b)[:16], tarefa='usar o computador', **ficha('mage-4b'), prova='lista %s' % m[3], parte='a partir do ' + m[4], prova_versao=None, ajuste='fora do Box Box' + (', lista na mensagem' if m[2] else '') + (', pensa 90' if m[1] else ''), resultado=c, onde='placa', computador=maquina(r.pasta, dia(f)), execucao=None, data=dia(f), falta='programa de teste em Python, sem o agente do Box Box'), b, nome)

def mira(r, A):
    for f in glob.glob(os.path.join(A, 'cuda-*.txt')) + glob.glob(os.path.join(A, 'mira-*.txt')):
        b = ler(f); t = b.decode('utf-8', 'replace'); m = re.search(r'^(\w+) escala 1: (\d+)/(\d+) certos, ([\d.]+) s cada', t, re.M); nome = os.path.basename(f)
        mod = {'fara': 'fara-4b', 'guiowl': 'guiowl-4b', 'qwen': 'qwen3.5-4b', 'mage': 'mage-4b'}[re.split('[-.]', nome)[1]]; v = re.search(r'memoria da placa: (\d+) MiB', t)
        feitos = [float(x) for x in re.findall(r'^  .+?: (\d+) s,', t, re.M)]
        if m: c = dict(pedidos=int(m[3]), certos=int(m[2]), errados=int(m[3]) - int(m[2]), segundos_por_passo=float(m[4]))
        elif feitos: c = dict(pedidos=len(feitos), certos=None, segundos_por_passo=round(sum(feitos) / len(feitos), 1), incompleta=True)
        else: continue
        if v: c['placa_usada_mb'] = int(v[1])
        r.poe(dict(id=impressao(b)[:16], tarefa='achar o botao na imagem', **ficha(mod), prova='16 alvos do Paint', parte=None, prova_versao='1', ajuste=None, resultado=c, onde='placa' if nome.startswith('cuda') else 'processador', computador=maquina(r.pasta, dia(f)), execucao=None, data=dia(f)), b, nome)

def desenho(r, A):
    for d, mod, prova_ in (('img', 'flux2-klein-4b', 'desenhos 1'), ('img-pt', 'flux2-klein-4b', '6 pedidos em portugues'), ('img-dif', 'flux2-klein-4b', '6 pedidos dificeis'), ('img-mem', 'flux2-klein-4b', 'com menos placa'), ('img-z', 'z-image-turbo', '6 pedidos dificeis'), ('img-bon', None, None)):
        for f in glob.glob(os.path.join(A, 'flux', d, '*.log')):
            b = ler(f); t = b.decode('utf-8', 'replace'); s = re.search(r'DGL execution completed in ([\d.]+) s', t) or re.search(r'completed in ([\d.]+)s', t); q = mod
            if q is None:
                g = re.search(r'model family: ([^(\n]*)\(([^)\n]+)\)', t); q = 'bonsai-imagem'; prova_ = 'desenhos 1'; extra = {'falta': 'arquivo: ' + g[2]} if g else {}
            else: extra = {}
            salvou = '1/1 images saved' in t; c = dict(pedidos=1, certos=None, saiu_imagem=salvou, segundos_por_pedido=float(s[1]) if s else None); v = f[:-4] + '.vram'
            if os.path.exists(v):
                n = [int(x) for x in ler(v).decode().split() if x.isdigit()]
                if n: c['placa_usada_mb'] = max(n)
            n = os.path.basename(f)[:-4]; r.poe(dict(id=impressao(b)[:16], tarefa='desenhar por imagem', **ficha(q), prova=prova_, parte=n, prova_versao='1', ajuste={'placa2': 'ate 2 GB de placa', 'placa3': 'ate 3 GB de placa', 'placa4': 'ate 4 GB de placa', 'placa6': 'ate 6 GB de placa'}.get(n), resultado=c, onde='processador' if n == 'semplaca' else 'placa', computador=maquina(r.pasta, dia(f)), execucao=None, data=dia(f), **{'falta': extra.get('falta', '') + ('; ' if extra else '') + 'so tempo e memoria: ninguem deu nota ao desenho'}), b, d + '-' + n + '.log')

def medicoes(r, a, cache):
    """As medicoes guardadas pelo proprio programa. A mesma medida ja entrou pela nota: so entra aqui a que nao tem nota."""
    tem = {}
    for f in glob.glob(os.path.join(a.agentes, 'notas', '**', '*.txt'), recursive=True):
        t = ler(f).decode('utf-8', 'replace'); tem.setdefault(tuple(round(float(x[1]), 1) for x in PEDIDO.findall(t)), f)
    casou = 0; novas = 0
    for f in sorted(glob.glob(os.path.join(a.medicoes, 'medicao-*.jsonl'))):
        b = ler(f); l = []
        for x in b.decode('utf-8', 'replace').splitlines():
            try: l.append(json.loads(x))
            except ValueError: pass
        c = next((x for x in l if x.get('q') == 'medicao'), None); fim = [x for x in l if x.get('q') == 'fim']
        if not c or not fim: continue
        k = [float(x['t']) for x in fim]
        if any(len(y) == len(k) and all(abs(i - j) <= .11 for i, j in zip(k, y)) for y in tem): casou += 1; continue
        n = lambda q: sum(1 for x in fim if x['fim'] == q); passos = sum(1 for x in l if x.get('q') == 'passo'); seg = sum(k); lista, _, parte = c['lista'].partition('-'); mod = {'claude-haiku-5-5': 'claude-haiku-5.5'}.get(c['modelo'], c['modelo'])
        o = dict(pedidos=len(fim), certos=n('certo'), quase=n('quase'), falsos=n('falso'), errados=n('errado'), segundos_por_pedido=round(seg / len(fim), 1), passos=passos, segundos_por_passo=round(seg / passos, 1) if passos else None)
        if not any(x.get('q') == 'acabou' for x in l): o['incompleta'] = True
        novas += r.poe(dict(id=impressao(b)[:16], tarefa='usar o computador', **ficha(mod), prova='lista %s' % lista, parte=parte or None, prova_versao=prova(a.repo, lista), ajuste=None, resultado=o, onde=FICHAS.get(mod, {}).get('onde', 'placa'), computador=maquina(r.pasta, c['em'][:16]), execucao=None, data=c['em'][:16], falta='sem nota: a execucao e o ajuste nao foram anotados'), b, os.path.basename(f))
    print('medicoes do programa: %d ja estavam numa nota, %d so existiam ali' % (casou, novas))

def nova(a):
    if not os.path.exists(a.nota): print('registro: a medida nao deixou nota'); return
    a.ajuste = None if a.ajuste in (None, '', 'normal') else a.ajuste; r = Registro(a.pasta); m = re.match(r'(\d+)-(\d\w?)', os.path.basename(a.prova)); b = ler(a.prova); cache = {}
    if a.execucao:
        t = os.path.join(a.pasta, 'execucoes.tsv'); cache = execucoes(a.pasta)
        if a.execucao not in cache:
            s = subprocess.run(['gh', 'api', 'repos/Nozila/BoxBox/actions/runs/' + a.execucao, '-q', '.head_sha'], capture_output=True).stdout.decode().strip()
            if re.fullmatch('[0-9a-f]{40}', s): cache[a.execucao] = s; open(t, 'a', encoding='utf-8', newline='\n').write(a.execucao + '\t' + s + '\n')
    quando = datetime.datetime.now().strftime('%Y-%m-%d %H:%M'); x = {'computador': agora_aqui()}
    v = prova(a.repo, m[1]) if m else None; x['prova_parte'] = impressao(b)[:12]
    if a.placa and os.path.exists(a.placa): # cada linha: hora, parte, clock, uso, temperatura e, quando houver, memoria usada
        l = [y.split()[2].split(',') for y in list(open(a.placa, encoding='utf-8', errors='replace'))[int(a.pula or 0):] if len(y.split()) > 2 and m and y.split()[1] == '%s-%s' % (m[1], m[2])] # so as linhas desta medida: a mesma parte ja pode ter sido medida antes
        n = [[int(z) if z.strip().isdigit() else 0 for z in y] for y in l]
        if n: x['placa_durante'] = dict(clock_max=max(y[0] for y in n), temperatura_max=max(y[2] for y in n if len(y) > 2), **({'usada_mb': max(y[3] for y in n)} if len(n[0]) > 3 else {}))
    ok = nota(r, a.repo, cache, a.nota, a.modelo, m[1] if m else os.path.basename(a.prova), m[2] if m else None, a.execucao, a.ajuste, quando, extra=x, versao_prova=v)
    r.grava(); print('registro: ' + ('mais uma, %d no total' % len(r.l) if ok else 'nada novo nesta nota'))

def medida(a):
    r = Registro(a.pasta); b = ler(a.json); x = json.loads(b)
    for k in ('tarefa', 'modelo', 'prova', 'prova_versao', 'resultado'):
        if k not in x: sys.exit('falta o campo ' + k)
    y = dict(id=impressao(b)[:16], tarefa=x['tarefa'], **ficha(x['modelo'])); y.update({k: x.get(k) for k in ('prova', 'parte', 'prova_versao', 'ajuste', 'resultado', 'boxbox', 'execucao')}); y.update(onde=x.get('onde', 'placa'), computador=agora_aqui(), data=datetime.datetime.now().strftime('%Y-%m-%d %H:%M'))
    ok = r.poe(y, b, os.path.basename(a.json)); r.grava(); print('registro: ' + ('mais uma, %d no total' % len(r.l) if ok else 'ja estava'))

# ---- o resumo, sem nada pessoal
def faixa(c, n):
    """Entre quanto e quanto a taxa de verdade deve estar, com 95% de confianca (Wilson)."""
    z = 1.96; p = c / n; m = (p + z * z / (2 * n)) / (1 + z * z / n); d = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / (1 + z * z / n); return round((m - d) * 100), round((m + d) * 100)
def quanto(n): return 'pouco' if n < 20 else 'médio' if n < 60 else 'bom'
def junta(l):
    s = lambda k: sum(x['resultado'].get(k) or 0 for x in l); n = s('pedidos'); passos = s('passos'); seg = sum((x['resultado'].get('segundos_por_pedido') or 0) * x['resultado']['pedidos'] for x in l); v = [(x['resultado']['tokens_s_escrita'], x['resultado']['passos'] or 1) for x in l if x['resultado'].get('tokens_s_escrita')]
    return dict(n=n, certos=s('certos'), falsos=s('falsos'), quase=s('quase'), passo=seg / passos if passos else None, pedido=seg / n if n else None, tk=sum(a * b for a, b in v) / sum(b for _, b in v) if v else None)
def virgula(x, c=1): return '' if x is None else ('%.*f' % (c, x)).replace('.', ',')

def grupos(l):
    """Uma medida: o mesmo modelo, na mesma prova, na mesma versao dela e do Box Box, com o mesmo ajuste."""
    g = {}
    for x in l: g.setdefault((x['modelo'], x['prova'], x.get('prova_versao'), x.get('execucao') or x.get('rodada'), x.get('ajuste')), []).append(x)
    return g

def resumo(a):
    r = Registro(a.pasta); usa = [x for x in r.l if x['tarefa'] == 'usar o computador' and x['modelo'] != 'nao-anotado']; o = []; w = o.append
    w('# O que já foi medido em cada modelo\n'); w('Feito por `tools/modelos/registro.py`, a partir de %d medições de %s a %s. Os pedidos são inventados e as telas são de exemplo. Cada linha é uma medida: o mesmo modelo, a mesma prova e a mesma versão do Box Box. Provas diferentes não se somam numa nota só.\n' % (len(r.l), min(x['data'] for x in r.l)[:10], max(x['data'] for x in r.l)[:10]))
    pc = {json.dumps({k: v for k, v in x['computador'].items() if k != 'driver'}, sort_keys=True, ensure_ascii=False) for x in r.l if x['computador']}; w('Computadores: ' + '; '.join('%s, %s de %s GB, %s GB de memória' % (m.get('processador', '?'), m.get('placa', 'sem placa'), round(m.get('placa_mb', 0) / 1024), m.get('memoria_gb', '?')) for m in map(json.loads, sorted(pc))) + '.\n')
    w('**Pouco**: menos de 20 pedidos. **Médio**: de 20 a 59. **Bom**: 60 ou mais. "Pronto falso" é dizer que terminou sem ter terminado.\n'); g = grupos(usa); por = {}; primeira = {}
    for k, l in g.items(): # a lista e inedita ate alguem ser medido nela: depois disso o programa ja pode ter mudado por causa dela
        d = min(x['data'] for x in l)
        if k[1] not in primeira or d < primeira[k[1]][0]: primeira[k[1]] = (d, k)
    nova_ = lambda k: primeira[k[1]][1] == k or k[3] is not None and not k[4] and primeira[k[1]][1][3] == k[3]
    for k, l in g.items(): por.setdefault((k[1], k[2]), {}).setdefault(k[0], []).append((min(x['data'] for x in l), k, l))
    w('## Usar o computador: modelos na mesma prova\n'); w('Só provas feitas por mais de um modelo. De cada um entra a primeira medida completa sem ajuste; as repetidas ficam fora, porque o programa já tinha mudado por causa delas.\n'); w('| Prova | Modelo | Versão | Era inédita | Certos | Prontos falsos | Tempo por passo |'); w('|---|---|---|---|---|---|---|')
    for p in sorted(por, key=str):
        if len(por[p]) < 2: continue
        base = {}
        for m, v in por[p].items():
            v = [y for y in v if not y[1][4] or y[1][4] in ('normal', 'antes')] or v; cheia = max(junta(y[2])['n'] for y in v); base[m] = next(y for y in sorted(v, key=lambda y: y[0]) if junta(y[2])['n'] >= cheia * .8)
        for m, (d, k, l) in sorted(base.items(), key=lambda y: -junta(y[1][2])['certos'] / junta(y[1][2])['n']):
            j = junta(l); w('| %s | %s | %s | %s | %d de %d | %d | %s s |' % (p[0], l[0]['nome'], ((l[0].get('boxbox') or '') + ' ' + (l[0].get('commit') or '')).strip() or 'não anotada', 'sim' if nova_(k) else 'não', j['certos'], j['n'], j['falsos'], virgula(j['passo'])))
    w('\n## Usar o computador: cada modelo\n'); w('Só provas inéditas: a primeira medida de cada lista, antes de o programa mudar por causa dela. As listas têm dificuldades parecidas, e não iguais, e o programa mudou entre elas. Por isso a faixa é só a da sorte, e esta tabela **não** diz qual modelo ganha: isso só a prova em comum, na mesma versão, diz.\n'); w('| Modelo | Tamanho | Certos em provas inéditas | Quanto foi medido | Faixa | Prontos falsos | Tempo por passo | Tokens por segundo |'); w('|---|---|---|---|---|---|---|---|'); linhas = []
    for m in sorted({x['modelo'] for x in usa}):
        v = [(k, l) for k, l in g.items() if k[0] == m]; l = [x for k, y in v if nova_(k) for x in y]; todas = [x for _, y in v for x in y]
        if not l: linhas.append((-1, m, None, todas, 0)); continue
        j = junta(l); j['tk'] = junta(todas)['tk']; linhas.append((j['certos'] / j['n'], m, j, l, sum(1 for k, _ in v if nova_(k))))
    for t, m, j, l, q in sorted(linhas, key=lambda y: (-y[0], y[1])):
        cab = '| %s | %s | ' % (l[0]['nome'], virgula(l[0]['bytes'] / 1e9) + ' GB' if l[0].get('bytes') else 'na internet')
        if j is None: w(cab + 'nenhuma: só fez prova já usada | | | | | |'); continue
        f = faixa(j['certos'], j['n']); w(cab + '%d de %d | %s, %d %s | %d%% a %d%% | %d | %s s | %s |' % (j['certos'], j['n'], quanto(j['n']), q, 'prova' if q == 1 else 'provas', f[0], f[1], j['falsos'], virgula(j['passo']), virgula(j['tk'], 0)))
    w('\n## Todas as medidas de usar o computador\n'); w('| Data | Modelo | Prova | Versão | Ajuste | Certos | Prontos falsos | Tempo por pedido |'); w('|---|---|---|---|---|---|---|---|')
    for k, l in sorted(g.items(), key=lambda y: min(x['data'] for x in y[1])): j = junta(l); w('| %s | %s | %s | %s | %s | %d de %d | %d | %s s |' % (min(x['data'] for x in l), l[0]['nome'], k[1], ((l[0].get('boxbox') or '') + ' ' + (l[0].get('commit') or '')).strip() or 'não anotada', k[4] or '', j['certos'], j['n'], j['falsos'], virgula(j['pedido'])))
    for tarefa, titulo in (('achar o botao na imagem', 'Achar o botão na imagem'), ('conversar', 'Conversar'), ('desenhar por imagem', 'Desenhar por imagem'), ('ouvir', 'Ouvir'), ('falar', 'Falar'), ('buscar', 'Buscar')):
        l = [x for x in r.l if x['tarefa'] == tarefa]; w('\n## %s\n' % titulo)
        if not l: w('Nada medido ainda.'); continue
        w('| Modelo | Prova | Onde | Certos | Tempo | Placa usada |'); w('|---|---|---|---|---|---|'); h = {}
        for x in l: h.setdefault((x['nome'], x['prova'], x.get('prova_versao'), x['onde'], x.get('ajuste')), []).append(x)
        for k, y in sorted(h.items(), key=str):
            c = [x['resultado'] for x in y]; sabe = [z for z in c if z.get('certos') is not None]; t = [z.get('segundos_por_pedido') or z.get('segundos_por_passo') for z in c]; t = [z for z in t if z]; mb = [z['placa_usada_mb'] for z in c if z.get('placa_usada_mb')]
            w('| %s | %s | %s | %s | %s | %s |' % (k[0], k[1] + (' (' + k[4] + ')' if k[4] else ''), k[3], '%d de %d' % (sum(z['certos'] for z in sabe), sum(z['pedidos'] for z in sabe)) if sabe else 'sem nota, %d feitos' % len(c), virgula(sum(t) / len(t)) + ' s' if t else '', virgula(max(mb) / 1024) + ' GB' if mb else ''))
    ruins = [x for x in r.l if x['modelo'] == 'nao-anotado']
    if ruins: w('\n%d medidas de 27/12 não têm o modelo anotado. Estão guardadas e não entram em conta nenhuma.' % len(ruins))
    open(a.saida, 'w', encoding='utf-8', newline='\r\n').write('\n'.join(o) + '\n'); print(a.saida)

if __name__ == '__main__':
    p = argparse.ArgumentParser(); s = p.add_subparsers(dest='q', required=True)
    x = s.add_parser('passado'); x.add_argument('pasta'); [x.add_argument('--' + k, required=k != 'antigas') for k in ('agentes', 'medicoes', 'antigas', 'repo')]; x.set_defaults(f=passado)
    x = s.add_parser('nova'); x.add_argument('pasta'); [x.add_argument('--' + k, required=k in ('nota', 'prova', 'modelo', 'repo')) for k in ('nota', 'prova', 'modelo', 'execucao', 'repo', 'ajuste', 'placa', 'pula')]; x.set_defaults(f=nova)
    x = s.add_parser('medida'); x.add_argument('pasta'); x.add_argument('--json', required=True); x.set_defaults(f=medida)
    x = s.add_parser('resumo'); x.add_argument('pasta'); x.add_argument('saida'); x.set_defaults(f=resumo)
    a = p.parse_args(); a.f(a)
