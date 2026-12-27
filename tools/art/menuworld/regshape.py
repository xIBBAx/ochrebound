# regshape.py <view> <painting> : lay a painting over its blockout by the big shapes only.
# 1. a global search over scale and shift (differential evolution), 2. the eight numbers of a homography, 3. a smooth local pull on a grid.
# The score is how well the painting's gradients, whatever their strength, run along the blockout's edges.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
from scipy.optimize import differential_evolution, minimize
v,src=sys.argv[1],sys.argv[2]; reach=float(sys.argv[3]) if len(sys.argv)>3 else 80
c=cv2.imread(R+f'cond/{v}.png'); p=cv2.imread(src); H,W=c.shape[:2]; q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA).astype(np.float32); V=View(v); L=V.layers()
plain=(~L['live'])|L['near']; plain=cv2.erode(plain.astype(np.uint8),np.ones((7,7)))>0
g=cv2.GaussianBlur(cv2.cvtColor(c,cv2.COLOR_BGR2GRAY),(0,0),1.0); e=cv2.Canny(g,14,45)>0; e&=plain; e[:5]=e[-5:]=False; e[:,:5]=e[:,-5:]=False
gx,gy=cv2.Sobel(g,cv2.CV_32F,1,0),cv2.Sobel(g,cv2.CV_32F,0,1); ys,xs=np.nonzero(e); n=np.stack([gx[ys,xs],gy[ys,xs]],1).astype(np.float64); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9
def field(s):                                                            # painting: unit-ish gradients at a scale, colour taken into account
    b=cv2.GaussianBlur(q,(0,0),s); X=np.stack([cv2.Sobel(b[...,k],cv2.CV_32F,1,0,ksize=3) for k in range(3)],-1); Y=np.stack([cv2.Sobel(b[...,k],cv2.CV_32F,0,1,ksize=3) for k in range(3)],-1); m=np.hypot(X,Y).argmax(-1)[...,None]
    X,Y=np.take_along_axis(X,m,-1)[...,0],np.take_along_axis(Y,m,-1)[...,0]; a=np.hypot(X,Y); k=np.percentile(a,85); return X/(a+k),Y/(a+k)
P=np.stack([xs,ys],1).astype(np.float64); rng=np.random.default_rng(1); sub=rng.permutation(len(P))[:6000]
def score(M,F,idx):
    h=np.c_[P[idx],np.ones(len(idx))]@M.T; w=h[:,2:]; X=h[:,:2]/w; x,y=X[:,0],X[:,1]; ok=(x>=0)&(x<W-1)&(y>=0)&(y<H-1)
    ix,iy=np.clip(x,0,W-1).astype(int),np.clip(y,0,H-1).astype(int); r=np.abs(F[0][iy,ix]*n[idx,0]+F[1][iy,ix]*n[idx,1]); return -(r*ok).sum()/len(idx)
T4=lambda t:np.array([[t[0],0,W/2+t[2]-t[0]*W/2],[0,t[1],H/2+t[3]-t[1]*H/2],[0,0,1.]])
F=field(5.0); r=differential_evolution(lambda t:score(T4(t),F,sub),[(.99,1.01)]*2+[(-reach,reach)]*2 if reach<10 else [(.88,1.12),(.88,1.12),(-reach,reach),(-reach,reach)],seed=2,popsize=24,maxiter=70,tol=1e-6); M=T4(r.x); print(v,'edges',len(P),'identity %.3f'%-score(np.eye(3),F,sub),'found %.3f'%-r.fun,'sx sy tx ty',np.round(r.x,3))
C0=np.float64([[0,0],[W,0],[W,H],[0,H]]); at=lambda M,X:(lambda h:h[:,:2]/h[:,2:])(np.c_[X,np.ones(len(X))]@M.T); D=at(M,C0)
for s,step in((2.5,5),(1.6,3)) if reach<10 else ((4.0,25),(2.5,12),(1.6,5)):
    F=field(s); f=lambda d:score(cv2.getPerspectiveTransform(np.float32(C0),np.float32(D+d.reshape(4,2))),F,sub); S0=np.vstack([np.zeros(8)]+[np.eye(8)[i]*step*(1 if i%2 else -1) for i in range(8)])
    for _ in range(2): o=minimize(f,S0[0],method='Nelder-Mead',options=dict(initial_simplex=S0,maxiter=900,xatol=.05,fatol=1e-5)); S0=S0-S0[0]+o.x
    D=D+o.x.reshape(4,2); print('  scale %.1f score %.3f'%(s,-o.fun))
M=cv2.getPerspectiveTransform(np.float32(C0),np.float32(D)); print('  corners move',np.round(D-C0,1).tolist())
# local pull
GN=17; gxs=np.linspace(0,W,GN); gys=np.linspace(0,H,GN); cell=W/(GN-1); U=np.zeros((GN,GN,2)); 
def basis_w(X):
    a=np.clip(X[:,0]/W*(GN-1),0,GN-1.001); b=np.clip(X[:,1]/H*(GN-1),0,GN-1.001); i,j=a.astype(int),b.astype(int); a-=i; b-=j; return np.stack([j*GN+i,j*GN+i+1,(j+1)*GN+i,(j+1)*GN+i+1],1),np.stack([(1-a)*(1-b),a*(1-b),(1-a)*b,a*b],1)
