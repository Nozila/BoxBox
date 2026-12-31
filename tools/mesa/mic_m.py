# A microphone of the desk: a wide head of woven wire over a band of dark metal, a matte body that closes at the foot, one big knob with its ring and its dots of level, two arms with a knob on each side and a heavy round base. Centimetres; it looks at -y.
from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(560*Q)*SS,int(760*Q)*SS
cam=Cam([-22,-63,32.5],[0,-.1,11.1],21.6,W,H); PAGE=.79 # what the page draws on the desk is in measures of its own
BOXES+=[((-.88,-.28,-.12),(0,0,1),1.3,.17,3.1),((.80,.52,-.12),(0,0,1),1.3,.11,4.6),((-.55,-.80,-.10),(0,0,1),1.3,.06,.8)] # two tall lights, one on each side: they draw the roundness of the body
down_=-1; only=None; phase=0.0; N=10
R=3.55; Z0,ZS,ZB,ZM,HT=4.7,7.1,16.75,17.75,5.3; RG=3.38; KZ=10.9; PIT=.262; WIRE=.062
_f=np.linspace(0,np.pi/2,900); _c,_s=np.cos(_f),np.sin(_f); _q=((_c/RG)**2.6+(_s/HT)**2.6)**(-1/2.6); _r,_z=_q*_c,_q*_s; _a=np.concatenate([[0],np.cumsum(np.hypot(np.diff(_r),np.diff(_z)))]) # the outline of the head: radius, height and way along it, by angle
def weave(p): # how high the wires are over the skin
    r=np.sqrt(p[:,0]**2+p[:,1]**2); f=np.arctan2(np.maximum(p[:,2]-ZM,0),np.maximum(r,1e-4)); s=np.interp(f,_f,_a).astype(F); rr=np.interp(f,_f,_r).astype(F); n=2*np.round(np.pi*RG/PIT); n=np.where(rr<RG*.27,n/4,np.where(rr<RG*.54,n/2,n)); n=2*np.round(n/2); th=np.arctan2(p[:,0],-p[:,1])/(2*np.pi)*n
    i,j=np.round(th),np.round(s/PIT); du,dv=(th-i)*2*np.pi*rr/n,s-j*PIT; w=WIRE; up=.040*np.cos(np.pi*(s/PIT+i)); lie=-.040*np.cos(np.pi*(th+j)); a=np.sqrt(np.maximum(w*w-du*du,0))+up; b=np.sqrt(np.maximum(w*w-dv*dv,0))+lie
    return np.maximum(np.where(np.abs(du)<w,a,-.16),np.where(np.abs(dv)<w,b,-.16)),s
def skin(p):
    r=np.sqrt(p[:,0]**2+p[:,1]**2); z=np.maximum(p[:,2]-ZM,0); q=np.maximum((r/RG)**2.6+(z/HT)**2.6,1e-5)**F(1/2.6); return (q-1)*np.where(q>.2,3.3,3.3)
def head(p):
    f=np.maximum(skin(p),ZM-.3-p[:,2]); near=np.abs(f)<.4; o=f-.10
    if near.any(): h,s=weave(p[near]); o[near]=f[near]-h
    return o
def side(z): return R*(1-.030*sm(ZS+3,ZS,z)-.165*np.clip((ZS+.2-z)/(ZS-Z0),0,1.2)**1.7) # the body, narrower to the foot
def body(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); f=smax(smax((r-side(z))*.96,Z0-z,.7),z-ZB,.05); f=f+.045*np.exp(-((z-ZS)/.040)**2); d=np.sqrt(x*x+(z-KZ)**2); return np.where(y<0,f+.045*np.exp(-((d-1.98)/.045)**2)+.035*sm(1.96,1.88,d),f)
def band(p): r=np.sqrt(p[:,0]**2+p[:,1]**2); z=p[:,2]; return smax(smax(r-R-.055,np.abs(z-(ZB+ZM)/2)-(ZM-ZB)/2,.14),RG-.35-r,.03)
def knob(p):
    push=.16 if down_==0 else 0; x,y,z=p[:,0],p[:,1]-push,p[:,2]; d=np.sqrt(x*x+(z-KZ)**2); face=-(R+.74)-y; edge=d-1.13+.03*(y+R); dish=.05*sm(.88,.80,d); return np.maximum(smax(edge,face+dish,.16),y+R-.5)
def arms(p):
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; at=line_([-1,1,3,4.8,6.6,8.2,10,14],[3.10,3.12,3.30,3.62,3.96,4.06,4.06,4.06])(z); wide=line_([-1,1,3,5,7.4,9,14],[.86,.82,.72,.70,.98,1.08,1.08])(z)
    top=np.where(z>KZ,np.sqrt(y*y+(z-KZ)**2)-1.08,np.abs(y)-wide); f=smax(np.abs(x-at)*.93-.20,top*.95,.14); f=np.maximum(f,.9-z)
    return np.minimum(f,np.maximum(np.sqrt(y*y+(z-KZ)**2)-.55,np.maximum(x-4.4,3.0-x)))
