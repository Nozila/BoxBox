import sys,os,glob
from trace import *
to=sys.argv[1]; os.makedirs(to,exist_ok=True); lines=[]
def put(name,rgb,al,whole=False):
    H,W=al.shape; img=rgba(np.clip(rgb,0,1),np.clip(al,0,1)); part,at=(img,(0,0,W,H)) if whole else crop(img,al); png(to+'/'+name+'.png',part); lines.append('%s %.5f %.5f %.5f %.5f'%(name,at[0]/W,at[1]/H,at[2]/W,at[3]/H))
def grow(m,r): return np.clip(blur(m,r)*2.2,0,1)
one=lambda a:np.ones(a.shape+(3,),F)
def L(n):
    q=np.load('out/'+n+'.npz'); d={k:q[k].astype(F) if q[k].dtype!=F else q[k].copy() for k in q.files}; a=d['a']; H,W=a.shape[:2]; yy,xx=np.mgrid[0:H,0:W]
    rad=((np.abs(xx/(W-1)*2-1)**3.2+np.abs(yy/(H-1)*2-1)**3.2)**(1/3.2)).astype(F); edge=1-sm(.80,1.0,rad)
    sh=((a[...,:3].max(-1)<.02)|(a[...,3]<.6)).astype(np.uint8); acc=np.minimum.accumulate
    out=(acc(sh,1)|acc(sh[:,::-1],1)[:,::-1]|acc(sh,0)|acc(sh[::-1],0)[::-1]).astype(F); out=blur(out,1)
    tail=lambda v:v*(.25+.75*sm(0,.30,v)); a[...,3]=a[...,3]*(1-out)+tail(a[...,3])*.55*edge*out; g=d['g'] if d['g'].ndim==3 else d['g'][...,None]; d['g']=tail(g)*edge[...,None]; return d
u,d=L('m-up'),L('m-down'); a,g,i=u['a'],u['g'],u['i']; put('mouse',a[...,:3],a[...,3],True); put('mouse-luz',one(g[...,0]),g[...,0],True)
for n,idx in enumerate((1,2,3,4,5)):
    m=grow(np.maximum(i[...,idx],d['i'][...,idx]),2)*(d['a'][...,3]>.5); put('mouse-baixo%d'%n,d['a'][...,:3],m)
for w in (1,2):
    q=L('m-w%d'%w); m=grow(i[...,3],2)*(q['a'][...,3]>.5); put('mouse-roda%d'%w,q['a'][...,:3],m)
u,d=L('k-up'),L('k-down'); a,g=u['a'],u['g']; put('mic',a[...,:3],a[...,3],True); put('mic-luz',one(g[...,0]),g[...,0])
diff=np.abs(d['a'][...,:3]-a[...,:3]).max(-1); H,W=diff.shape; yy,xx=np.mgrid[0:H,0:W]; kx,ky=287.1/520*W,444.1/720*H; rr=np.sqrt((xx-kx)**2+((yy-ky)*1.0)**2)/(W/520); m=np.clip((37-rr)/2,0,1); put('mic-botao',d['a'][...,:3],m)
for n in range(u['l'].shape[-1]): put('mic-nivel%d'%n,one(diff),u['l'][...,n])
sys.argv=['x','2','1.25']
import mouse_m as M, mic_m as K
for n,p in (('ponto-esquerdo',(-1.45,3.4,2.75)),('ponto-direito',(1.45,3.4,2.75)),('ponto-roda',(0,M.WY,M.WZ+M.WR)),('ponto-avancar',(-3.0,2.62,2.44)),('ponto-voltar',(-3.0,.58,2.44))): x,y=M.cam.put(p); lines.append('%s %.5f %.5f'%(n,x/M.W,y/M.H))
c=K.cam; lines+=['olho %.5f %.5f %.5f %.6f'%(*c.eye,c.k)]+['%s %.6f %.6f %.6f'%(n,*v) for n,v in (('frente',c.f),('direita',c.r),('cima',c.u))]
open(to+'/lugares.txt','w',newline='\n').write('\n'.join(lines)+'\n')
# a look at everything together
def over(bg,name,col=None,al=1):
    import zlib
    pass