I,B=basis_w(P)
for s,rad,LAM in(((2.0,8,.6),(1.6,6,.4),(1.3,4,.3)) if reach<10 else ((3.0,26,.25),(2.5,16,.12),(2.0,10,.08),(1.4,6,.06),(1.2,4,.06))):
    F=field(s); Q=at(M,P)+(U.reshape(-1,2)[I]*B[...,None]).sum(1); ss=np.arange(-rad,rad+.1,.5); R_=np.zeros((len(P),len(ss)),np.float32)
    for k,t in enumerate(ss):
        X=Q+n*t; ok=(X[:,0]>=0)&(X[:,0]<W-1)&(X[:,1]>=0)&(X[:,1]<H-1); ix,iy=np.clip(X,0,W-1).astype(int).T; R_[:,k]=np.abs(F[0][iy,ix]*n[:,0]+F[1][iy,ix]*n[:,1])*ok
    # what the neighbours along the same edge agree on: average the response over a small window of like-minded points
    cellid=(P[:,0]//24).astype(int)*1000+(P[:,1]//24).astype(int); ang=(np.degrees(np.arctan2(n[:,1],n[:,0]))%180//30).astype(int); key=cellid*10+ang; _,inv,cnt=np.unique(key,return_inverse=True,return_counts=True)
    sg=np.where((np.abs(n[:,0])>np.abs(n[:,1])),np.sign(n[:,0]),np.sign(n[:,1])); R2=np.where(sg[:,None]>0,R_,R_[:,::-1]); A=np.zeros((len(cnt),len(ss)),np.float32); np.add.at(A,inv,R2); A/=cnt[:,None]; A-=.004*np.abs(ss)[None]; k=A.argmax(1); peak=A.max(1); conf=np.clip((peak-A.mean(1))/.25,0,1)*(cnt>=6); d=ss[k][inv]*sg; w=conf[inv]
    rows=len(P); import scipy.sparse as sp, scipy.sparse.linalg as sl
    Wm=sp.csr_matrix((B.ravel(),(np.repeat(np.arange(rows),4),I.ravel())),(rows,GN*GN)); J=sp.hstack([sp.diags(n[:,0])@Wm,sp.diags(n[:,1])@Wm]).tocsr()
    e1=sp.eye(GN)-sp.diags([np.ones(GN-1)],[1],(GN,GN)); e1=e1.tocsr()[:-1]; Dx=sp.kron(sp.eye(GN),e1); Dy=sp.kron(e1,sp.eye(GN)); Rg=Dx.T@Dx+Dy.T@Dy; lam=rows/(GN*GN)*LAM; reg=sp.block_diag([Rg,Rg])*lam+sp.eye(2*GN*GN)*rows/(GN*GN)*.004; u0=np.r_[U[...,0].ravel(),U[...,1].ravel()]
    ww=w.copy()
    for _ in range(5):
        du=sl.spsolve((J.T@sp.diags(ww)@J+reg).tocsc(),J.T@(ww*d)-reg@u0); res=J@du-d; ww=w/(1+(res/2.)**2)
    u0=u0+du; U=np.stack([u0[:GN*GN].reshape(GN,GN),u0[GN*GN:].reshape(GN,GN)],-1); print('  pull at %.1f: |U| med %.2f max %.2f, residual med %.2f p75 %.2f (sure %.0f%%)'%(s,np.median(np.linalg.norm(U,axis=-1)),np.linalg.norm(U,axis=-1).max(),np.median(np.abs(res[w>.5])),np.percentile(np.abs(res[w>.5]),75),100*(w>.5).mean()))
S=p.shape[0]; SW=p.shape[1]; yy,xx=np.mgrid[0:S,0:SW].astype(np.float32); X=np.stack([(xx+.5)*W/SW-.5,(yy+.5)*H/S-.5],-1); Uu=cv2.resize(U.astype(np.float32),(SW,S),interpolation=cv2.INTER_LINEAR) if False else np.stack([cv2.remap(U[...,k].astype(np.float32),X[...,0]/W*(GN-1),X[...,1]/H*(GN-1),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE) for k in(0,1)],-1)
hh=X.reshape(-1,2)@M[:,:2].T+M[:,2]; Q=(hh[:,:2]/hh[:,2:]).reshape(S,SW,2)+Uu; mx=((Q[...,0]+.5)*SW/W-.5).astype(np.float32); my=((Q[...,1]+.5)*S/H-.5).astype(np.float32)
o=cv2.remap(p,mx,my,cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REFLECT); ok=((mx>=0)&(my>=0)&(mx<=SW-1)&(my<=S-1)).astype(np.uint8)*255
cv2.imwrite(R+f'paint/{v}.png',o); cv2.imwrite(R+f'paint/{v}_ok.png',ok); r=cv2.resize(o,(W,H),interpolation=cv2.INTER_AREA); k=r.copy(); k[e]=(255,0,255)
pt=R+f'faces/{v}_part.png'; a=cv2.imread(pt) if os.path.exists(pt) else c; mk=cv2.imread(R+f'faces/{v}_mask.png',0)[...,None]/255. if os.path.exists(pt) else 0; cv2.imwrite(R+f'paint/{v}_blend.jpg',np.hstack([k,(a*mk+r*(1-mk)).astype(np.uint8)])); print('  covered %.1f%%'%(100*(ok>0).mean()))
