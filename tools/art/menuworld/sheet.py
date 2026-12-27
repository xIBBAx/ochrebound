# sheet.py : pieces that lie side by side on the page as one sheet (reroom.py, 'sheet'): whose every texel is and where in the world, and round the whole a margin that repeats the sheet's own nearest paint.
#   (Texels in eye.py gives every piece a margin of its own: between neighbours that drew the last column of the one over the first of the other, and leaves were cut along the joint.)
from eye import *
class Sheet:
    def __init__(s,pg,q,k,grow=4):
        s.k=k; sh=q['sheet']; idx=np.flatnonzero(sh==k); wh=np.array([pg.W,pg.H]); uv=q['uv'].astype(np.float64)*wh-.5; v=q['v'].astype(np.float64); x0,y0=np.floor(uv[idx].min(0)).astype(int)-grow; x1,y1=np.ceil(uv[idx].max(0)).astype(int)+grow+1; s.sl=(slice(y0,y1),slice(x0,x1)); h,w=y1-y0,x1-x0; s.isles=np.unique(q['island'][idx]); s.own=np.zeros((h,w),bool); at=np.zeros((h,w),int)
        T=q['tri'][(sh[q['tri']]==k).all(1)]; yy,xx=np.mgrid[y0:y1,x0:x1].astype(np.float64); s.X=np.zeros((h,w,3)); s.N=np.zeros((h,w,3))
        for j,i in enumerate(s.isles):
            m=np.zeros((h,w),np.uint8)
            for t in T[q['island'][T[:,0]]==i]: cv2.fillConvexPoly(m,np.round((uv[t]-[x0,y0])*256).astype(np.int32),1,shift=8)
            m=(m>0)&~s.own; at[m]=j; s.own|=m
        _,lb=cv2.distanceTransformWithLabels((~s.own).astype(np.uint8),cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); o=np.flatnonzero(s.own.ravel()); of=np.zeros(lb.max()+1,int); of[lb.ravel()[o]]=o; s.near=of[lb]; at=at.ravel()[s.near]
        for j,i in enumerate(s.isles):
            e=idx[q['island'][idx]==i]; M,*_=np.linalg.lstsq(np.c_[uv[e],np.ones(len(e))],v[e],rcond=None); m=at==j; s.X[m]=np.c_[xx[m],yy[m],np.ones(m.sum())]@M; s.N[m]=q['n'][e[0]]
    def margin(s,A): a=A[s.sl]; A[s.sl]=a.reshape(-1,a.shape[-1])[s.near]           # (a whole new array: read before it is written)
