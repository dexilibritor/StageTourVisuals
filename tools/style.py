import numpy as np,cv2
import post as P
import zlib,os
hash_name=lambda f:zlib.crc32(os.path.basename(f)[1:].encode())%100000
ss=lambda a,b,x:np.clip((x-a)/(b-a),0,1)**2*(3-2*np.clip((x-a)/(b-a),0,1))
def fbm(W,H,cell,seed):
    r=np.random.default_rng(seed); g=r.random((max(2,int(H/cell[1])),max(2,int(W/cell[0]))),np.float32); return cv2.resize(g,(W,H),interpolation=cv2.INTER_CUBIC)
def arcade(f,W=1024,H=512,worn=False):
    c,a,n=P.load(f,W,H); r=P.den(c[...,:3],a,n); N,M,A=r[...,0].copy(),r[...,1].copy(),c[...,3]
    al=cv2.GaussianBlur(a[...,0],(0,0),.8); cap=(al>.60).astype(np.uint8); ring=((al>.46)&(al<.60)).astype(np.uint8)
    # keep only real regions: the ring test also catches antialiased cap edges
    cap=cv2.morphologyEx(cap,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)); capf=cv2.GaussianBlur(cap.astype(np.float32),(0,0),1.0)
    ringm=cv2.morphologyEx(ring,cv2.MORPH_OPEN,np.ones((3,3),np.uint8)); ringf=cv2.GaussianBlur(ringm.astype(np.float32),(0,0),1.0)*(1-capf)
    metal=np.clip(A-capf-ringf,0,1)
    # distance in lane units (texture is twice as dense across as in depth)
    big=cv2.resize(cap,(W,W),interpolation=cv2.INTER_NEAREST); dt=cv2.distanceTransform(big,cv2.DIST_L2,5)*(1.64/W); dt=cv2.resize(dt,(W,H),interpolation=cv2.INTER_AREA)
    ys=np.where(cap.any(1))[0]; v=np.clip((np.arange(H)-ys[0])/(ys[-1]-ys[0]),0,1)[:,None]          # 0 = near edge, 1 = far edge
    core=ss(.02,.20,dt)
    Mc=np.clip(M,0,None); Mc=Mc/np.percentile(Mc[cap>0],85); Mc=np.clip(Mc,0,1.25)**1.25
    glow=(.46+.62*core)*(1.10-.34*v)                                                                  # lit from inside, stronger toward the player
    capM=Mc*glow; capM*=1-.55*np.exp(-(dt/.010)**2)                                                  # bold edge line
    hl=ss(.10,.42,N); capN=hl*.62+.10*ss(.03,.10,N)*0                                              # clean, simplified highlights
    if worn:
        seed=abs(hash_name(f)); keep=.20+.80*ss(.46,.66,v); hl=cv2.GaussianBlur(hl,(0,0),2.2)*keep*.58
        scuff=fbm(W,H,(90,3),seed)*.5+fbm(W,H,(14,9),seed+1)*.5; hl=hl*(.72+.45*scuff)
        grain=fbm(W,H,(3,1.6),seed+2)-.5; blot=fbm(W,H,(120,60),seed+3)-.5
        capM*=1+.030*grain+.07*blot; capN=hl*.62
    lum=np.clip(hl,0,1); capM*=1-.15*lum
    ringM=np.clip(M,0,None)*0+(1.05 if worn else 1.22); 
    met=np.clip(N,0,None); met=np.clip((met-.012)*1.25,0,None)**1.08; metM=M*1.5
    if worn:
        soft=cv2.GaussianBlur(met,(0,0),2.0); br=fbm(W,H,(26,1.5),seed+5)*.6+fbm(W,H,(5,2.5),seed+6)*.4
        sat=.010+.21*np.minimum(soft,.75)**1.05; met=(.62*sat+.38*np.minimum(met*.42,.26))*(.82+.36*br)
        met*=1+.35*ss(.55,.80,fbm(W,H,(40,16),seed+7))*ss(.03,.10,soft); metM=M*.9
    N2=met*metal+capN*capf; M2=metM*metal+capM*capf+ringM*ringf
    return np.dstack([N2,M2,A]).astype(np.float32)

def fedge(x,z):
    a=np.abs(x)-.16;b=np.abs(z)-.11; return np.hypot(np.maximum(a,0),np.maximum(b,0))+np.minimum(np.maximum(a,b),0)-.24
def rim(f,slot,rise,W=1024,H=512):
    """Bright rim and darker glass face, drawn on the same rendered 3D cap and frame."""
    t=arcade(f,W,H,worn=True); c,a,n=P.load(f,W,H); r=P.den(c[...,:3],a,n); N,M=r[...,0],np.clip(r[...,1],0,None)
    al=cv2.GaussianBlur(a[...,0],(0,0),.8); cap=cv2.morphologyEx((al>.60).astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)); capf=cv2.GaussianBlur(cap.astype(np.float32),(0,0),1.0)
    xp=((np.arange(W)+.5)/W*2-1)*.82; zp=(((np.arange(H)+.5)/H*2-1)*.82)[:,None]; xp=np.broadcast_to(xp,(H,W)); zp=np.broadcast_to(zp,(H,W))
    cx,cy,cz=-slot/.95,5.075/.95,-11.58/.95+.02; h=.052+rise*.86-.034; k=h/(cy-.034); x=xp-k*(xp-cx); z=zp-k*(zp-cz); d=fedge(x,z)+.006   # position on the cap's top face
    w=.0065; inside=lambda e:ss(0,1,(e-d)/w+.5); far=np.clip((z+.35)/.70,0,1); near=1-far
    side=np.clip(M/np.percentile(M[cap>0],85),0,1.2)
    wall=.20+.42*side**1.2                                                         # the cap's visible side
    t0=np.clip((d+.017)/.034,-1,1); band=.74+.42*np.sqrt(np.clip(1-t0*t0,0,1))+.10*near  # rounded bright rim
    deep=np.clip((-d-.066)/.18,0,1); face=(.15+.60*deep**.85)*(1.16-.42*far)
    m=wall*(1-inside(.016))+band*inside(.016); m=m*(1-inside(-.050))+.030*inside(-.050); m=m*(1-inside(-.060))+face*inside(-.060)
    sp=np.exp(-((d+.012)/.008)**2)*(.05+.20*far)
    hl=ss(.10,.42,cv2.GaussianBlur(N,(0,0),2.0)); nn=sp*inside(.016)*(1-inside(-.050))+.10*hl*inside(-.060)*ss(.45,.65,far)+.07*hl*(1-inside(.016))
    gl=.030*ss(0,1,(z-(.070-.25*x*x))/.012+.5)*np.clip((.26-z)/.18,0,1)*inside(-.060); nn=nn+gl
    t[...,0]=t[...,0]*(1-capf)+nn*capf; t[...,1]=t[...,1]*(1-capf)+m*capf
    return t.astype(np.float32)
