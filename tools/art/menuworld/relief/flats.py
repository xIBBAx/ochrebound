# flats.py : the loggia's own faces as pictures seen square on, straight from the page. flat(name, ids, px/m, O, U, V, N, x0, x1, y0, y1) -> Wall; near(axis, value, lo, hi) -> the pieces that lie in that plane there
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from kit import *; import pagewall as PW
_i=None
def info():
    global _i
    if _i is None: q=PW._load(); g=np.load(R+'grey/shell.npz')['group']; _i={int(i):PW.fit(int(i))[2:] for i in np.unique(q['isl'][g<2])}
    return _i
def near(ax,v,lo=(-99,-99,-99),hi=(99,99,99),t=.004): return [i for i,(a,b) in info().items() if abs(a[ax]-v)<t and abs(b[ax]-v)<t and all(k==ax or(b[k]>lo[k]+.001 and a[k]<hi[k]-.001) for k in range(3))]
def flat(name,ids,d,O,U,V,N,x0,x1,y0,y1): W=Wall(name,np.zeros((int(round((y1-y0)*d)),int(round((x1-x0)*d)),3),np.float32),d,x0,y1,O,U=U,V=V,N=N,group='loggia'); W.img,W.has=PW.onto(W,ids); W.img=W.img.astype(np.float32); W.clean=W.img.copy(); W.ids=ids; return W
def grid(W,f=1.,s=100,img=None):
    o=np.where(W.has[...,None],W.img if img is None else img,(200,0,200)).astype(np.uint8); o=cv2.resize(o,None,fx=f,fy=f,interpolation=cv2.INTER_AREA if f<1 else cv2.INTER_CUBIC)
    for j in range(0,W.h,s): cv2.putText(o,str(j),(2,int(j*f)+10),0,.4,(255,0,0),1); cv2.line(o,(0,int(j*f)),(8,int(j*f)),(255,0,0),1)
    for i in range(0,W.w,s): cv2.putText(o,str(i),(int(i*f),12),0,.4,(0,0,255),1); cv2.line(o,(int(i*f),14),(int(i*f),22),(0,0,255),1)
    return o
def side(L,out,q=93): h=max(k.shape[0] for k in L); cv2.imwrite(out,np.hstack([cv2.copyMakeBorder(k,0,h-k.shape[0],0,10,cv2.BORDER_CONSTANT,value=(60,60,60)) for k in L]),[1,q])
def outline(W,ids,tol=1e-3):
    """the pieces' own outline on the wall's picture (px), their arches with them: what replaces them ends exactly where they did"""
    q=PW._load(); ps=[]
    for i in ids:
        for t in q['tri'][q['isl']==i]:
            P=q['v'][t]; p=Polygon(np.stack([((P@W.U)-W.x0)*W.d,(W.y1-(P@W.V))*W.d],-1)); p=p if p.is_valid else p.buffer(0)
            if p.area>1e-3: ps.append(orient(p))
    u=unary_union([p.buffer(tol*W.d*.5,join_style='mitre') for p in ps]).buffer(-tol*W.d*.5,join_style='mitre'); return u
