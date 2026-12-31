# A light mouse for playing: a shell in facets over a dark frame, two plates that click, a wheel of metal and the light that leaves by the gaps. Centimetres; the front is +y and the thumb is at -x.
from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(760*Q)*SS,int(560*Q)*SS
cam=Cam([-24,-19.5,25],[.1,-.1,1.35],17.6,W,H)
down_=-1; only=None; phase=0.0 # which part is pressed, and where the wheel is
wide=line_([-7,-6,-4.6,-2.8,-.8,1.2,3.2,5,6.2,7],[2.35,2.75,3.18,3.36,3.12,2.86,2.88,3.08,3.12,3.05]); tall=line_([-7,-6.2,-5.2,-3.8,-2,0,2,4,6,7],[1.05,1.75,2.62,3.45,3.98,3.92,3.42,2.82,2.22,1.95])
G=.045; SP=.60; WY,WR,WZ=3.55,1.30,2.20
def edge(y): return tall(y)-1.42-.05*sm(-1,5,y) # the line where the shell ends, from the nose to the tail
def seam(a): return -.35-.40*a
def hull(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; a=np.abs(x); w,h=wide(y),tall(y)
    k=1.30+.10*(y+1)*(y<-1)+.05*(y+1)*(y>-1); top=smax(z-h+.030*a*a,(z-h)+.52*(a-k)-.02,.07); top=smax(top,((z-h)+1.25*(a-k-.98)+.44)*.72,.09)
    side=a-w+.40*np.exp(-((z-1.05)/.72)**2)*sm(-6,-3.5,y)+.10*np.maximum(z-1.6,0); tail=(-y-6.45+.085*x*x+(.42*np.maximum(z-.9,0)))*.92; nose=y-6.35+.045*x*x+.20*np.abs(z-1.3)-.10*(a>SP)*1.0
    return np.maximum(smax(smax(top*.86,side,.20),smax(tail,nose,.1),1.1),.22-z)
def press(p,n):
    if down_!=n: return p
    q=p.copy(); y=p[:,1]
    if n<2: q[:,2]+=.24*sm(-.6,6.2,y)
    elif n>2: q[:,0]-=.15
    else: q[:,2]+=.13
    return q
def shell(p,h): y,z,a=p[:,1],p[:,2],np.abs(p[:,0]); return smax(smax(h,(y-seam(a)+G)*.93,.10),(edge(y)+.0-z)*.93,.10)
def plate(p,side):
    q=press(p,0 if side<0 else 1); h=hull(q)-.015; x,y,z=q[:,0]*side,q[:,1],q[:,2]; return smax(smax(smax(h,(seam(np.abs(x))+G-y)*.93,.10),SP+G-x,.10),(edge(y)-z)*.93,.10)
THUMB=((1.42,3.60),(-.98,1.26))
def thumb(p,i,h=None):
    q=press(p,3+i); h=hull(q); y,z=q[:,1],q[:,2]; e=edge(y); u=y+.45*(z-e+.4); lo,hi=THUMB[i]; return np.maximum(smax(smax(h-.115,np.maximum(lo-u,u-hi)*.9,.12),np.maximum(z-e+.13,e-.80-z)*.95,.12),q[:,0]+1.2)
def slot(p,g): x,y=np.abs(p[:,0]),np.abs(p[:,1]-WY); return np.sqrt(np.maximum(x-.30,0)**2+np.maximum(y-1.12,0)**2)-.12-g
def bone(p,h): # the middle: glossy, with the slot of the wheel and a button behind it
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; f=smax(smax(h+.045,x-SP+.01,.08),(-.62-.35*x-y)*.95,.08); f=np.maximum(f,1.0-z); f=smax(f,-slot(p,0),.05); b=np.maximum(x-.30,np.abs(y-1.62)-.30); g=np.abs(smax(x-.30,np.abs(y-1.62)-.30,.12)); return np.where(b<.02,np.minimum(f+.03*np.exp(-(g/.03)**2),f+.03*np.exp(-(g/.03)**2)-.03*(b<-.03)),f+.03*np.exp(-(g/.03)**2))
def frame(p,h): return np.maximum(smax(h+.11,-slot(p,.05),.03),0)+np.minimum(np.maximum(h+.11,-slot(p,.05)),0)
def grip(p,h): # the soft side: ribs that go up and back
    y,z=p[:,1],p[:,2]; e=edge(y); s=(y*.80-z*1.25)/.30; r=np.abs(s-np.round(s)); return smax(smax(h+.012+.045*sm(.30,.46,r),np.maximum(z-e+np.where(p[:,0]<0,.93,.12)*sm(-2.9,-1.2,y)*sm(5.6,4.0,y)+.10,.34-z)*.95,.10),np.maximum(y-5.6,-5.3-y),.1)
def wheel(p):
    q=press(p,2); x,y,z=np.abs(q[:,0]),q[:,1]-WY,q[:,2]-WZ; r=np.sqrt(y*y+z*z); th=np.arctan2(z,y); c=np.cos(18*th+phase); tyre=smax(r-WR-.030*np.clip(c*3,-1,1),x-.17,.08); rim=smax(r-WR+.075,x-.255,.06); return np.minimum(tyre,np.maximum(rim,-(smax(r-WR+.27,.19-x,.02))))
def parts(p): h=hull(p); return np.stack([frame(p,h),shell(p,h),plate(p,-1),plate(p,1),thumb(p,0),thumb(p,1),bone(p,h),grip(p,h),wheel(p)])
def all_(p): return parts(p).min(0)*.9
FRAME,SHELL,LEFT,RIGHT,FWD,BACK,BONE,GRIP,WHEEL=range(9)
STEPS=[.92-.27*i for i in range(5)] # the marks of the sensitivity, on the middle
def rows(y0,y1):
    x0,x1=only or (0,W); yy,xx=np.mgrid[y0:y1,x0:x1].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); m=len(d); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,30,50,170); out=np.zeros((m,4),F); glow=np.zeros(m,F); step=np.zeros((m,5),F); ids=np.zeros(m,np.uint8)
    k=np.where(hit)[0]
    if len(k):
        p=o[k]+d[k]*t[k][:,None]; w=parts(p).argmin(0); n=grad(all_,p); x,y,z=p[:,0],p[:,1],p[:,2]; a=np.abs(x); ao=hollow(all_,p,n); sun=.12+.88*sunny(all_,p,n)
        ID=np.array([0,0,1,2,4,5,0,0,3],np.uint8); ids[k]=ID[w]; r=np.sqrt((y-WY)**2+(z-WZ)**2); tyre=(w==WHEEL)&(a<.165)
        alb=np.array([.010,.017,.019,.019,.030,.030,.008,.011,.03],F)[w]; rough=np.array([.6,.27,.25,.25,.22,.22,.09,.55,.16],F)[w]; spec=np.array([.4,1.15,1.15,1.15,1.7,1.7,1.2,.8,1.2],F)[w]; metal=np.where((w==WHEEL)&~tyre,.55,0); alb=np.where(tyre,.014,alb); rough=np.where(tyre,.45,rough); spec=np.where(tyre,.6,spec)
        c=shade(n,d[k],alb,rough,spec,metal,ao,sun); out[k,:3]=tone(c[:,None]*np.array([.965,.985,1.05],F)); out[k,3]=1
        # the light: born in the gap under the shell, beside the wheel and in the mark of the palm; it washes what is next to it
        e=edge(y); gap=np.abs(z-e+.045); line=(w==FRAME)*sm(.16,.05,gap)*(y<6.1); wash=np.exp(-gap/.13)*.62*np.clip(.35+np.where(z>e,-n[:,2],n[:,2])*.9+.25,0,1)*(w!=WHEEL)*(w!=BONE)*(gap<.9); well=((w==FRAME)|(w==BONE))*(slot(p,0)<.02)*(a<.6)*.62*sm(.9,2.4,z); cheek=(w==WHEEL)*~tyre*np.exp(-np.abs(r-1.02)/.10)*.8; lip=(w==BONE)*np.exp(-np.maximum(slot(p,0),0)/.09)*.40
        v=np.abs(y+2.75+.40*a); mark=(w==SHELL)*sm(.095,.06,v)*sm(.92,.88,a); near=(w==SHELL)*np.exp(-v/.13)*.26*sm(1.15,.7,a); glow[k]=np.clip(np.maximum.reduce([line,wash,well,cheek,lip,mark,near]),0,1)
        for i,at in enumerate(STEPS): q=np.maximum(np.abs(y-at)-.055,a-.27); step[k,i]=(w==BONE)*np.clip(sm(.02,-.01,q)+.30*np.exp(-np.maximum(q,0)/.06),0,1)
        # unlit, the marks are still there: a glass a little lighter than what is around it
        dim=np.clip((w==SHELL)*sm(.095,.06,v)*sm(.92,.88,a)+(w==BONE)*sum(sm(.02,-.01,np.maximum(np.abs(y-at)-.055,a-.27)) for at in STEPS),0,1)[:,None]; out[k,:3]=out[k,:3]*(1-dim*.55)+dim*.55*np.array([.27,.275,.29],F)
    # the desk
    m_=np.where(~hit)[0]
    if len(m_):
        tz=-o[m_,2]/np.minimum(d[m_,2],-1e-3); q=o[m_]+d[m_]*tz[:,None]; up=np.broadcast_to(np.array([0,0,1],F),q.shape); near=np.zeros(len(q),F); b=np.where((np.abs(q[:,0])<9)&(np.abs(q[:,1])<12))[0]; sh=np.zeros(len(q),F)
        if len(b): ao=hollow(all_,q[b],up[b],(.25,.6,1.2,2.2)); s=sunny(all_,q[b],up[b],far=9,k=3.2); s2=sunny(all_,q[b],up[b],to=norm(np.array([.35,-.35,.87],F)),k=2.2); sh[b]=1-(.25+.35*s+.40*s2)*(.25+.75*ao)
        lift=q.copy(); lift[:,2]=1.2; far=np.maximum(all_(lift),0); out[m_,3]=np.clip(sh*.92,0,.92); glow[m_]=(.50*np.exp(-(far/1.0)**1.1)+.20*np.exp(-(far/3.0)**1.5))*(.10+.90*sm(-1.2,3.4,-(q[:,0]*.95+q[:,1]*.10)))
    s=(y1-y0,x1-x0); return out.reshape(*s,4),glow.reshape(s),step.reshape(*s,5),ids.reshape(s)
POINTS={'ponto-esquerdo':(-1.75,3.9,None),'ponto-direito':(1.7,3.9,None),'ponto-roda':(0,WY,WZ+WR),'ponto-avancar':(None,2.5,-.48),'ponto-voltar':(None,.1,-.48)}
def spots():
    l=[]
    for n,(x,y,z) in POINTS.items():
        yy=np.array([y],F)
        if x is None: z=float(edge(yy)[0])+z; x=-float(wide(yy)[0])+.25
        if z is None: z=float(tall(yy)[0])-.12
        a,b=cam.put((x,y,z)); l.append('%s %.5f %.5f'%(n,a/W,b/H))
    return l
