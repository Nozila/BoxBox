from trace import *
SS=int(sys.argv[1]) if len(sys.argv)>1 else 1; Q=float(sys.argv[2]) if len(sys.argv)>2 else 1
W,H=int(520*Q)*SS,int(720*Q)*SS
cam=Cam([-9.5,-33,17],[0,0,5.55],24.5,W,H)
R=1.95; Z0,Z1=2.55,11.6; N=10; S0,ST=6.35,.46; KZ=4.35; down_=0.0
def body(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); top=1.5; zz=np.where(z>Z1-top,(z-(Z1-top)),np.where(z<Z0+.45,(z-(Z0+.45)),0)); rr=np.where(z>Z1-top,np.sqrt(np.maximum(r-(R-top),0)**2+zz*zz)-top,np.where(z<Z0+.45,np.sqrt(np.maximum(r-(R-.45),0)**2+zz*zz)-.45,r-R))
    i=(z-S0)/ST; near=np.abs(i-np.round(i))*ST; on=(np.round(i)>=0)&(np.round(i)<N); f=rr+.17*np.exp(-(near/.115)**4)*on
    f=f+.10*np.exp(-((z-5.75)/.06)**2) # where the two halves meet
    d=np.sqrt(x*x+(z-KZ)**2); f=np.where(y<0,f+.12*np.exp(-((d-.78)/.075)**2)-(.16-.12*down_)*sm(.72,.62,d),f); return f
def yoke(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; Ry=2.72; c=5.6; ang=np.maximum(z-c,0); q=np.where(z>c,np.abs(np.abs(x)-Ry),np.abs(np.sqrt(x*x+(z-c)**2)-Ry)); e=np.maximum(np.abs(y)-.42,0); h=np.maximum(z-6.6,0); f=np.sqrt(np.maximum(q-.04,0)**2+e*e+h*h)-.17
    pin=np.sqrt(np.maximum(np.sqrt((z-5.95)**2+y*y)-.30,0)**2+np.maximum(np.maximum(np.abs(x)-3.12,1.9-np.abs(x)),0)**2)-.08
    return np.minimum(f,pin)
def base(p):
    x,y,z=p[:,0],p[:,1],p[:,2]; r=np.sqrt(x*x+y*y); stem=np.sqrt(np.maximum(r-.30,0)**2+np.maximum(np.maximum(z-2.9,.3-z),0)**2)-.12; disc=np.sqrt(np.maximum(r-2.65,0)**2+np.maximum(np.abs(z-.33)-.05,0)**2)-.27; return np.minimum(stem-.0,disc)
def all_(p): return np.minimum(np.minimum(body(p),yoke(p)),base(p))*.8
def render():
    yy,xx=np.mgrid[0:H,0:W].astype(F); d=cam.rays(xx+.5,yy+.5).reshape(-1,3); o=np.broadcast_to(cam.eye,d.shape); hit,t=march(all_,o,d,29,45,230); out=np.zeros((H*W,4),F); ring=np.zeros(H*W,F); lev=np.zeros((H*W,2),F)
    k=np.where(hit)[0]; p=o[k]+d[k]*t[k][:,None]; b=body(p); yk=yoke(p); bs=base(p); part=np.argmin(np.stack([b,yk,bs]),0); n=grad(all_,p); x,y,z=p[:,0],p[:,1],p[:,2]
    i=(z-S0)/ST; ii=np.round(i); near=np.abs(i-ii)*ST; slot=(part==0)&(ii>=0)&(ii<N)&(near<.12); dk=np.sqrt(x*x+(z-KZ)**2); knob=(part==0)&(y<0)&(dk<.70); kr=(part==0)&(y<0)&(np.abs(dk-.78)<.075)
    ao=np.where(part==0,np.where(slot,.3,1),1); ao*=np.where(part==2,.45+.55*sm(1.6,3.2,np.sqrt(x*x+y*y)+(z>.7)*1.0),1); ao*=np.where((part==0)&(np.abs(x)>1.5)&(z<5.6),.75,1)
    alb=np.where(part==0,.036,np.where(part==1,.05,.034)); rough=np.where(part==1,1.5,np.where(slot,.2,1.0)); c=shade(p,n,d[k],alb,rough,ao); out[k,:3]=(c[:,None]*np.array([.95,.98,1.06],F))**(1/2.05); out[k,3]=1
    halo=(part==0)*(y<0)*np.exp(-np.abs(dk-.78)/.20)*.42*(~knob); foot=(part==2)*np.exp(-((z-.13)/.06)**2)*(np.sqrt(x*x+y*y)>2.4); ring[k]=np.clip(np.maximum.reduce([kr*1.0,halo,foot,(part==2)*np.exp(-np.abs(z-.13)/.22)*.3*(np.sqrt(x*x+y*y)>2.4)]),0,1)
    lev[k,0]=np.where(slot,1,np.where((part==0)&(ii>=0)&(ii<N),np.exp(-(near-.1)/.09)*.35,0))*(.38+.62*np.clip(-n[:,1],0,1))*np.where(slot,1-.25*(near/.12)**2,1); lev[k,1]=np.where((part==0)&(ii>=0)&(ii<N),ii+1,0)
    m=np.where(~hit)[0]; ok=d[m,2]<0; tz=-o[m,2]/np.where(ok,d[m,2],-1); q=o[m]+d[m]*tz[:,None]; r=np.sqrt((q[:,0]-.15)**2+(q[:,1]+.05)**2); dist=np.maximum(r-2.8,0); out[m,3]=np.where(ok,np.clip(.75*np.exp(-(dist/.4)**1.2)+.28*np.exp(-(dist/1.5)**1.4),0,.9),0); ring[m]=np.where(ok,np.clip(.75*np.exp(-dist/.45)+.18*np.exp(-(dist/1.8)**1.3),0,.8),0)
    return out.reshape(H,W,4),ring.reshape(H,W),lev.reshape(H,W,2)