class Curve(Wall):
    """the underside of a round arch unrolled: across the picture its depth (z), up the picture the way along it from its left foot over the crown to its right foot. ids: its pieces in that order, None where there is none"""
    def __init__(s,name,cx,ids,d,cy=4.55,r=1.35,z0=-8.35,z1=-7.85,group='loggia'):
        n=len(ids); s.nk=n; a=np.linspace(np.pi,0,n+1); s.B=np.stack([cx+r*np.cos(a),cy+r*np.sin(a)],-1); s.C=np.stack([-np.cos(a),-np.sin(a)],-1); s.lk=2*r*np.sin(np.pi/2/n); Wall.__init__(s,name,np.zeros((int(round(n*s.lk*d)),int(round((z1-z0)*d)),3),np.float32),d,z0,n*s.lk,(0,0,0),U=(0,0,1),V=(0,1,0),N=(1,0,0),group=group); s.split=[(n-k)*s.lk*d for k in range(1,n)]; s.ids=ids; q=PW._load(); s.has=np.zeros((s.h,s.w),bool); yy,xx=np.mgrid[0:s.h,0:s.w]; X=s.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.).reshape(s.h,s.w,3); kk=np.clip(((s.y1-(yy+.5)/d)/s.lk).astype(int),0,n-1)
        for k,i in enumerate(ids):
            if i is None: continue
            M,pg,_,_=PW.fit(i); m=kk==k; u=X[m]@M[:3]+M[3]; u[:,1]-=q['SH'] if pg else 0; e=m.sum(); w_=int(m.any(0).sum()); u=u.reshape(-1,w_,2); s.img[m]=cv2.remap(q['P'][pg],(u[...,0]-.5).astype(np.float32),(u[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).reshape(-1,3); s.has|=m
        s.clean=s.img.copy()
    def world(s,P,off): q=s.m(P); t=np.clip(q[...,1]/s.lk,0,s.nk); k=np.clip(np.floor(t).astype(int),0,s.nk-1); f=(t-k)[...,None]; b=s.B[k]*(1-f)+s.B[k+1]*f; c=s.C[k]*(1-f)+s.C[k+1]*f; o=np.broadcast_to(np.asarray(off,float),q.shape[:-1])[...,None]; p=b+c*o; return np.concatenate([p,q[...,:1]],-1)
def seen_by(W,eye,border=(200,0,200)):
    """what that painting shows on this wall"""
    from view import Eye
    E=Eye(eye); F=cv2.imread(R+f'out/{eye}.png').astype(np.float32); yy,xx=np.mgrid[0:W.h,0:W.w]; p=E.at(W.world(np.stack([xx+.5,yy+.5],-1).reshape(-1,2).astype(float),0.)).reshape(W.h,W.w,3); return cv2.remap(F,(p[...,0]-.5).astype(np.float32),(p[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_CONSTANT,borderValue=border).clip(0,255)
_sc=None
def _shell():
    """the loggia as it stood, flat, for rays"""
    global _sc
    if _sc is None: import embreex.rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh; q=PW._load(); g=np.load(R+'grey/shell.npz')['group']; _sc=(q['v'][q['tri'][g<2]].astype(np.float32),q['isl'][g<2])
    return _sc
class Shown(Wall):
    """a window of a painting as a wall: what stands off it comes towards the painter's eye, so that he sees every leaf where he drew it. curtains: more faces (four corners each) things may hang on besides the walls themselves"""
    def __init__(s,name,eye,box,d,curtains=(),group='loggia',near_=14,soft=9.,far=60.):
        import embreex.rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh; from view import Eye
        x0,y0,x1,y1=box; s.E=Eye(eye); s.bx,s.by=x0,y0; F=cv2.imread(R+f'out/{eye}.png').astype(np.float32); Wall.__init__(s,name,F[y0:y1,x0:x1],d,0.,(y1-y0)/d,(0,0,0),group=group); T,isl=_shell(); T=np.concatenate([T]+[np.float32([[c[0],c[1],c[2]],[c[0],c[2],c[3]]]) for c in curtains]); S=rs.EmbreeScene(); TriangleMesh(S,T); yy,xx=np.mgrid[0:s.h,0:s.w]; r=s.ray(np.stack([xx+.5,yy+.5],-1).reshape(-1,2)); h=S.run(np.repeat(s.E.e[None],len(r),0).astype(np.float32),r.astype(np.float32),output=1); p=h['primID'].astype(int); t=np.minimum(np.where(p>=0,h['tfar'],60.),far).reshape(s.h,s.w).astype(np.float32); s.hit=np.where(p<0,-1,np.r_[isl,np.full(2*len(curtains),-2)][np.maximum(p,0)]).reshape(s.h,s.w); s.t=t; s.ts=G(cv2.erode(t,disc(near_)),soft)
    def ray(s,P): P=np.asarray(P,float); r=s.E.ray(P[...,0]+s.bx,P[...,1]+s.by); return r/np.linalg.norm(r,axis=-1)[...,None]
    def at(s,P,t=None): P=np.asarray(P,float); return s.ts[np.clip(P[...,1],0,s.h-1).astype(int),np.clip(P[...,0],0,s.w-1).astype(int)]
    def world(s,P,off):
        P=np.asarray(P,float); r=s.ray(P); o=np.broadcast_to(np.asarray(off,float),P.shape[:-1])
        if P.shape[0]==9: c=P[4]; rc=s.ray(c); t=s.at(c)/np.maximum(r@rc,.5)                     # one leaf: its card stands square to his eye
        else: t=s.at(P)
        return s.E.e+r*(t-o)[...,None]
