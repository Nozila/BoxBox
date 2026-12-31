# Draws the mouse and the microphone of the page of the desk as solid things: shape by formula, light of a studio, and each light of the thing in a layer of its own.
import numpy as np, zlib, struct, sys
F=np.float32
STRIP=0.0
def png(path,a):
    a=np.clip(a*255+.5,0,255).astype(np.uint8); h,w,c=a.shape; raw=np.zeros((h,w*c+1),np.uint8); raw[:,1:]=a.reshape(h,-1); f=raw.copy()
    # filter: up
    f[1:,1:]=raw[1:,1:]-raw[:-1,1:]; f[1:,0]=2
    def ch(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    open(path,'wb').write(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR',struct.pack('>IIBBBBB',w,h,8,{1:0,3:2,4:6}[c],0,0,0))+ch(b'IDAT',zlib.compress(f.tobytes(),9))+ch(b'IEND',b''))
def norm(v): return v/np.maximum(np.sqrt((v*v).sum(-1,keepdims=True)),1e-6)
def sm(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
class Cam:
    def __init__(s,eye,at,fov,w,h):
        s.eye=np.array(eye,F); f=norm(np.array(at,F)-s.eye); r=norm(np.cross(f,[0,0,1]).astype(F)); u=np.cross(r,f); s.f,s.r,s.u=f,r,u.astype(F); s.k=np.tan(np.radians(fov)/2); s.w,s.h=w,h
    def rays(s,x,y): # pixel centres
        a=(x-s.w/2)/(s.h/2)*s.k; b=-(y-s.h/2)/(s.h/2)*s.k; return norm(s.f+a[...,None]*s.r+b[...,None]*s.u).astype(F)
    def put(s,p): v=np.array(p,F)-s.eye; z=v@s.f; return (v@s.r)/z/s.k*(s.h/2)+s.w/2, -(v@s.u)/z/s.k*(s.h/2)+s.h/2
def env(r): # what the studio shows in each direction
    x,y,z=r[...,0],r[...,1],r[...,2]; sky=.10+.16*np.clip(z,0,1)
    def box(d,sx,s): # soft box around a direction
        d=norm(np.array(d,F)); c=(r*d).sum(-1); return np.exp(-(1-np.clip(c,-1,1))/sx)*s
    return sky+box([-.55,.5,.75],.05,2.3)+box([.8,.35,.5],.03,1.1)+box([.1,-.75,.65],.05,.45)+STRIP*(np.exp(-((np.arctan2(x,-y)+.62)/.13)**2)*.85+np.exp(-((np.arctan2(x,-y)-1.05)/.10)**2)*.5)*sm(.95,.55,np.abs(z))
def shade(p,n,v,alb,rough,ao):
    key=norm(np.array([-.45,.35,.9],F)); fill=norm(np.array([.8,-.2,.5],F)); d=np.clip((n*key).sum(-1),0,1)*1.5+np.clip((n*fill).sum(-1),0,1)*.4+.32*(n[...,2]*.5+.5)
    r=v-2*(v*n).sum(-1,keepdims=True)*n; fr=.045+.5*np.clip(1+(v*n).sum(-1),0,1)**4.2; e=env(r); return (alb*d+e*fr*rough)*ao
def march(fn,o,d,t0,t1,n):
    m=o.shape[0]; t=np.full(m,t0,F); hit=np.zeros(m,bool); dt=(t1-t0)/n; lo=np.zeros(m,F); live=np.arange(m); prev=t0
    for i in range(n):
        ti=t0+(i+1)*dt; f=fn(o[live]+d[live]*ti); h=f<0; k=live[h]; hit[k]=True; lo[k]=ti-dt; live=live[~h]
        if len(live)==0: break
    k=np.where(hit)[0]; a=lo[k]; b=a+dt
    for i in range(14): c=(a+b)/2; f=fn(o[k]+d[k]*c[:,None])<0; b=np.where(f,c,b); a=np.where(f,a,c)
    t[k]=b; return hit,t
def grad(fn,p,e=.012):
    g=np.zeros_like(p)
    for i in range(3): q=np.zeros(3,F); q[i]=e; g[:,i]=fn(p+q)-fn(p-q)
    return norm(g)
def down(a,s): h,w=a.shape[:2]; return a.reshape(h//s,s,w//s,s,-1).mean((1,3))
def blur(a,r):
    k=np.exp(-.5*(np.arange(-3*r,3*r+1)/r)**2); k/=k.sum()
    for ax in (0,1): a=np.apply_along_axis(lambda v:np.convolve(np.pad(v,3*r,'edge'),k,'valid'),ax,a)
    return a

def crop(a,al,pad=2):
    ys,xs=np.where(al>.004); y0,y1,x0,x1=max(0,ys.min()-pad),min(a.shape[0],ys.max()+pad+1),max(0,xs.min()-pad),min(a.shape[1],xs.max()+pad+1); return a[y0:y1,x0:x1],(int(x0),int(y0),int(x1-x0),int(y1-y0))
def rgba(rgb,al): o=np.concatenate([rgb,al[...,None]],2); o[al<.004]=0; return o
