from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else .5
W,H=int(640*Q)*SS,int(700*Q)*SS
cam=Cam([-10.5,-16,30.5],[.1,.05,1.0],21.6,W,H); L=6.35
down_=0.0
def wide(y): return 3.12+.22*np.cos((y+2.8)*.55)-.18*np.exp(-((y-.9)/1.7)**2)+.12*sm(3,6,y)
def tall(y): return 3.95-.034*(y+1.3)**2-.16*sm(1,6,y)*1.2
WY,WR,WZ=2.95,1.5,1.62 # wheel
def press(p):
    y=p[:,1]; hinge=sm(-.5,6,y); return down_*.42*hinge*(y>-.6)
def body(p):
    x,y,z=p[:,0],p[:,1],np.maximum(p[:,2],0); z2=z+press(p); w,h=wide(y),tall(y); a=np.abs(x)
    f=((a/w)**2.7+(np.abs(z2)/h)**2.5+np.abs(y/L)**3.6)**F(1/2.6)-1; f=f*2.4
    # the undercut of the sides, where the thumb rests
    f=f+.10*np.exp(-((z-1.15)/.62)**2)*sm(.55,.9,a/w)*np.exp(-((y-.2)/3.6)**4)
    # seams
    seam=-.55+.22*(x/3)**2; g=np.exp(-((y-seam)/.055)**2)*(z>1.2); g=np.maximum(g,np.exp(-(x/.05)**2)*(y>seam)*(z>.7)); # between the two
    side=z2-(2.02+.012*(y)); g2=np.exp(-(side/.05)**2)*sm(.6,.75,a/w)*sm(-4.3,-3.6,y)*(1-sm(4.4,5,y)); g=np.maximum(g,g2*.85); f=f+.12*g
    # the slot of the wheel
    s=np.sqrt(np.maximum(a-.34,0)**2+np.maximum(np.abs(y-WY)-1.28,0)**2)-.26; f=np.maximum(f,-np.maximum(s,.7-z)*1.0)
    # the two buttons of the thumb
    for c,hw in ((2.62,.92),(.58,.92)):
        sy=(y-c-.12*(z-2.45)); sz=z-(2.44-.02*c); q=np.maximum(np.abs(sy)-hw+.22,0)**2+np.maximum(np.abs(sz)-.30+.2,0)**2; d=np.sqrt(q)-.22; m=(x<0)*sm(.45,.7,a/w); f=f-m*(.13-.10*down_)*sm(.05,-.09,d)+m*.10*np.exp(-(d/.05)**2)
    return np.maximum(f,.28-p[:,2])
phase=0.0
def wheel(p):
    x,y,z=p[:,0],p[:,1]-WY,p[:,2]-(WZ-.10*down_); r=np.sqrt(y*y+z*z); th=np.arctan2(z,y); rr=WR+.052*np.cos(26*th+phase)*(np.abs(x)<.27)-.045*(np.abs(x)>=.25); e=np.maximum(np.abs(x)-.24,0); return np.maximum(np.sqrt(np.maximum(r-rr+.12,0)**2+e**2)-.12, np.abs(x)-.36)
def all_(p): return np.minimum(body(p),wheel(p))
def render(want_id=False):
    yy,xx=np.mgrid[0:H,0:W].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,25,46,230); out=np.zeros((H*W,4),F); glow=np.zeros(H*W,F); ids=np.zeros(H*W,np.uint8)
    k=np.where(hit)[0]; p=o[k]+d[k]*t[k][:,None]; w=wheel(p)<body(p); n=grad(all_,p); x,y,z=p[:,0],p[:,1],np.maximum(p[:,2],.01); a=np.abs(x)/wide(y)
    seam=-.55+.22*(x/3)**2; top=(z>1.75+.0*y)&~w; sidez=z<2.02+.012*y
    # rubber of the sides: little ridges
    rub=(a>.62)&sidez&~w&(z>.5)&(y>-3.9)&(y<4.6); b=np.sin((y*1.0+z*1.0)*13)*np.sin((y-z)*13); n2=n.copy(); n2[:,2]+=np.where(rub,.13*b,0); n2[:,1]+=np.where(rub,.13*np.cos((y+z)*13),0); n=norm(n2)
    ao=np.clip(.35+.65*sm(.2,1.7,z),0,1); inslot=(np.abs(x)<.62)&(np.abs(y-WY)<1.6)&~w; ao=np.where(inslot&(body(p+n*.12)<.05),ao*.45,ao)
    alb=np.where(w,.03,np.where(rub,.026,.036)); rough=np.where(w,.5,np.where(rub,.35,1.0)); c=shade(p,n,d[k],alb,rough,ao)
    fin=np.where(w[:,None],c[:,None]*np.array([.97,.98,1.03],F),c[:,None]*np.array([.95,.98,1.06],F)); out[k,:3]=fin**(1/2.05); out[k,3]=1
    # light of its own: the band near the desk, the cheeks of the wheel and the mark of the palm
    band=np.exp(-((z-.62)/.085)**2)*~w; g=band*1.0; halo=np.exp(-np.abs(z-.62)/.42)*.33*(~w); r=np.sqrt((y-WY)**2+(z-WZ)**2); cheek=w*sm(.24,.30,np.abs(x))*1.0; spill=np.exp(-np.maximum(np.sqrt(np.maximum(np.abs(x)-.45,0)**2+np.maximum(np.abs(y-WY)-1.35,0)**2),0)/.16)*.55*(~w)*(z>1.3)
    u,v=x/1.05,(y+3.35)/1.05; bars=np.maximum.reduce([np.exp(-(np.maximum(np.abs(u-c0)-.0,0)/.10)**4)*(np.abs(v)<hh) for c0,hh in ((-.52,.26),(-.17,.55),(.17,.38),(.52,.18))]); mark=bars*(z>2)*(~w); near=np.exp(-np.maximum(np.sqrt(u*u+v*v)-.55,0)/.28)*.20*(z>2)*(~w)
    glow[k]=np.clip(np.maximum.reduce([g,halo,cheek,spill,mark,near]),0,1)
    ids[k]=np.where(w,3,np.where((y>seam)&(z>1.2)&~sidez,np.where(x<0,1,2),0)); 
    for c0,hw,i in ((2.62,.92,4),(.58,.92,5)): ids[k]=np.where((x<0)&(a>.45)&(np.abs(y-c0-.12*(z-2.45))<hw+.03)&(np.abs(z-(2.44-.02*c0))<.33)&~w,i,ids[k])
    # the desk
    m=np.where(~hit)[0]; tz=-(o[m,2]-.0)/d[m,2]; q=o[m]+d[m]*tz[:,None]; fx,fy=q[:,0],q[:,1]; r=((np.abs(fx-.18)/3.2)**2.6+(np.abs(fy+.1)/6.2)**3)**(1/2.8); dist=np.maximum(r-1,0)*3.4; out[m,3]=np.clip(.78*np.exp(-(dist/.55)**1.2)+.30*np.exp(-(dist/2.0)**1.4),0,.9); glow[m]=np.clip(.80*np.exp(-dist/.62)+.20*np.exp(-(dist/2.6)**1.3),0,.85)
    return out.reshape(H,W,4),glow.reshape(H,W),ids.reshape(H,W)
def layers(o,g):
    a=o.copy(); a[...,:3]*=a[...,3:]; a=down(a,SS); a[...,:3]/=np.maximum(a[...,3:],1e-4); g=down(g[...,None],SS); return a,g