def pins(p): # the screws of the sides, with flats for the fingers
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]-KZ; th=np.arctan2(z,y)+.2; k=np.pi/5; t=th-np.round(th/k)*k; r=np.sqrt(y*y+z*z)*np.cos(t); return smax(smax(r-1.02,x-5.62,.22),4.36-x,.12)
def base(p): r=np.sqrt(p[:,0]**2+p[:,1]**2); z=p[:,2]; return smax(smax(r-4.42,z-1.17+.05*sm(4.40,4.25,r),.05),.2-z,.03)
def rim(p): r=np.sqrt(p[:,0]**2+p[:,1]**2); z=p[:,2]; return smax(smax(smax(r-5.35,(r-4.52+(z-1.27)*.80)*.78,.10),z-1.25,.05),np.maximum(.22-z,4.38-r),.03)
def foot(p): r=np.sqrt(p[:,0]**2+p[:,1]**2); return np.maximum(r-5.16,np.abs(p[:,2]-.13)-.13)
def parts(p): return np.stack([head(p),band(p),body(p),knob(p),arms(p),pins(p),base(p),rim(p),foot(p)])
def all_(p): return parts(p).min(0)*.85
HEAD,BAND,BODY,KNOB,ARMS,PINS,BASE,RIM,FOOT=range(9)
DOTS=[np.radians(-128+256*i/(N-1)) for i in range(N)]
def rows(y0,y1):
    x0,x1=only or (0,W); yy,xx=np.mgrid[y0:y1,x0:x1].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); m=len(d); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,55,95,220,.7); out=np.zeros((m,4),F); glow=np.zeros(m,F); lev=np.zeros((m,N),F); ids=np.zeros(m,np.uint8)
    k=np.where(hit)[0]
    if len(k):
        p=o[k]+d[k]*t[k][:,None]; w=parts(p).argmin(0); n=grad(all_,p,.006); x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); dk=np.sqrt(x*x+(z-KZ)**2); front=y<0; ao=hollow(all_,p,n); sun=.12+.88*sunny(all_,p,n); seen=mirrored(all_,p,n,d[k]); hh,hs=weave(p); deep=(w==HEAD)*sm(-.05,-.12,hh); ids[k]=np.array([0,0,0,1,0,0,0,0,0],np.uint8)[w]
        alb=np.array([.050,.03,.024,.017,.024,.025,.014,.03,.006],F)[w]; rough=np.array([.26,.14,.50,.34,.42,.36,.46,.20,.7],F)[w]; spec=np.array([1.2,1.0,1.25,1.3,1.2,1.3,1.1,1.0,.4],F)[w]; metal=np.array([.46,.42,0,0,0,0,0,.40,0],F)[w]
        alb=np.where(deep>.5,.003,alb); spec=spec*(1-deep*.95); metal=metal*(1-deep); ao=np.where(w==HEAD,np.maximum(ao,.45),ao); sun=np.where(w==HEAD,np.maximum(sun,.45),sun); seen=np.where(w==HEAD,.75,seen)
        c=shade(n,d[k],alb,rough,spec,metal,ao,sun,seen,.5)*1.12; out[k,:3]=tone(c[:,None]*np.array([.985,.99,1.02],F)); out[k,3]=1
        # the light: a thin ring on the edge of the knob; around it, one dot for each step of the voice
        face=(w==KNOB)&(n[:,1]<-.15); g=np.abs(dk-.955); lit=face*sm(.075,.045,g); wash=(face*.26*np.exp(-g/.09)+((w==BODY)&front)*.20*np.exp(-np.maximum(dk-1.12,0)/.28)); glow[k]=np.clip(np.maximum(lit,wash),0,1); dim=lit*.8
        for i,a in enumerate(DOTS): q=np.sqrt((x-1.57*np.sin(a))**2+(z-KZ-1.57*np.cos(a))**2)-.098; on=((w==BODY)&front)*1.; lev[k,i]=np.clip(on*(sm(.018,-.018,q)+.34*np.exp(-np.maximum(q,0)/.07)),0,1); dim=np.maximum(dim,on*sm(.018,-.018,q))
        dim=dim[:,None]; out[k,:3]=out[k,:3]*(1-dim*.6)+dim*.6*np.array([.27,.275,.29],F)
    m_=np.where(~hit)[0]
    if len(m_):
        ok=d[m_,2]<-1e-3; tz=-o[m_,2]/np.where(ok,d[m_,2],-1e-3); q=o[m_]+d[m_]*tz[:,None]; up=np.broadcast_to(np.array([0,0,1],F),q.shape); b=np.where(ok&(np.abs(q[:,0])<14)&(np.abs(q[:,1])<20))[0]; sh=np.zeros(len(q),F)
        if len(b): ao=hollow(all_,q[b],up[b],(.4,1.,2.,3.6)); s=sunny(all_,q[b],up[b],far=9,k=3.0); s2=sunny(all_,q[b],up[b],to=norm(np.array([.35,-.35,.87],F)),k=2.2); sh[b]=1-(.35+.32*s+.33*s2)*(.25+.75*ao)
        out[m_,3]=np.where(ok,np.clip(sh*.85,0,.85),0)
    s=(y1-y0,x1-x0); return out.reshape(*s,4),glow.reshape(s),lev.reshape(*s,N),ids.reshape(s)
def spots():
    c=cam; return ['olho %.5f %.5f %.5f %.6f'%(*(c.eye*PAGE),c.k)]+['%s %.6f %.6f %.6f'%(n,*v) for n,v in (('frente',c.f),('direita',c.r),('cima',c.u))]
