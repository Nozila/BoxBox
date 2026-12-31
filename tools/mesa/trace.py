# Draws the mouse and the microphone of the page of the desk as solid things: shape by formula, light of a studio, and each light of the thing in a layer of its own.
import numpy as np, zlib, struct, sys
F=np.float32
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
def smax(a,b,k): h=np.maximum(k-np.abs(a-b),0)/k; return np.maximum(a,b)+h*h*k*F(.25)
def smin(a,b,k): return -smax(-a,-b,k)
def line_(ys,vs): # a smooth curve through points, as a table
    ys,vs=np.array(ys,float),np.array(vs,float); n=len(ys); h=np.diff(ys); A=np.eye(n); r=np.zeros(n)
    for i in range(1,n-1): A[i,i-1:i+2]=h[i-1],2*(h[i-1]+h[i]),h[i]; r[i]=6*((vs[i+1]-vs[i])/h[i]-(vs[i]-vs[i-1])/h[i-1])
    m=np.linalg.solve(A,r); t=np.linspace(ys[0],ys[-1],1200); i=np.clip(np.searchsorted(ys,t)-1,0,n-2); u,w=t-ys[i],ys[i+1]-t; hh=h[i]
    f=(m[i]*w**3+m[i+1]*u**3)/6/hh+(vs[i]/hh-m[i]*hh/6)*w+(vs[i+1]/hh-m[i+1]*hh/6)*u; return lambda y:np.interp(y,t,f).astype(F)
# The studio: rectangles of light, each with where it is, which way it is wide, half its size and how strong. A rough thing sees them with soft edges.
BOXES=[((-.30,.42,.86),(.80,.60,0),.75,.16,5.0),((.05,.62,.78),(.80,.60,0),.75,.05,3.5),((-.93,-.12,.34),(.12,-1,0),1.0,.075,2.6),((.80,.55,.22),(.55,-.80,0),1.1,.16,4.5),((-.25,-.90,.36),(1,-.28,0),.8,.06,1.6),((-.86,.48,.14),(.48,.86,0),.7,.07,3.2)]
def env(r,rough):
    z=r[...,2]; out=.035+.13*sm(-.2,1,z)-.03*sm(.1,-.4,z)
    for at,wide,hw,hh,s in BOXES:
        c=norm(np.array(at,F)); w=np.array(wide,F); w=norm(w-c*(w@c)); u=np.cross(c,w).astype(F); q=(r*c).sum(-1); k=1/np.maximum(q,.05); a=np.abs((r*w).sum(-1)*k); b=np.abs((r*u).sum(-1)*k); e=rough*.75+.012; out=out+s*(q>0)*sm(hw+e,hw-e,a)*sm(hh+e,hh-e,b)*(hh/(hh+rough*.32))
    return out
KEY,FILL=norm(np.array([-.42,.30,.86],F)),norm(np.array([.55,-.70,.45],F)); KICK=norm(np.array([-.50,-.82,.12],F)) # kick: a low light from behind, that parts a dark thing from a dark page
def shade(n,v,alb,rough,spec,metal,ao,sun,seen=None,kick=0): # seen: how much of the studio reaches the skin where it mirrors; without it, guessed from the light
    d=np.clip((n*KEY).sum(-1),0,1)*1.55*sun+np.clip((n*FILL).sum(-1),0,1)*.30+.34*(n[...,2]*.5+.5)+kick*np.clip((n*KICK).sum(-1),0,1); c=np.clip(-(v*n).sum(-1),0,1); r=v+2*c[...,None]*n; fr=np.where(metal>0,metal+(1-metal)*(1-c)**5,F(.055)+.945*(1-c)**5*(1-rough)**1.5*.75); return alb*d*ao+env(r,rough)*fr*spec*((.35+.65*ao)*(.45+.55*sun) if seen is None else seen*(.3+.7*ao))
def march(fn,o,d,t0,t1,n,k=.75):
    """Goes as far as the shape says it can; what is thin is not stepped over."""
    m=o.shape[0]; t=np.full(m,t0,F); hit=np.zeros(m,bool); live=np.arange(m)
    for i in range(n):
        f=fn(o[live]+d[live]*t[live][:,None]); h=f<.0025; hit[live[h]]=True; t[live]+=np.where(h,0,np.clip(f*k,.004,3)); go=~h&(t[live]<t1); live=live[go]
        if len(live)==0: break
    return hit,t
def grad(fn,p,e=.008):
    g=np.zeros_like(p)
    for i in range(3): q=np.zeros(3,F); q[i]=e; g[:,i]=fn(p+q)-fn(p-q)
    return norm(g)
def hollow(fn,p,n,far=(.07,.18,.42,.9)): # how closed in a place is
    o=np.ones(len(p),F)
    for f,w in zip(far,(.9,.7,.5,.35)): o*=1-w*np.clip(1-fn(p+n*f)/f,0,1)
    return np.clip(o,.04,1)
def sunny(fn,p,n,to=KEY,far=9,steps=26,k=9): # soft shadow
    t=np.full(len(p),.05,F); s=np.ones(len(p),F); q=p+n*.03
    for i in range(steps): f=fn(q+to*t[:,None]); s=np.minimum(s,np.clip(k*f/t,0,1)); t+=np.clip(f,.05,.7)
    return s*s*(3-2*s)
def mirrored(fn,p,n,v): # how open the way is where the skin mirrors
    return .12+.88*sunny(fn,p,n,to=v-2*(v*n).sum(-1,keepdims=True)*n,steps=20,k=5)
def poly(x,y,pts): # how far from a flat outline; less than zero is inside
    P=np.array(pts,F); d=np.full(x.shape,1e9,F); s=np.ones(x.shape,F); j=len(P)-1
    for i in range(len(P)):
        ex,ey=P[j]-P[i]; wx,wy=x-P[i][0],y-P[i][1]; t=np.clip((wx*ex+wy*ey)/(ex*ex+ey*ey),0,1); d=np.minimum(d,(wx-ex*t)**2+(wy-ey*t)**2)
        a,b,c=y>=P[i][1],y<P[j][1],ex*wy>ey*wx; s=np.where((a&b&c)|(~a&~b&~c),-s,s); j=i
    return s*np.sqrt(d)
def tone(c): return np.clip(c,0,None)**F(1/2.05)
def down(a,s): h,w=a.shape[:2]; return a.reshape(h//s,s,w//s,s,-1).mean((1,3))
def blur(a,r):
    k=np.exp(-.5*(np.arange(-3*r,3*r+1)/r)**2); k/=k.sum()
    for ax in (0,1): a=np.apply_along_axis(lambda v:np.convolve(np.pad(v,3*r,'edge'),k,'valid'),ax,a)
    return a

def crop(a,al,pad=2):
    ys,xs=np.where(al>.004); y0,y1,x0,x1=max(0,ys.min()-pad),min(a.shape[0],ys.max()+pad+1),max(0,xs.min()-pad),min(a.shape[1],xs.max()+pad+1); return a[y0:y1,x0:x1],(int(x0),int(y0),int(x1-x0),int(y1-y0))
def rgba(rgb,al): o=np.concatenate([rgb,al[...,None]],2); o[al<.004]=0; return o
