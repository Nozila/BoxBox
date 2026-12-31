# A microphone of the desk: a head of perforated steel over a solid body, held by a fork, with one big knob and its ring of light. Centimetres; it looks at -y.
from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(560*Q)*SS,int(760*Q)*SS
cam=Cam([-13,-40,19.5],[0,-.1,6.25],21.8,W,H)
down_=-1; only=None; phase=0.0; N=10
R=2.35; Z0,ZM,Z1=3.15,7.25,13.3; KZ=5.15; DOME=1.75; PIT=.235; LED=11
def arc(r,z): # how far along the skin of the head, from where it meets the body
    t=Z1-DOME; f=np.arctan2(np.maximum(z-t,0),np.maximum(r-(R-DOME),1e-4)); return np.where(z<t,z-ZM,(t-ZM)+f*DOME+np.where(f>1.5,np.maximum(R-DOME-r,0),0))
ROWS=int((Z1-DOME-ZM)/PIT)
def skin(p,g=0):
    r=np.sqrt(p[:,0]**2+p[:,1]**2); z=p[:,2]; t=Z1-DOME; return np.where(z>t,np.sqrt(np.maximum(r-(R-DOME),0)**2+(z-t)**2)-DOME,r-R)-g
def holes(p): # how near the middle of a hole, and in which row
    r=np.sqrt(p[:,0]**2+p[:,1]**2); s=arc(r,p[:,2]); i=np.floor((s-.16)/PIT); c=(i+.5)*PIT+.16; t=Z1-DOME; f=np.maximum((c-(t-ZM))/DOME,0); rr=np.where(f>0,R-DOME+DOME*np.cos(np.minimum(f,1.5)),R); n=np.maximum(np.round(2*np.pi*rr/PIT/1.06),6); th=np.arctan2(p[:,1],p[:,0])/(2*np.pi)*n+.5*(i%2); u=(th-np.round(th))*2*np.pi*rr/n; ok=(s>.16)&(f<1.42); return np.where(ok,np.sqrt(u*u+(s-c)**2),9.),i,s
def head(p):
    f=np.maximum(skin(p),ZM+.03-p[:,2]); d,i,s=holes(p); return np.maximum(f,0)+np.where(f<.05,.075*sm(.092,.060,d),0)+np.minimum(f,0)
def body(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); f=smax(smax(r-R,Z0-z,.75),z-ZM+.05,.10); band=np.abs(z-6.55); f=f+.035*np.exp(-(band/.035)**2)
    d=np.sqrt(x*x+(z-KZ)**2); return np.where(y<0,f+.10*sm(1.34,1.28,d),f)
def ring(p): x,y,z=p[:,0],p[:,1]+np.sqrt(np.maximum(R*R-p[:,0]**2,0)),p[:,2]; d=np.sqrt(x*x+(z-KZ)**2); return np.maximum(smax(np.abs(d-1.12)-.085,np.abs(y+.02)-.05,.04),p[:,1])
def knob(p):
    push=.13 if down_==0 else 0; x,y,z=p[:,0],p[:,1]-push,p[:,2]; d=np.sqrt(x*x+(z-KZ)**2); th=np.arctan2(z-KZ,x); face=-(R+.46)-y; edge=d-.90+.014*np.cos(44*th)*sm(-2.75,-2.70,y); return np.maximum(np.maximum(smax(edge,face+.05*sm(.62,.60,d),.03),(edge+face+.13)*.707),y+1.6)
def fork(p):
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; RF=3.02; c=5.2; q=np.where(z>c,np.abs(x-RF),np.abs(np.sqrt(x*x+(z-c)**2)-RF)); f=smax(smax(q-.13,np.abs(y)-.52,.10),z-7.35-.0,.35)
    pr=np.sqrt((z-6.75)**2+y*y); th=np.arctan2(z-6.75,y); pin=smax(pr-.62+.018*np.cos(30*th)*(x>3.2),np.maximum(x-3.62,3.12-x),.12); axis=np.maximum(pr-.28,np.maximum(x-3.3,2.1-x)); return np.minimum(np.minimum(f,pin),axis)
