# A camera of the house: a round head that turns over a foot, with a face of dark glass and the lens in it. It looks at -y, a little to the left.
from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(560*Q)*SS,int(560*Q)*SS
cam=Cam([-9,-33,13.5],[0,-.1,3.95],17.2,W,H)
down_=-1; only=None; phase=0.0
C=np.array([0,0,5.35],F); R=2.75; A,B=np.radians(-16),np.radians(6)
def turn(p): # in the measures of the head: y goes out of its face
    q=p-C; x,y,z=q[:,0],q[:,1],q[:,2]; x,y=x*np.cos(A)+y*np.sin(A),-x*np.sin(A)+y*np.cos(A); y,z=y*np.cos(B)-z*np.sin(B),y*np.sin(B)+z*np.cos(B); return x.astype(F),-y.astype(F),z.astype(F)
def head(p):
    x,y,z=turn(p); r=np.sqrt(x*x+y*y+z*z); f=r-R; d=np.sqrt(x*x+z*z); f=smax(f,y-1.95,.10); f=f+.035*np.exp(-(np.abs(d-1.99)/.03)**2)*(y>1.5); return f+.03*np.exp(-(np.abs(y+.55)/.03)**2)
def glass(p): x,y,z=turn(p); d=np.sqrt(x*x+z*z); return smax(smax(d-1.80,y-1.985-.05*(1-(d/1.8)**2),.04),-(y-1.2),.05)
def lens(p):
    x,y,z=turn(p); d=np.sqrt(x*x+(z-.12)**2); rim=smax(smax(d-.98,y-2.20,.05),-smax(d-.80,-(y-1.98),.03),.03); eye=np.sqrt(d*d+(y-1.42)**2)-.84; return np.maximum(np.minimum(rim,smax(eye,d-.80,.02)),1.3-y)
def foot(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); a=smax(smax(r-2.25+.10*z,z-1.62,.28),.10-z,.08); a=a+.03*np.exp(-(np.abs(z-.62)/.03)**2); neck=smax(r-1.55,np.maximum(z-3.3,1.2-z),.1); return np.minimum(a,neck)
def parts(p): return np.stack([head(p),glass(p),lens(p),foot(p)])
def all_(p): return parts(p).min(0)*.85
HEAD,GLASS,LENS,FOOT=range(4)
def rows(y0,y1):
    x0,x1=only or (0,W); yy,xx=np.mgrid[y0:y1,x0:x1].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); m=len(d); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,26,48,190); out=np.zeros((m,4),F); glow=np.zeros(m,F); s1=np.zeros((m,1),F); ids=np.zeros(m,np.uint8)
    k=np.where(hit)[0]
    if len(k):
        p=o[k]+d[k]*t[k][:,None]; w=parts(p).argmin(0); n=grad(all_,p,.006); x,y,z=turn(p); q=np.sqrt(x*x+z*z); e=np.sqrt(x*x+(z-.12)**2); ao=hollow(all_,p,n); sun=.14+.86*sunny(all_,p,n); eye=(w==LENS)&(e<.79); ids[k]=np.where(w==LENS,1,0)
        alb=np.array([.060,.006,.030,.045],F)[w]; rough=np.array([.30,.03,.14,.30],F)[w]; spec=np.array([1.1,1.5,1.2,1.1],F)[w]; metal=np.where((w==LENS)&~eye,.5,0); alb=np.where(eye,.003,alb); rough=np.where(eye,.02,rough); spec=np.where(eye,1.9,spec)
        c=shade(n,d[k],alb,rough,spec,metal,ao,sun)[:,None]*np.array([.965,.985,1.05],F)
        for a,b,col in ((.60,.05,(.10,.05,.22)),(.42,.05,(.03,.10,.20)),(.22,.09,(.06,.05,.16))): c=c+(eye*np.exp(-((e-a)/b)**2)*(.35+.65*sm(-.5,.6,z-x*.6)))[:,None]*np.array(col,F)*.55
        c=c+(eye*np.exp(-(((x+.26)/.10)**2+((z-.42)/.07)**2)))[:,None]*.9
        out[k,:3]=tone(c); out[k,3]=1; ring=(w==GLASS)*np.exp(-(np.abs(q-1.52)/.045)**2); near=(w==GLASS)*np.exp(-np.abs(q-1.52)/.16)*.35+(w==LENS)*~eye*np.exp(-np.abs(e-1.0)/.12)*.18; glow[k]=np.clip(np.maximum(ring,near),0,1)
    m_=np.where(~hit)[0]
    if len(m_):
        ok=d[m_,2]<-1e-3; tz=-o[m_,2]/np.where(ok,d[m_,2],-1e-3); q=o[m_]+d[m_]*tz[:,None]; up=np.broadcast_to(np.array([0,0,1],F),q.shape); b=np.where(ok&(np.abs(q[:,0])<8)&(np.abs(q[:,1])<11))[0]; sh=np.zeros(len(q),F)
        if len(b): ao=hollow(all_,q[b],up[b],(.25,.6,1.2,2.2)); s=sunny(all_,q[b],up[b],far=9,k=3.0); s2=sunny(all_,q[b],up[b],to=norm(np.array([.35,-.35,.87],F)),k=2.2); sh[b]=1-(.35+.32*s+.33*s2)*(.25+.75*ao)
        out[m_,3]=np.where(ok,np.clip(sh*.92,0,.92),0); g=np.maximum(np.sqrt((q[:,0]+1.2)**2+(q[:,1]+4.2)**2)-.4,0); glow[m_]=np.where(ok,.20*np.exp(-(g/2.4)**1.6),0)
    s=(y1-y0,x1-x0); return out.reshape(*s,4),glow.reshape(s),s1.reshape(*s,1),ids.reshape(s)
def spots(): return []
