# eye.py : what the late paint steps share (after.py runs them): the solid as a painting saw it, to the pixel, and texels in metres
from plane import *
class Eye:
    """a painting and the solid it was painted over: for each of its pixels the depth and the piece (island) that shows there"""
    def __init__(s,name,pg,q,picture=None,groups=(0,),box=None,wh=(3840,2160)):
        s.V=V=View(name); s.w,s.h=w,h=wh; s.im=cv2.imread(R+(picture or f'up/{name}.png')).astype(np.float32) if picture is not False else None; s.Z=np.full((h,w),1e9,np.float32); s.I=np.full((h,w),-1,np.int32); t=q['tri']; ok=np.isin(q['group'],groups); P=(q['v'][t].astype(np.float64)-V.e)@V.B
        if box is not None: a,b=np.array(box[0]),np.array(box[1]); W=q['v'][t]; ok&=((W.max(1)>a)&(W.min(1)<b)).all(1)
        X,Y=((np.arange(w)+.5)/w*2-1)*V.t*V.ar,(1-(np.arange(h)+.5)/h*2)*V.t
        for i in np.flatnonzero(ok&(P[...,2].max(1)>.03)):
            p=P[i]; n=np.cross(p[1]-p[0],p[2]-p[0]); c=n@p[0]
            if abs(c)<1e-12: continue
            r=[u if u[2]>.03 else None for u in p]+[u+(v-u)*(.0301-u[2])/(v[2]-u[2]) for u,v in zip(p,np.roll(p,-1,0)) if (u[2]>.03)!=(v[2]>.03)]; r=np.array([u for u in r if u is not None])      # cut at the eye's own plane
            x=(r[:,0]/r[:,2]/V.t/V.ar+1)*w/2; y=(1-r[:,1]/r[:,2]/V.t)*h/2; x0,x1,y0,y1=int(np.clip(x.min()-1,0,w)),int(np.clip(x.max()+2,0,w)),int(np.clip(y.min()-1,0,h)),int(np.clip(y.max()+2,0,h))
            if x1<=x0 or y1<=y0: continue
            D=np.stack(np.broadcast_arrays(X[None,x0:x1],Y[y0:y1,None],1.),-1); m=np.ones(D.shape[:2],bool)
            for k in range(3): e=np.cross(p[k],p[(k+1)%3]); g=D@e; m&=(g*np.sign(e@p[(k+2)%3])>=-1e-9)
            z=c/np.where(np.abs(D@n)<1e-12,1e-12,D@n); m&=(z>.03)&(z<s.Z[y0:y1,x0:x1]); s.Z[y0:y1,x0:x1][m]=z[m]; s.I[y0:y1,x0:x1][m]=pg.isl[t[i,0]]
    def at(s,X):
        """for world points: picture position (pixels), depth, and whether this very point is what the picture shows"""
        u,v,z=s.V.project(X); x,y=u*s.w-.5,v*s.h-.5; i,j=np.clip(np.round(x),0,s.w-1).astype(int),np.clip(np.round(y),0,s.h-1).astype(int); ok=(z>.03)&(u>0)&(u<1)&(v>0)&(v<1); best=np.full(z.shape,1e9)
        for a,b in((0,0),(1,0),(-1,0),(0,1),(0,-1)): best=np.minimum(best,np.abs(s.Z[np.clip(j+b,0,s.h-1),np.clip(i+a,0,s.w-1)]-z))
        return x,y,z,ok&(best<.0012*z+.0008)
    def read(s,x,y,img=None,interp=cv2.INTER_CUBIC): return look(s.im if img is None else img,x*(1 if img is None else img.shape[1]/s.w),y*(1 if img is None else img.shape[0]/s.h),interp)
def look(img,x,y,interp=cv2.INTER_CUBIC):
    sh=x.shape; x,y=np.atleast_2d(x).astype(np.float32),np.atleast_2d(y).astype(np.float32); return cv2.remap(img,x,y,interp,borderMode=cv2.BORDER_REPLICATE).reshape(sh+img.shape[2:])
class Texels:
    """one island of the page: its box of texels, the place of each in the world, and which of them are its own"""
    def __init__(s,pg,i,grow=3):
        idx=pg.order[pg.st[i]:pg.st[i+1]]; s.i=i; s.U=U=pg.uv[idx].astype(np.float64)*[pg.W,pg.H]-.5; s.P=P=pg.v[idx].astype(np.float64); s.n=pg.n[idx[0]]; s.mat=pg.ms[pg.tm[i]]; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-grow,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+grow+1,[pg.W,pg.H]); s.sl=(slice(y0,y1),slice(x0,x1))
        yy,xx=np.mgrid[y0:y1,x0:x1]; xx=np.clip(xx,U[:,0].min(),U[:,0].max()); yy=np.clip(yy,U[:,1].min(),U[:,1].max()); s.X=np.stack([xx,yy,np.ones_like(xx)],-1)@M; s.dens=1/max(np.sqrt(np.linalg.norm(M[0])*np.linalg.norm(M[1])),1e-9)
def bounds(pg,i): P=pg.v[pg.order[pg.st[i]:pg.st[i+1]]]; return P.min(0),P.max(0)
def inside(pg,lo,hi,mats=None,group=0):                                   # the islands that lie wholly in a box
    o=[]
    for i in range(pg.isl.max()+1):
        if pg.st[i+1]-pg.st[i]<3 or pg.tg[i]!=group or (mats and pg.ms[pg.tm[i]] not in mats): continue
        a,b=bounds(pg,i)
        if (a>=np.array(lo)-1e-3).all() and (b<=np.array(hi)+1e-3).all(): o.append(i)
    return o
def pushpull(img,w):                                                      # fill what is not known from what is, coarse to fine
    H,W=w.shape
    if min(H,W)<=2: return np.broadcast_to((img*w[...,None]).sum((0,1))/max(w.sum(),1e-6),img.shape).astype(np.float32)
    h,k=(H+1)//2,(W+1)//2; a=cv2.resize(img*w[...,None],(k,h),interpolation=cv2.INTER_AREA); b=cv2.resize(w,(k,h),interpolation=cv2.INTER_AREA); c=(a/np.maximum(b,1e-6)[...,None]).reshape(h,k,-1)
    lo=pushpull(c,np.minimum(b*2,1)); up=cv2.resize(lo,(W,H),interpolation=cv2.INTER_LINEAR).reshape(img.shape); return (img*w[...,None]+up*(1-w[...,None])).astype(np.float32)
def lay(A,T,new,w=None):                                                  # onto the page
    a=A[T.sl].astype(np.float32); w=np.ones(new.shape[:2],np.float32) if w is None else w; A[T.sl]=np.clip(a*(1-w[...,None])+new*w[...,None]+.5,0,255).astype(np.uint8)
