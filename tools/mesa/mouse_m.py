# A mouse for both hands: two plates that float over the frame, a palm in one arch, a deck in the middle with the wheel and its buttons, and long glossy buttons on both sides. Centimetres; the front is +y and the thumb is at -x.
from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(760*Q)*SS,int(560*Q)*SS
cam=Cam([-25,-18.4,26],[.1,-.1,1.3],16.6,W,H)
down_=-1; only=None; phase=0.0 # which part is pressed, and where the wheel is
WY,WR,WZ=3.95,1.16,2.22
plate_z=line_([-1,0,2,4,5.4,6.6],[3.84,3.72,3.24,2.62,2.14,1.68]); deck_z=line_([-1.2,-.4,.6,2.5,4,5.2,6.6],[3.72,3.68,3.56,3.08,2.52,2.10,1.60])
palm_z=line_([-4,-2.8,-1.6,-.6,.4,1.5,3],[4.04,4.04,4.04,3.98,3.82,3.5,2.9]); palm_w=line_([-4,-2.8,-1.6,0,1.5,3,5],[3.30,3.30,3.29,3.14,3.06,3.02,2.9]); top_z=line_([-7,-2.8,-1.4,0,2.6,5,6.6],[1.95,2.12,2.30,2.36,1.84,1.30,.95]) # the line over the side buttons, from the tail to the nose
PLATE=[(.76,6.42),(1.0,6.36),(1.86,5.72),(2.70,5.06),(2.98,4.35),(3.06,3.0),(3.10,.60),(3.10,-.22),(1.12,.0),(1.34,.95),(1.50,1.65),(1.04,3.15),(.95,4.2)]
DECK=[(0,6.52),(.70,6.52),(.76,4.3),(.66,3.0),(.99,1.75),(.84,.45),(.52,-.42),(0,-.42)]
COLLAR=[(0,1.6),(1.42,1.6),(1.30,.25),(1.05,-.40),(.60,-1.06),(0,-1.06)]
FRONT=[(0,6.3),(1.2,6.0),(2.62,4.95),(2.92,4.2),(3.0,2.8),(3.0,-3),(0,-3)]
def palm(p):
    a,y,z=np.abs(p[:,0]),p[:,1],np.maximum(p[:,2],0); q=(a/palm_w(y))**2.7+(np.maximum(-1.6-y,0)/4.92)**2.35+(z/palm_z(y))**2.5; return (np.maximum(q,1e-4)**F(.4)-1)*2.9
def scoop(p): # where the thumb rests
    y,z=p[:,1],p[:,2]; return .24*np.exp(-((z-.95)/.50)**2)*sm(-3.6,-.6,y)*sm(5.2,2.4,y)
def press(p,n):
    if down_!=n: return p
    q=p.copy(); y=p[:,1]
    if n<2: q[:,2]+=.20*sm(-.2,6.2,y)
    elif n>2: q[:,0]-=.13
    else: q[:,2]+=.12
    return q
def ribs(p,h): # the grooves of the sides: close together under the thumb, thin and far apart on the way to the tail
    y,z=p[:,1],p[:,2]; u=1.95-(y+.42*(2.0-z)+.07*(2.0-z)**2); s=np.where(u<2.6,u/.27,9.63+(np.maximum(u,2.6)-2.6)/.80); r=np.abs(s-np.round(s))*np.where(u<2.6,.27,.80); wide=np.where(u<2.6,.060,.040); return np.where(u>-.13,sm(wide,wide*.25,r),0)*sm(top_z(y)-.62,top_z(y)-.76,z)*sm(-6.0,-5.4,y),u
def shell(p): # the palm and its wings
    a,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; h=smax(palm(p)+scoop(p),a-3.29,.1); rib,u=ribs(p,h); h=h+rib*np.where(u<2.6,.060,.036)
    up=np.where(z>top_z(y)-.3,y+.05+.055*a,-9.); f=smax(h,up*.9,.07); f=smax(f,-poly(a,y,COLLAR)*.95,.06) # the seam with the plates, and the V where the deck goes in
    f=smax(f,np.where(y>-.08,z-top_z(y)+.03,-.3),.03); low=.40+.34*sm(-1.5,-6.2,y); f=smax(f,(low-z)*.95,.08); return smax(f,-(u+.16)*.80,.05)
