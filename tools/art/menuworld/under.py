# under.py (after surfaces.py) : the Options painting shows a strip of nothing in particular below the ledge's front edge. What is really there is the
#   edge itself and, a storey of wall further down, the loggia's floor: both are drawn there from the page, so the painting tells the truth to its
#   last row and nothing brown is thrown on the tiles when the eye leaves.
# in: up/options.png out/surfaces.png grey/shell.npz   out: out/options.png, out/_under.jpg
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from plane import *
P=cv2.imread(R+'up/options.png').astype(np.float32); H,W=P.shape[:2]; V=View('options'); pg=Page(); S=cv2.imread(R+'out/_a_lit.png'); q=np.load(R+'grey/shell.npz'); tri=q['tri']; ti=pg.isl[tri[:,0]]
Z=np.full((H,W),1e9,np.float32); C=np.zeros((H,W,3),np.float32); K=np.zeros((H,W),bool); r=V.rays(W,H).astype(np.float32); y0=int(.80*H)
# the chip in the ledge's rim is painted half on the top and half on the edge: the top goes on without it
a=P[1926:1998,742:912].copy(); b=P[1926+20:1998+20,742+190:912+190]; w=cv2.GaussianBlur(np.pad(np.ones((50,130),np.float32),((11,11),(20,20))),(0,0),5)[...,None]; P[1926:1998,742:912]=a*(1-w)+b*w
for i in range(pg.isl.max()+1):
    if pg.tg[i] or pg.st[i+1]-pg.st[i]<3: continue
    idx=pg.order[pg.st[i]:pg.st[i+1]]; X=pg.v[idx].astype(np.float64); u,v_,z=V.project(X)
    if (z<=.05).any() or u.max()<0 or u.min()>1 or v_.min()>1 or v_.max()*H<y0: continue
    n=pg.n[idx[0]].astype(np.float64); M,*_=np.linalg.lstsq(np.c_[X,np.ones(len(X))],pg.uv[idx]*[pg.W,pg.H]-.5,rcond=None); m=np.zeros((H,W),np.uint8)
    for t in tri[ti==i]: a_,b_,c_=V.project(pg.v[t].astype(np.float64)); cv2.fillConvexPoly(m,np.round(np.c_[a_*W-.5,b_*H-.5]*16).astype(np.int32),1,shift=4)
    ys,xs=np.nonzero(m[y0:]); ys+=y0
    if not len(ys): continue
    d=r[ys,xs]; t_=((X[0]-V.e)@n)/np.where(np.abs(d@n)<1e-9,1e-9,d@n); ok=(t_>0)&(t_<Z[ys,xs]-1e-4); ys,xs,t_=ys[ok],xs[ok],t_[ok]
    if not len(ys): continue
    pt=V.e+d[ok]*t_[:,None]; o=np.c_[pt,np.ones(len(pt))]@M; Z[ys,xs]=t_; low=pt[:,1].max()<3.0499 and pt[:,2].max()<-8.0; K[ys,xs]=low
    if low: C[ys,xs]=np.concatenate([cv2.remap(S,o[j:j+30000,0].astype(np.float32)[None],o[j:j+30000,1].astype(np.float32)[None],cv2.INTER_LINEAR)[0] for j in range(0,len(o),30000)])
k=cv2.GaussianBlur(K.astype(np.float32),(0,0),1.0)[...,None]; C[~K]=P[~K]; o=P*(1-k)+C*k; print('below the ledge: %.1f%% of the painting'%(100*K.mean())); cv2.imwrite(R+'out/options.png',np.clip(o+.5,0,255).astype(np.uint8)); cv2.imwrite(R+'out/_under.jpg',np.hstack([cv2.imread(R+'up/options.png')[1700:,:1900],o[1700:,:1900]]).astype(np.uint8),[1,92])
