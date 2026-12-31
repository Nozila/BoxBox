# python pack.py <folder> <mouse,mic>: from the pictures of out/ to the layers the program shows, and the list of where each one goes. Lines of a thing that is not asked for stay as they were.
import sys,os
to,what=sys.argv[1],(sys.argv[2] if len(sys.argv)>2 else 'mouse,mic,cam').split(','); sys.argv=['x','1','1']
from trace import *
os.makedirs(to,exist_ok=True); lines=[]
def put(name,rgb,al,whole=False):
    h,w=al.shape; img=rgba(np.clip(rgb,0,1),np.clip(al,0,1)); part,at=(img,(0,0,w,h)) if whole else crop(img,al); png(to+'/'+name+'.png',part); lines.append('%s %.5f %.5f %.5f %.5f'%(name,at[0]/w,at[1]/h,at[2]/w,at[3]/h))
one=lambda a:np.ones(a.shape+(3,),F)
def L(n):
    q=np.load('out/'+n+'.npz'); d={k:q[k].copy() for k in q.files}; a=d['a']; h,w=a.shape[:2]; yy,xx=np.mgrid[0:h,0:w]; e=(1-sm(.80,.995,((np.abs(xx/(w-1)*2-1)**5+np.abs(yy/(h-1)*2-1)**5)**.2))).astype(F); solid=a[...,3]>.93 # nothing of the light or of the shadow reaches the border
    if n[:3] in ('mic','cam'): # what stands on a foot keeps only the shadow near the foot: on a white page the far one was seen as two grey walls
        ys,xs=np.where(solid); low=ys.max(); foot=xs[ys>low-(low-ys.min())*.10]; r=(foot.max()-foot.min())/2.; cx=(foot.max()+foot.min())/2.; far=np.sqrt(((xx-cx)/(r*1.75))**2+((yy-(low-r*.30))/(r*.80))**2); rim=blur(solid.astype(F),1)>.22; a[...,3]=np.where(rim,a[...,3],a[...,3]*(1-sm(.45,1.,far))*.8).astype(F)
    if n[:5]=='mouse': rim=blur(solid.astype(F),1)>.22; a[...,3]=np.where(rim,a[...,3],a[...,3]*.62*sm(0,.30,a[...,3])).astype(F) # a light shadow, or on a white page it weighs more than the mouse
    a[...,3]=np.where(solid,a[...,3],a[...,3]*e); d['g']=d['g']*np.where(solid,1,e); return d
def moved(u,d,extra=0): # only what is different from the picture at rest
    x=np.abs(d['a'][...,:3]-u['a'][...,:3]).max(-1)*(d['a'][...,3]>.93); m=np.maximum((x>.012).astype(F),extra); return np.clip(blur(m,1)*2.4,0,1)*d['a'][...,3]
if 'mouse' in what:
    import mouse_m as M; u=L('mouse-up'); a=u['a']; put('mouse',a[...,:3],a[...,3],True); put('mouse-luz',one(u['g']),u['g'],True)
    for n in range(5): d=L('mouse-down%d'%n); put('mouse-baixo%d'%n,d['a'][...,:3],moved(u,d,(d['i'][...,n]>.02)*1.)); put('mouse-parte%d'%n,one(u['g']),u['i'][...,n]); put('mouse-passo%d'%n,one(u['g']),u['s'][...,n])
    for w in (1,2): d=L('mouse-w%d'%w); put('mouse-roda%d'%w,d['a'][...,:3],moved(u,d))
    lines+=M.spots()
if 'mic' in what:
    import mic_m as K; u=L('mic-up'); d=L('mic-down0'); a=u['a']; put('mic',a[...,:3],a[...,3],True); put('mic-luz',one(u['g']),u['g']); put('mic-botao',d['a'][...,:3],moved(u,d,(d['i'][...,0]>.02)*1.))
    for n in range(K.N): put('mic-nivel%d'%n,one(u['g']),u['s'][...,n])
    lines+=K.spots()
if 'cam' in what: u=L('cam-up'); a=u['a']; put('cam',a[...,:3],a[...,3],True); put('cam-luz',one(u['g']),u['g'])
names={l.split(' ')[0] for l in lines}; at=to+'/lugares.txt'; old=open(at).read().split('\n') if os.path.exists(at) else []; mine=lambda n:'mouse' if n.startswith('mouse') or n.startswith('ponto') else 'cam' if n.startswith('cam') else 'mic'
old=[l for l in old if l and l.split(' ')[0] not in names and mine(l.split(' ')[0]) not in what]; open(at,'w',newline='\n').write('\n'.join(old+lines)+'\n')