def side_cut(p): return -np.minimum(np.minimum(thumb_(p,0,.045),thumb_(p,1,.045)),9)
def thumb_(p,i,grow=0): # 0 is the one ahead; both sides have them
    a,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; t=top_z(y); b=t-.70+.29*np.maximum(-.9-y,0)+.27*np.maximum(y-.9,0)
    f=np.maximum(z-t+.07,b-z)*.93; f=np.maximum(f,np.maximum(.055-y+.10*(z-2),y-3.3) if i==0 else np.maximum(y+.045-.10*(z-2),-3.2-y)); return f-grow
def thumb(p,i):
    q=press(p,3+i) if True else p; q=np.where(p[:,:1]<0,q,p); a=np.abs(q[:,0]); y,z=q[:,1],q[:,2]; t=top_z(y); out=palm(q)-.10+.26*(z-t+.30); return smax(smax(out,thumb_(q,i),.09),2.3-a,.02)
def frame(p): # what is under the plates: the sides ahead of the thumb, down to the desk
    a,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; u=1.95-(y+.42*(2.0-z)+.07*(2.0-z)**2); f=poly(a,y,FRONT)+scoop(p)*.9-.05*sm(.8,.1,z); f=smax(f,(z-top_z(y)+.05)*.93,.05); f=smax(f,.12-z,.06); f=smax(f,(y-6.15+.55*np.abs(z-.75)),.12); skin=smax(f,(u+.115)*.8,.05)
    return np.minimum(skin,smax(np.maximum(f+.30,z-top_z(y)+.12),-9-y,.02))
def core(p): # dark, inside: seen only through the gaps
    a,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; back=palm(p)+.26; low=smax(palm(p)+.42,z-.85,.05); f=np.minimum(np.maximum(back,.55-z),np.maximum(low,.10-z)); front=np.maximum(np.maximum(poly(a,y,FRONT)+.22,z-plate_z(y)+.50+.04*a+.062*a*a),np.maximum(.3-z,-.2-y)); return np.maximum(np.minimum(np.where(y<.2,f,9.),front),-slot(p,.04))
def plate(p,side):
    q=press(p,0 if side<0 else 1); x,y,z=q[:,0]*side,q[:,1],q[:,2]; o=poly(x,y,PLATE); face=plate_z(y)-.03*x-.062*x*x-.10*np.exp(-((x-1.9)/.75)**2)*sm(2,6,y)
    d=(y-1.65)*.90+(x-1.5)*.44; low=np.maximum(-d,0); face=face-.60*low*sm(0,.12,low) # the facet that dives under the palm, with its four cuts
    s=(x-.15*y-1.75)/.27; r=np.abs(s-np.round(s))*.27; cut=sm(.040,.012,r)*sm(.20,.30,low)*sm(.42,.36,y-.9+.35*np.abs(s-1.5)*.27)*(s>-.4)*(s<3.4)*sm(.12,.20,y+.11*x)
    return smax(smax(o,(z-face+.07*cut)*.90,.10),(face-.23-.17*sm(3.1,1.6,x)-z)*.9,.05)
def slot(p,g=0): x,y=np.abs(p[:,0]),np.abs(p[:,1]-WY); return np.sqrt(np.maximum(x-.18,0)**2+np.maximum(y-.92,0)**2)-.24-g
def key(p): x,y=np.abs(p[:,0]),p[:,1]; return np.maximum(x-.33,np.abs(y-2.12)-.33)
TRI=[(.09,1.52),(.60,1.52),(.62,1.30),(.24,.56),(.09,.62)]
def deck(p): # glossy, with a lip all around
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; o=poly(x,y,DECK); t=deck_z(y); lip=sm(-.15,-.06,o)*.07; canal=.20*sm(5.15,5.5,y)*sm(.46,.20,x); f=smax(smax(o,(z-t-lip+.03+canal)*.93,.05),t-.95-z,.05); f=smax(f,-slot(p),.05)
    k=np.abs(key(p)); r=np.abs(poly(x,y,TRI)); return f+.035*sm(.05,.0,np.minimum(k,r))
