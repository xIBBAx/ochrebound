# eastsee.py : the street's far end drawn by hand, from any eye. raster(polys, eye, yaw, pitch, fov, w, h) -> depth, which polygon
from lib import *; import pickle
class Eye(View):
    def __init__(s,eye,yaw,pitch,fov,ar=16/9): n=dict(eye=eye,yaw=yaw,pitch=pitch,fov=fov,ar=ar); s.name='eye'; s.e=np.array(eye,np.float64); s.B=basis(n); s.t=np.tan(np.radians(fov)/2); s.ar=ar
def raster(polys,V,w,h,near=.05,cull=True):
    """nearest polygon at every pixel: planes, so depth is exact"""
    Z=np.full((h,w),1e9,np.float32); I=np.full((h,w),-1,np.int32); fx=w/2/(V.t*V.ar); fy=h/2/V.t
    for k,(P,n) in enumerate(polys):
        n=n/np.linalg.norm(n)
        if cull and (V.e-P[0])@n<=0: continue
        d=(P-V.e)@V.B; o=[]
        for i in range(len(d)):
            a,b=d[i],d[(i+1)%len(d)]
            if a[2]>near: o.append(a)
            if (a[2]>near)!=(b[2]>near): t=(near-a[2])/(b[2]-a[2]); o.append(a+(b-a)*t)
        if len(o)<3: continue
        o=np.array(o); q=np.c_[w/2+o[:,0]/o[:,2]*fx,h/2-o[:,1]/o[:,2]*fy]
        if q[:,0].max()<0 or q[:,1].max()<0 or q[:,0].min()>w or q[:,1].min()>h: continue
        q=np.clip(q,-3e4,3e4); x0,y0=np.maximum(np.floor(q.min(0)).astype(int),0); x1,y1=np.minimum(np.ceil(q.max(0)).astype(int)+1,[w,h])
        if x1<=x0 or y1<=y0: continue
        m=np.zeros((y1-y0,x1-x0),np.uint8); cv2.fillConvexPoly(m,np.round((q-[x0,y0]-.5)*16).astype(np.int32),1,cv2.LINE_8,4)
        nc=n@V.B; c=nc@((P[0]-V.e)@V.B); xs=(np.arange(x0,x1)+.5-w/2)/fx; ys=-(np.arange(y0,y1)+.5-h/2)/fy; den=nc[0]*xs[None]+nc[1]*ys[:,None]+nc[2]; z=c/np.where(np.abs(den)<1e-9,1e-9,den)
        s=(m>0)&(z>near)&(z<Z[y0:y1,x0:x1]-1e-4); Z[y0:y1,x0:x1][s]=z[s]; I[y0:y1,x0:x1][s]=k
    return Z,I
def draw(V,w,h,npz='out/_east.npz',sheet='out/east.png',bg=None):
    """the east block with its present paint, as the engine lays it (no light): bgr float, depth, triangle"""
    q=np.load(R+npz); v,p,t,n=q['v'].astype(float),q['p'].astype(float),q['t'].reshape(-1,3),q['n'].astype(float); S=cv2.imread(R+sheet,-1).astype(np.float32); J=json.load(open(R+'out/east.json')); X0,Y0,W4,H4=J['crop']; E1=Eye(J['eye']['eye'],J['eye']['yaw'],J['eye']['pitch'],J['eye']['fov'])
    T=[(v[i],n[i[0]]) for i in t]; Z,I=raster(T,V,w,h); out=np.zeros((h,w,3),np.float32) if bg is None else bg.astype(np.float32).copy(); ys,xs=np.nonzero(I>=0); P=V.e+V.rays(w,h)[ys,xs]*Z[ys,xs][:,None]; k=I[ys,xs]
    a=v[t[k,0]]; A=np.stack([v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]],-1); G=np.einsum('nij,njk->nik',np.linalg.pinv(np.einsum('nji,njk->nik',A,A)),A.transpose(0,2,1)); st=np.einsum('nij,nj->ni',G[k],P-a); B=np.stack([p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]]],-1); Q=p[t[k,0]]+np.einsum('nij,nj->ni',B[k],st)
    d=(Q-E1.e)@E1.B; sx=((d[:,0]/d[:,2]/E1.t/E1.ar+1)/2*3840-X0-.5).astype(np.float32); sy=((1-d[:,1]/d[:,2]/E1.t)/2*2160-Y0-.5).astype(np.float32); c=np.concatenate([cv2.remap(S,sx[i:i+30000][None],sy[i:i+30000][None],cv2.INTER_LINEAR)[0] for i in range(0,len(sx),30000)]); al=c[:,3:]/255 if S.shape[2]==4 else 1
    out[ys,xs]=out[ys,xs]*(1-al)+c[:,:3]*al; return out,Z,I,(sx,sy,ys,xs)
