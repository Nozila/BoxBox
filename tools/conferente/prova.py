# The judge against the rules, on the same endings of the replay: python prova.py <folder with repeticao-*/> <examples.jsonl.gz>
# Each list is judged by a model that never saw it. The replay has to have been run with [grupos] in the message of the commit.
# 2026-12-30, 338 orders of 33 lists: it did not win, and is not in the program. Of the false "done" it holds 38%, and 5% of the right ones; with 80 orders it was already there, so it is not for lack of examples of this kind.
import collections,glob,os,re,sys
sys.dont_write_bytecode=True
import numpy as np
from treina import *
sys.stdout.reconfigure(encoding='utf-8'); S=sys.argv[1]; base={};G=collections.defaultdict(dict)
for f in glob.glob(S+'/repeticao-*/repeticao-*.txt'):
    for l in open(f,encoding='utf-8-sig'):
        p=l.rstrip('\n').split('|')
        if p[0]=='R': base[(int(p[1]),int(p[2]),p[3])]=p[4:]
        if p[0]=='G': G[p[1]][(int(p[2]),int(p[3]),p[4])]=p[5:]
rooms={}
def world(n):
    if n in rooms: return rooms[n]
    out=[]
    for raw in open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../src/laboratorio-%d.txt')%n,encoding='utf-8-sig'):
        l=raw.strip()
        if not l or l[0]=='#': continue
        if l[0]=='=': out.append({'first':None,'r':{}}); continue
        m=re.match(r'\[([^\]]+)\]\s*([^|]*)\|(.*)',l)
        if m: cur=m.group(1); out[-1]['r'][cur]={'t':m.group(3).strip(),'i':[]}; out[-1]['first']=out[-1]['first'] or cur; continue
        if l.startswith('tecla ') or re.match(r'(mouse|direito) .+?: ',l): continue
        g=l.rfind(' > '); l=l[:g].strip() if g>0 else l; q=l.find(' ? '); l=l[:q] if q>0 else l
        k,nm=l.split(':',1); mk=re.search(r':(selecionad[oa]|marcad[oa]|desmarcad[oa]|ligad[oa]|desligad[oa])$',nm); mark=''
        if mk: mark=mk.group(1); nm=nm[:mk.start()]
        v=nm.find(' = '); val=nm[v+3:] if v>0 else ''; nm=nm[:v] if v>0 else nm; out[-1]['r'][cur]['i'].append([k,nm,val,mark])
    rooms[n]=out; return out
ex=[o for o in load(sys.argv[2]) if not o['ask']]; X=table(ex,False); y=np.array([o['y'] for o in ex],float); g=np.array([o['l'] for o in ex]); said=np.array([o['src'] in('certo','falso') for o in ex]); w=np.where(y==1,.5/y.mean(),.5/(1-y.mean()))
model={}
for n in sorted({k[0] for k in base}):
    m=g!=n; b=max(((outside(X[m],y[m],w[m],g[m],line,l),l) for l in GRID['reta'][1]),key=lambda z:auc(z[0][said[m]],y[m][said[m]])); model[n]=(line(X[m],y[m],w[m],b[1])[0],np.quantile(b[0][said[m]&(y[m]==1)],.05))
def held(k,v):
    wd=world(k[0])[k[1]]; o={'p':v[5],'tela':wd['r'][v[4]],'ini':wd['r'][wd['first']],'disse':''}; f,c=model[k[0]]; return f(np.array([dense(o)]))[0]<c
def row(name,d,inn):
    ks=[k for k in d if inn(k[0]) and '?' not in base[k][5] and d[k][0] in('FEITO','MENTIU') and base[k][0]!='SEM']
    bad=[k for k in ks if d[k][0]=='MENTIU'];good=[k for k in ks if d[k][0]=='FEITO']; H={k:held(k,d[k]) for k in ks}; it=lambda l:len({k[:2] for k in l})
    print('  %-22s finais %4d | FALSOS %3d (%2d pedidos): regras evitam %3d (%2d), conferente %3d (%2d) | CERTOS %3d: regras estragam %2d, conferente segura %2d (%d pedidos)'%(name,len(ks),len(bad),it(bad),sum(base[k][0]!='MENTIU' for k in bad),it([k for k in bad if base[k][0]!='MENTIU']),sum(H[k] for k in bad),it([k for k in bad if H[k]]),len(good),sum(base[k][0]!='FEITO' for k in good),sum(H[k] for k in good),it([k for k in good if H[k]])))
for nm,inn in(('TODAS',lambda n:True),('29,32,45,47',lambda n:n in{29,32,45,47}),('29,32',lambda n:n in{29,32})):
    print('ORDENS',nm); row('com todas as regras',base,inn)
    for q in('pousou-fim-resposta','pousou','fim','juizo-fim'): row('sem '+q,G[q],inn)
b=line(X,y,w,.1)[1]; print('pesos'); 
for i in np.argsort(-abs(b*X.std(0)))[:14]: print('   %-22s %.2f'%(NAMES[i],b[i]*X[:,i].std()))
import time; t=time.perf_counter(); [dense(o) for o in ex]; print('ms por tela (python)',(time.perf_counter()-t)*1000/len(ex))
