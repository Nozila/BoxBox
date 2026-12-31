import sys,json,os; what,phase=sys.argv[3],sys.argv[4]; out='out/'
os.makedirs(out,exist_ok=True)
import trace as T
from trace import *
if what=='mouse':
    import mouse_m as M
    if phase=='down': M.down_=1.0
    if phase.startswith('w'): M.phase=2*np.pi*int(phase[1])/3
    o,g,i=M.render(); a,g=M.layers(o,g); np.savez(out+'m-'+phase+'.npz',a=a,g=g,i=np.stack([down((i==n).astype(F)[...,None],M.SS)[...,0] for n in range(6)],-1))
    if phase=='up': print('pts',{n:[round(float(v)/M.SS/M.W*M.SS,4) for v in M.cam.put(p)] for n,p in (('left',(-1.45,3.4,2.75)),('right',(1.45,3.4,2.75)),('wheel',(0,M.WY,M.WZ+M.WR)),('fwd',(-3.0,2.62,2.44)),('back',(-3.0,.58,2.44)))})
else:
    T.STRIP=1.0; import mic_m as K
    if phase=='down': K.down_=1.0
    o,g,l=K.render(); a=o.copy(); a[...,:3]*=a[...,3:]; a=down(a,K.SS); a[...,:3]/=np.maximum(a[...,3:],1e-4); g=down(g[...,None],K.SS); lv=np.stack([down(np.where(l[...,1:]==n+1,l[...,:1],0),K.SS)[...,0] for n in range(K.N)],-1); np.savez(out+'k-'+phase+'.npz',a=a,g=g,l=lv)
    if phase=='up': print('knob',[float(v)/K.SS for v in K.cam.put((0,-K.R-.1,K.KZ))],K.W/K.SS,K.H/K.SS,'cam',K.cam.eye,K.cam.f,K.cam.r,K.cam.u,K.cam.k)
