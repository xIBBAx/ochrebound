# pagewall.py : what the page keeps for a flat piece, laid out in a wall's own picture (metres on the wall -> px)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
from kit import *
_q=None
def _load():
    global _q
    if _q is None:
        q=np.load(R+'grey/shell.npz'); _q=dict(isl=q['island'][q['tri'][:,0]],tri=q['tri'],v=q['v'].astype(float),uv=q['uv'].astype(float)*[int(q['size']),int(q['height'])],page=q['page'],SH=int(q['height'])*2//3,P=[cv2.imread(R+'out/surfaces.png').astype(np.float32),cv2.imread(R+'out/street.png').astype(np.float32)])
    return _q
def fit(i):
    """piece i: the least squares map from the world to the pixels of its page"""
    q=_load(); t=q['tri'][q['isl']==i]; idx=np.unique(t); P=q['v'][idx]; U=q['uv'][idx]; pg=int(q['page'][np.flatnonzero(q['isl']==i)[0]]); M,*_=np.linalg.lstsq(np.c_[P,np.ones(len(P))],U,rcond=None); return M,pg,P.min(0),P.max(0)
def onto(W,ids,tol=.004,img=None):
    """the page's paint of these pieces on the wall W -> picture, where there is any"""
    q=_load(); yy,xx=np.mgrid[0:W.h,0:W.w]; X=W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.).reshape(W.h,W.w,3); o=np.zeros((W.h,W.w,3),np.float32); ok=np.zeros((W.h,W.w),bool); ax=np.argmax(np.abs(W.N))
    for i in ids:
        M,pg,lo,hi=fit(i); a=[k for k in range(3) if k!=ax]; m=np.all([(X[...,k]>=lo[k]-tol)&(X[...,k]<=hi[k]+tol) for k in a],0)
        if not m.any(): continue
        u=X@M[:3]+M[3]; u[...,1]-=q['SH'] if pg else 0; pic=q['P'][pg] if img is None else img[pg]; c=cv2.remap(pic,(u[...,0]-.5).astype(np.float32),(u[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); o[m]=c[m]; ok|=m
    return o,ok