def base(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); stem=smax(r-.46,np.maximum(z-2.35,.3-z),.06); neck=smax(r-.72,np.maximum(z-1.02,.4-z),.10); disc=smax(smax(r-3.35,z-.72-.06*np.maximum(2.2-r,0),.10),(r-3.35+z-.72+.24)*.707,.05); disc=smax(disc,.13-z,.05); foot=np.maximum(r-3.15,np.abs(z-.07)-.07); return np.minimum(np.minimum(stem,neck),np.minimum(disc,foot))
def parts(p): return np.stack([head(p),body(p),ring(p),knob(p),fork(p),base(p)])
def all_(p): return parts(p).min(0)*.85
HEAD,BODY,RING,KNOB,FORK,BASE=range(6)
def rows(y0,y1):
    x0,x1=only or (0,W); yy,xx=np.mgrid[y0:y1,x0:x1].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); m=len(d); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,35,60,200); out=np.zeros((m,4),F); glow=np.zeros(m,F); lev=np.zeros((m,N),F); ids=np.zeros(m,np.uint8)
    k=np.where(hit)[0]
    if len(k):
        p=o[k]+d[k]*t[k][:,None]; w=parts(p).argmin(0); n=grad(all_,p,.006); x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); dk=np.sqrt(x*x+(z-KZ)**2); front=y<0; ao=hollow(all_,p,n); sun=.14+.86*sunny(all_,p,n); hd,hi,hs=holes(p); deep=(w==HEAD)*sm(.100,.066,hd)
        ids[k]=np.array([0,0,1,1,0,0],np.uint8)[w]
        alb=np.array([.030,.022,.10,.020,.040,.020],F)[w]; rough=np.array([.30,.30,.3,.16,.24,.26],F)[w]; spec=np.array([1.1,1.5,.6,1.2,1.5,1.3],F)[w]; metal=np.array([.40,0,0,.45,.50,0],F)[w]; alb=np.where(deep>.5,.004,alb); spec=spec*(1-deep*.93); metal=metal*(1-deep)
        cap=(w==HEAD)&(r<.88)&(z>Z1-.2); alb=np.where(cap,.012,alb); metal=np.where(cap,0,metal); rough=np.where(cap,.5,rough); spec=np.where(cap,.5,spec)
        c=shade(n,d[k],alb,rough,spec,metal,ao,sun); out[k,:3]=tone(c[:,None]*np.array([.965,.985,1.05],F)); out[k,3]=1
        th=np.arctan2(x,z-KZ); mark=(np.abs(x)<.045)*(np.abs(z-KZ-.52)<.20)*(w==KNOB)*(y<-R-.3)
        lit=(w==RING)*1.0; wash=front*np.exp(-np.maximum(np.abs(dk-1.12)-.08,0)/.17)*.50*((w==BODY)*1.+(w==KNOB)*(y>-R-.42)*1.3); foot=(w==BASE)*(z<.14)*(r>3)*.9; up=(w==BASE)*np.exp(-np.maximum(z-.1,0)/.14)*.4*(r>3.2); glow[k]=np.clip(np.maximum.reduce([lit,wash,foot,up,mark*.8]),0,1)
        # the voice shines from inside the head, row by row
        part=hs/(ROWS*PIT+2.0)*N; mid=np.clip(np.floor(part),0,N-1); inn=(w==HEAD)*np.where(deep>.02,deep*(.55+.45*np.clip(-(n*d[k]).sum(-1),0,1)),.13)*(.30+.70*np.clip(-(x*d[k,0]+y*d[k,1])/np.maximum(r,.1),0,1)**.8)
        for i in range(N): lev[k,i]=np.clip(inn*(mid==i),0,1)
    m_=np.where(~hit)[0]
    if len(m_):
        ok=d[m_,2]<-1e-3; tz=-o[m_,2]/np.where(ok,d[m_,2],-1e-3); q=o[m_]+d[m_]*tz[:,None]; up=np.broadcast_to(np.array([0,0,1],F),q.shape); b=np.where(ok&(np.abs(q[:,0])<9)&(np.abs(q[:,1])<13))[0]; sh=np.zeros(len(q),F)
        if len(b): ao=hollow(all_,q[b],up[b],(.25,.6,1.2,2.2)); s=sunny(all_,q[b],up[b],far=9,k=3.0); s2=sunny(all_,q[b],up[b],to=norm(np.array([.35,-.35,.87],F)),k=2.2); sh[b]=1-(.35+.32*s+.33*s2)*(.25+.75*ao)
        far=np.maximum(np.sqrt(q[:,0]**2+q[:,1]**2)-3.2,0); out[m_,3]=np.where(ok,np.clip(sh*.92,0,.92),0); glow[m_]=np.where(ok,(.60*np.exp(-(far/.9)**1.1)+.18*np.exp(-(far/2.6)**1.5))*(.22+.78*sm(.5,-3.0,q[:,1]+.3*q[:,0])),0)
    s=(y1-y0,x1-x0); return out.reshape(*s,4),glow.reshape(s),lev.reshape(*s,N),ids.reshape(s)
def spots():
    c=cam; return ['olho %.5f %.5f %.5f %.6f'%(*c.eye,c.k)]+['%s %.6f %.6f %.6f'%(n,*v) for n,v in (('frente',c.f),('direita',c.r),('cima',c.u))]