def caps(p): # the button behind the wheel and the two of the sensitivity
    x,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; t=deck_z(y); return np.maximum(t-.6-z,np.minimum(smax(key(p)+.035,(z-t-.17-.05*(y-2.1))*.95,.05),smax(poly(x,y,TRI)+.035,(z-t-.10+.10*(x-.3))*.95,.04)))
def collar(p):
    a,y,z=np.abs(p[:,0]),p[:,1],p[:,2]; o=poly(a,y,COLLAR)+.012; h=palm(p); return np.maximum(smax(smax(o,h+.02+.42*np.maximum(-o-.03,0),.05),y-.30+.35*np.maximum(1.3-a,0),.05),2.6-z)
def wheel(p):
    q=press(p,2); x,y,z=np.abs(q[:,0]),q[:,1]-WY,q[:,2]-WZ; r=np.sqrt(y*y+z*z); th=np.arctan2(z,y); c=np.cos(20*th+phase); tyre=smax(r-WR-.030*np.clip(c*2.6,-1,1)*sm(.20,.12,np.abs(x-.02))-.0,x-.20,.07); rim=smax(r-WR+.075,x-.27,.05); return np.minimum(tyre,np.maximum(rim,-smax(r-WR+.22,.20-x,.02)))
def parts(p):
    cut=side_cut(p); return np.stack([core(p),np.maximum(shell(p),cut),plate(p,-1),plate(p,1),thumb(p,0),thumb(p,1),deck(p),np.maximum(frame(p),cut),wheel(p),caps(p),collar(p)])
def all_(p): return parts(p).min(0)*.85
CORE,SHELL,LEFT,RIGHT,FWD,BACK,DECK_,FRAME,WHEEL,CAPS,COLLAR_=range(11)
def bar(p,i): # the five marks of the sensitivity, leaning to the middle
    x,y=p[:,0],p[:,1]; k=i-2; return np.maximum(np.abs(x-k*(.175+.045*(y-.05)))-.045,np.abs(y-.06)-.30+.05*abs(k))
MY,MR=-2.55,1.02 # where the brand is on the palm, and its size
def brand(p): # the two bands of the tyre and the two boxes, read by whoever holds the mouse
    x,y=p[:,0],p[:,1]-MY; q=np.hypot(x,y); band=np.maximum(np.abs(q-MR)-.105,(np.abs(np.arctan2(y,np.abs(x)))-.92)*MR)
    u,v=np.abs(np.abs(x)-.315)-.115,np.abs(y)-.135; box=np.abs(np.hypot(np.maximum(u,0),np.maximum(v,0))+np.minimum(np.maximum(u,v),0)-.095)-.058
    return np.minimum(band,box)
