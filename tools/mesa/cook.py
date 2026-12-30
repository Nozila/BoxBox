# python cook.py <smoothing> <size> <mouse|mic> <up|down0..4|w1|w2> [processes]: one picture of a thing, into out/.
import sys,os,time
from multiprocessing import Pool
def job(a):
    what,phase,y0,y1=a; import importlib; M=importlib.import_module(what+'_m'); M.down_=int(phase[4:]) if phase.startswith('down') else -1
    if phase[0]=='w': import math; M.phase=2*math.pi*int(phase[1])/3
    return M.rows(y0,y1)
if __name__=='__main__':
    from trace import *
    what,phase=sys.argv[3],sys.argv[4]; many=int(sys.argv[5]) if len(sys.argv)>5 else 8; import importlib; M=importlib.import_module(what+'_m'); os.makedirs('out',exist_ok=True); began=time.time()
    if os.name=='nt':
        import ctypes; ctypes.windll.kernel32.SetPriorityClass(ctypes.c_void_p(-1),0x4000)
    b=8*M.SS; l=[(what,phase,y,min(M.H,y+b)) for y in range(0,M.H,b)]
    with Pool(many) as pool: got=pool.map(job,l,1)
    o,g,s,i=[np.concatenate([x[n] for x in got],0) for n in range(4)]; a=o.copy(); a[...,:3]*=a[...,3:]; a=down(a,M.SS); a[...,:3]/=np.maximum(a[...,3:],1e-4)
    np.savez('out/%s-%s.npz'%(what,phase),a=a.astype(F),g=down(g[...,None],M.SS)[...,0].astype(F),s=down(s,M.SS).astype(F),i=np.stack([down((i==n).astype(F)[...,None],M.SS)[...,0] for n in range(1,6)],-1)); print(what,phase,a.shape,round(time.time()-began),'s')
