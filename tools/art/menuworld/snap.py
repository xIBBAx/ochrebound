# snap.py <view> [--write] : lay a painting on the shapes it was painted over, edge on edge. Every fold and outline of the block-out looks for
# the painter's own line beside it (dark stroke or step of colour, along the fold's normal); one smooth field of small moves answers
# them all, and a line that cannot be answered smoothly was simply drawn elsewhere: round it the painting is not to be trusted.
#   up/<v>_raw.png the painting as it came; up/<v>.png laid; up/<v>_trust.png where to believe it; out/_snap_<v>.jpg to look at
import sys, os; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
from scipy.sparse import coo_matrix, vstack; from scipy.sparse.linalg import spsolve
v=sys.argv[1]; raw=R+f'up/{v}_raw.png'; src=raw if os.path.exists(raw) else R+f'up/{v}.png'; p=cv2.imread(src)
z=np.load(R+f'cond/{v}.npz'); near=z['near'].astype(np.float64); near=np.where(z['near_a']>.5,near,1e5); H,W=near.shape; s=1/np.clip(near,1e-3,1e9)
l=np.zeros((H,W)); l[:,1:-1]=np.abs(s[:,2:]+s[:,:-2]-2*s[:,1:-1]); l[1:-1]=np.maximum(l[1:-1],np.abs(s[2:]+s[:-2]-2*s[1:-1])); e=(l>np.maximum(1.5e-4,.0012*s)); live=z['live']>.3; e&=~(cv2.dilate(live.astype(np.uint8),np.ones((5,5)))>0)
f=cv2.GaussianBlur(e.astype(np.float32),(0,0),1.6); gx,gy=cv2.Sobel(f,cv2.CV_32F,1,0),cv2.Sobel(f,cv2.CV_32F,0,1); J=[cv2.GaussianBlur(a,(0,0),4) for a in(gx*gx,gx*gy,gy*gy)]; th=.5*np.arctan2(2*J[1],J[0]-J[2]); coh=np.hypot(J[0]-J[2],2*J[1])/(J[0]+J[2]+1e-9)
# middle of each line only: the ridge of the blurred mask along its own normal
nx,ny=np.cos(th),np.sin(th); yy,xx=np.mgrid[0:H,0:W].astype(np.float32); at=lambda im,x,y:cv2.remap(im.astype(np.float32),x.astype(np.float32),y.astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
mid=(f>=at(f,xx+nx,yy+ny))&(f>=at(f,xx-nx,yy-ny))&e&(coh>.75); mid[:6]=mid[-6:]=0; mid[:,:6]=mid[:,-6:]=0; Y,X=np.nonzero(mid); k=np.random.default_rng(1).permutation(len(X))[:60000]; X,Y=X[k].astype(np.float64),Y[k].astype(np.float64); N=np.stack([nx[Y.astype(int),X.astype(int)],ny[Y.astype(int),X.astype(int)]],1).astype(np.float64); T=np.stack([-N[:,1],N[:,0]],1)
q=cv2.resize(p,(W,H),interpolation=cv2.INTER_AREA); L=cv2.GaussianBlur(cv2.cvtColor(q,cv2.COLOR_BGR2LAB)[...,0].astype(np.float32),(0,0),1.3); Lx,Ly=[cv2.Sobel(L,cv2.CV_32F,a,b,ksize=3)/8 for a,b in((1,0),(0,1))]; Lxx,Lyy=cv2.Sobel(Lx,cv2.CV_32F,1,0)/8,cv2.Sobel(Ly,cv2.CV_32F,0,1)/8; Lxy=cv2.Sobel(Lx,cv2.CV_32F,0,1)/8
def look(D,rad,reach):                                                    # along each fold's normal: where is the painter's line
    S=np.arange(-rad,rad+.01,.5); out=np.zeros((len(X),len(S)),np.float32)
    for a in np.linspace(-reach,reach,9):
        bx,by=X+D[:,0]+T[:,0]*a,Y+D[:,1]+T[:,1]*a
        for j,t in enumerate(S):
            x,y=(bx+N[:,0]*t)[None],(by+N[:,1]*t)[None]; r=(at(Lxx,x,y)*N[:,0]**2+2*at(Lxy,x,y)*N[:,0]*N[:,1]+at(Lyy,x,y)*N[:,1]**2)[0]; g=np.abs(at(Lx,x,y)*N[:,0]+at(Ly,x,y)*N[:,1])[0]; out[:,j]+=np.maximum(r,0)*2.2+g*.6
    out/=9; bias=np.exp(-S**2/(2*(rad*.7)**2)); w=out*bias; j=w.argmax(1); pk=out[np.arange(len(X)),j]; return S[j],pk,pk/np.maximum(np.median(out,1),.05)
C=20; GH,GW=H//C+2,W//C+2
def hat(x,y):
    i,j=np.floor(y/C).astype(int),np.floor(x/C).astype(int); fy,fx=y/C-i,x/C-j; return np.stack([i*GW+j,i*GW+j+1,(i+1)*GW+j,(i+1)*GW+j+1],1),np.stack([(1-fy)*(1-fx),(1-fy)*fx,fy*(1-fx),fy*fx],1)
I,B=hat(X,Y); n=GH*GW
def smooth():
    r=[]; g=np.arange(n).reshape(GH,GW)
    for a,b,c in((g[:,:-2],g[:,1:-1],g[:,2:]),(g[:-2],g[1:-1],g[2:])): m=a.size; o=np.arange(m); r.append(coo_matrix((np.r_[np.ones(m),-2*np.ones(m),np.ones(m)],(np.r_[o,o,o],np.r_[a.ravel(),b.ravel(),c.ravel()])),(m,n)))
    a,b,c,d=g[:-1,:-1],g[:-1,1:],g[1:,:-1],g[1:,1:]; m=a.size; o=np.arange(m); r.append(coo_matrix((np.r_[np.ones(m),-np.ones(m),-np.ones(m),np.ones(m)]*1.4,(np.r_[o,o,o,o],np.r_[a.ravel(),b.ravel(),c.ravel(),d.ravel()])),(m,n))); return vstack(r).tocsr()
Q=smooth(); Q=(Q.T@Q).tocsr(); from scipy.sparse import bmat,identity
grid=np.zeros((n,2)); val=lambda:np.stack([(grid[I,c]*B).sum(1) for c in(0,1)],1)
pf=R+f'up/{v}_pins.txt'; PN=np.loadtxt(pf) if os.path.exists(pf) else np.zeros((0,4)); PN=PN*W/3840.                 # corners read off by hand, where the painter's thing is a little larger than its block: inside their outline nothing is guessed
if len(PN): hull=cv2.convexHull(PN[:,:2].astype(np.float32)); inside=np.zeros((H,W),np.uint8); cv2.fillConvexPoly(inside,hull.astype(np.int32),1); inside=cv2.dilate(inside,np.ones((25,25),np.uint8))>0; free=~inside[Y.astype(int),X.astype(int)]; PI,PB=hat(PN[:,0],PN[:,1]); PM_=coo_matrix((PB.ravel(),(np.repeat(np.arange(len(PN)),4),PI.ravel())),(len(PN),n)).tocsr()
else: free=np.ones(len(X),bool); PM_=None
S0,pk0,sh0=look(np.zeros((len(X),2)),12,14); strong=np.percentile(pk0,40)
for rad,lam,sc,reach in((18,60.,7.,18),(14,30.,5.,14),(10,12.,3.5,12),(8,6.,2.5,10),(6,3.,2.,8),(5,2.,1.6,8)):
    D=val(); t,pk,sh=look(D,rad,reach); c=np.clip((pk-.6*strong)/strong,0,1)*np.clip((sh-1.6)/1.6,0,1); goal=(D*N).sum(1)+t
    for it in range(6):
        r=(val()*N).sum(1)-goal; w=c*free/(1+(r/sc)**2)**2; A=[]
        rows=np.repeat(np.arange(len(X)),4); M=[coo_matrix(((B*N[:,k:k+1]).ravel(),(rows,I.ravel())),(len(X),n)).tocsr() for k in(0,1)]; Wd=M[0].multiply(w[:,None]).tocsr(),M[1].multiply(w[:,None]).tocsr()
        G=bmat([[Wd[0].T@M[0]+lam*Q+.002*identity(n),Wd[0].T@M[1]],[Wd[1].T@M[0],Wd[1].T@M[1]+lam*Q+.002*identity(n)]]).tocsc(); b=np.r_[Wd[0].T@goal,Wd[1].T@goal]
        if PM_ is not None: k_=120.*(PM_.T@PM_); G=(G+bmat([[k_,None],[None,k_]])).tocsc(); b=b+np.r_[120.*(PM_.T@PN[:,2]),120.*(PM_.T@PN[:,3])]
        grid=spsolve(G,b).reshape(2,n).T
D=val(); t,pk,sh=look(D,12,12); ok=(pk>.8*strong)&(sh>2.2)&free; a0=np.abs(S0[(pk0>.8*strong)&(sh0>2.2)&free]); a1=np.abs(t[ok]); print(v,'lines',len(X),'before: median %.1f p75 %.1f p90 %.1f, within 2 px %.0f%%'%(*np.percentile(a0,[50,75,90]),100*(a0<=2).mean()),' after: %.1f %.1f %.1f, %.0f%%'%(*np.percentile(a1,[50,75,90]),100*(a1<=2).mean()),' largest move %.1f px of %d'%(np.abs(D).max(),W))
bad=np.zeros((H,W),np.float32); far=ok&(np.abs(t)>3.2); np.maximum.at(bad,(Y[far].astype(int),X[far].astype(int)),1.); dens=cv2.GaussianBlur(bad,(0,0),6); good=np.zeros_like(bad); g=ok&(np.abs(t)<=2); np.maximum.at(good,(Y[g].astype(int),X[g].astype(int)),1.); gd=cv2.GaussianBlur(good,(0,0),6); no=((dens>.004)&(dens>gd*.8)).astype(np.uint8); trust=1-cv2.GaussianBlur(cv2.dilate(no,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17))).astype(np.float32),(0,0),4)
PH,PW=p.shape[:2]; yy,xx=np.mgrid[0:PH,0:PW].astype(np.float32); u,w_=(xx+.5)*W/PW-.5,(yy+.5)*H/PH-.5; d=[cv2.remap(grid[:,c].reshape(GH,GW).astype(np.float32),u/C,w_/C,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE) for c in(0,1)]; o=cv2.remap(p,xx+d[0]*PW/W,yy+d[1]*PH/H,cv2.INTER_LANCZOS4,borderMode=cv2.BORDER_REFLECT_101)
show=[]
for im in(q,cv2.resize(o,(W,H),interpolation=cv2.INTER_AREA)): im=im.copy(); im[mid]=(0,255,0); show.append(im)
show[1]=(show[1]*(.45+.55*trust[...,None])).astype(np.uint8); cv2.imwrite(R+f'out/_snap_{v}.jpg',np.hstack(show),[1,90])
if '--write' in sys.argv:
    if not os.path.exists(raw): cv2.imwrite(raw,p)
    cv2.imwrite(R+f'up/{v}.png',o); cv2.imwrite(R+f'up/{v}_trust.png',np.clip(trust*255,0,255).astype(np.uint8))
