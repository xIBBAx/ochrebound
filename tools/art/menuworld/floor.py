# floor.py (after.py, first) : the terracotta floor of the loggia in one set of tiles. The Films painting shows the west end of it, a mid-turn still a strip of
#   the middle, each with joints of its own, and where two of them met there were tiles a hand wide and joints that ended nowhere. Now the painting's own
#   tiles stay wherever it shows them whole, and from there the same joints run on to the end wall, laid with our own painted tiles (up/sheet_floor2.png).
from eye import *
import sheets
SHADE=np.array([[181,116,84],[172,103,72]],float); LIT=np.array([246,186,121],float); RIM=np.array([231,149,87],float)      # as the painting has them (r, g, b); the shade a little deeper where no film wall lights it
SUN=[(1.9,3.78,-.25),(4.24,5.51,.55),(6.30,7.90,.55),(8.55,9.95,.55),(10.70,12.6,.55)]                 # the light through the arches: from, to at z -9.42, and how it leans on the way in
def st(t): t=np.clip(t,0,1); return t*t*(3-2*t)
def noise(sh,s,rng): n=cv2.GaussianBlur(rng.normal(0,1,sh).astype(np.float32),(0,0),s); return n/n.std()
def light(x,z,pm):                                                        # how much sun: 0 shade, 1 lit; and how near its edge
    rng=np.random.default_rng(5); w=noise(x.shape,.34*pm,rng)*.013+noise(x.shape,.05*pm,rng)*.0035; d=-9.42-z; m=np.full(x.shape,-9.,np.float32)
    for a,b,k in SUN: m=np.maximum(m,np.minimum(np.minimum(x-(a+k*d),(b+k*d)-x),np.minimum(d,2.46-d)))     # metres inside the patch
    m=m+w; return st(m/.035+.5),m
def ink(X,dens): r=np.clip(sheets.floor(X,dens)[...,::-1]/np.array([193,113,80.]),.12,1.6); g=r.mean(-1,keepdims=True); r=g+(r-g)*.55; return np.where(r<1,r**1.15,1+(r-1)*.75),g      # the sheet as a share of its own mean: tiles, joints, cracks
def tiles(X,pm,dens):                                                     # new tiles for places X (a flat picture, pm to the metre)
    x,z=X[...,0],X[...,2]; r,g=ink(X,dens); e=st((x-3.3)/2.)[...,None]; S=SHADE[0]*(1-e)+SHADE[1]*e; l,m=light(x,z,pm); L=RIM+(LIT-RIM)*st(m/.16)[...,None]
    d=np.maximum(-8.35-z,0); foot=1-(1-np.array([.62,.52,.50]))*np.exp(-(d/.46)**1.7)[...,None]; far=st((-11.9-z)/.4)[...,None]; S=S*(1+far*np.array([.09,.07,.04]))
    return (S*foot*r*(1-l[...,None])+L*np.where(g<.78,r,1+(r-1)*.62)*l[...,None])[...,::-1].astype(np.float32)
def run(A,pg,q):
    for (x0,x1) in((2.2,7.4),(7.2,12.7)):
        P=Plane(pg,1,2.15,x0,x1,-13.6,-8.3,700); X=np.stack([P.A,np.full_like(P.A,2.15),P.B],-1); w=(~sheets.painted(X)).astype(np.float32); w[:,:40]=0; w[:,-40:]=0;      # (nothing past its own ends: the two overlap)
        new=np.clip(tiles(X,700,700),0,255); P.write(A,new,w); print('floor',(x0,x1),'new tiles over %.0f%%'%(100*w.mean()),'pieces',len(P.L))