def rows(y0,y1):
    x0,x1=only or (0,W); yy,xx=np.mgrid[y0:y1,x0:x1].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); m=len(d); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,30,50,190); out=np.zeros((m,4),F); glow=np.zeros(m,F); step=np.zeros((m,5),F); ids=np.zeros(m,np.uint8)
    k=np.where(hit)[0]
    if len(k):
        p=o[k]+d[k]*t[k][:,None]; w=parts(p).argmin(0); n=grad(all_,p); x,y,z=p[:,0],p[:,1],p[:,2]; a=np.abs(x); ao=hollow(all_,p,n); sun=.10+.90*sunny(all_,p,n); seen=mirrored(all_,p,n,d[k])
        ID=np.array([0,0,1,2,4,5,0,0,3,0,0],np.uint8); ids[k]=np.where((x>0)&((w==FWD)|(w==BACK)),0,ID[w]); r=np.sqrt((y-WY)**2+(z-WZ)**2); tyre=(w==WHEEL)&(a<.205)
        alb=np.array([.004,.017,.017,.017,.008,.008,.007,.014,.03,.010,.012],F)[w]; rough=np.array([.6,.60,.52,.52,.10,.10,.10,.46,.18,.16,.24],F)[w]; spec=np.array([.2,1.15,1.2,1.2,1.9,1.9,1.1,1.1,1.0,1.2,1.2],F)[w]; metal=np.where((w==WHEEL)&~tyre,.50,0); alb=np.where(tyre,.012,alb); rough=np.where(tyre,.45,rough); spec=np.where(tyre,.8,spec)
        c=shade(n,d[k],alb,rough,spec,metal,ao,sun,seen,.95)*1.12; c=c+((w==SHELL)|(w==FRAME))*sm(1.2,-2.2,y)*(.012+.16*np.clip(1+(n*d[k]).sum(1),0,1)**2.6)*(.35+.65*ao); out[k,:3]=tone(c[:,None]*np.array([.975,.99,1.035],F)); out[k,3]=1
        # the light: a line in the V where the deck goes into the palm, and what it washes
        v=np.abs(poly(a,y,COLLAR)); top=(z>3.2)&(y<.0)&(n[:,2]>.35); line=((w==SHELL)|(w==COLLAR_)|(w==CORE))*top*sm(.050,.026,v); wash=((w==SHELL)|(w==COLLAR_))*top*np.exp(-v/.12)*.22; well=(w==WHEEL)*~tyre*np.exp(-np.abs(r-WR+.24)/.05)*.75
        b=brand(p); on_=(w==SHELL)*(n[:,2]>.2); mark=on_*sm(.018,-.018,b); wash=np.maximum(wash,on_*.16*np.exp(-np.maximum(b,0)/.09)); line=np.maximum(line,mark) # and the brand on the palm
        glow[k]=np.clip(np.maximum.reduce([line,wash,well]),0,1); dim=np.zeros(len(p),F)
        for i in range(5): q=bar(p,i); on=(w==DECK_)*sm(.012,-.012,q); step[k,i]=np.clip(on+(w==DECK_)*.28*np.exp(-np.maximum(q,0)/.05),0,1); dim=np.maximum(dim,on)
        dim=np.maximum(dim,line)[:,None]; out[k,:3]=out[k,:3]*(1-dim*.6)+dim*.6*np.array([.27,.275,.29],F) # unlit, the marks are still there
    m_=np.where(~hit)[0]
    if len(m_):
        tz=-o[m_,2]/np.minimum(d[m_,2],-1e-3); q=o[m_]+d[m_]*tz[:,None]; up=np.broadcast_to(np.array([0,0,1],F),q.shape); b=np.where((np.abs(q[:,0])<9)&(np.abs(q[:,1])<12))[0]; sh=np.zeros(len(q),F)
        if len(b): ao=hollow(all_,q[b],up[b],(.25,.6,1.2,2.2)); s=sunny(all_,q[b],up[b],far=9,k=3.2); s2=sunny(all_,q[b],up[b],to=norm(np.array([.35,-.35,.87],F)),k=2.2); sh[b]=1-(.25+.35*s+.40*s2)*(.25+.75*ao)
        out[m_,3]=np.clip(sh*.80,0,.80)
    s=(y1-y0,x1-x0); return out.reshape(*s,4),glow.reshape(s),step.reshape(*s,5),ids.reshape(s)
def spots():
    f=lambda g,y:float(g(np.array([y],F))[0]); l=[]
    for n,at in (('ponto-esquerdo',(-1.9,3.6,f(plate_z,3.6)-.35)),('ponto-direito',(1.9,3.6,f(plate_z,3.6)-.35)),('ponto-roda',(0,WY,WZ+WR)),('ponto-avancar',(-3.08,1.3,f(top_z,1.3)-.33)),('ponto-voltar',(-3.12,-1.1,f(top_z,-1.1)-.33))): a,b=cam.put(at); l.append('%s %.5f %.5f'%(n,a/W,b/H))
    return l
