# plane.py : every piece of the shell that lies in one flat place, read from the page as one picture and written back to it
from lib import *
class Page:
    def __init__(s):
        q=np.load(R+'grey/shell.npz'); s.W=int(q['size']); s.H=int(q['height']); s.v,s.uv,s.n,t,s.isl,mt,g=[q[k] for k in('v','uv','n','tri','island','mat','group')]; s.ms=[str(x) for x in q['mats']]
        s.order=np.argsort(s.isl,kind='stable'); s.st=np.searchsorted(s.isl[s.order],np.arange(s.isl.max()+2)); s.tm=np.zeros(s.isl.max()+1,int); s.tm[s.isl[t[:,0]]]=mt; s.tg=np.zeros_like(s.tm); s.tg[s.isl[t[:,0]]]=g
class Plane:                                                             # ax=val; a: along x (or z when ax is x); b: the other way, drawn upwards
    def __init__(s,pg,ax,val,a0,a1,b0,b1,PM,tol=.02,group=0,mats=None):
        s.pg=pg; s.ax=ax; s.val=val; s.PM=PM; s.k=(2,1) if ax==0 else (0,2) if ax==1 else (0,1); s.h,s.w=int(round((b1-b0)*PM)),int(round((a1-a0)*PM)); yy,xx=np.mgrid[0:s.h,0:s.w].astype(np.float32); s.A=a0+(xx+.5)/PM; s.B=b1-(yy+.5)/PM; s.a0,s.b1=a0,b1; s.L=[]
        for i in range(pg.isl.max()+1):
            idx=pg.order[pg.st[i]:pg.st[i+1]]
            if len(idx)<3 or pg.tg[i]!=group or abs(pg.n[idx[0]][ax])<.9 or (mats and pg.ms[pg.tm[i]] not in mats): continue
            P=pg.v[idx].astype(np.float64)
            if abs(P[:,ax].mean()-val)>tol or np.ptp(P[:,ax])>.03: continue
            p=P[:,s.k]
            if p[:,0].max()<=a0 or p[:,0].min()>=a1 or p[:,1].max()<=b0 or p[:,1].min()>=b1: continue
            s.L.append((i,p,pg.uv[idx]*[pg.W,pg.H]-.5))
    def read(s,img,near=False):
        out=np.zeros((s.h,s.w)+img.shape[2:],np.float32); s.on=np.zeros((s.h,s.w),bool)
        for i,p,U in s.L:
            a=(s.A>=p[:,0].min())&(s.A<=p[:,0].max())&(s.B>=p[:,1].min())&(s.B<=p[:,1].max())
            if not a.any(): continue
            K,*_=np.linalg.lstsq(np.c_[p,np.ones(len(p))],U,rcond=None); u=np.stack([s.A,s.B,np.ones_like(s.A)],-1)@K; o=cv2.remap(img,u[...,0].astype(np.float32),u[...,1].astype(np.float32),cv2.INTER_NEAREST if near else cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); out[a]=o[a]; s.on|=a
        return out
    def write(s,img,new,w,also=()):                                       # w: 0..1; also: (map, value) set where w says so
        LV=[np.dstack([new*w[...,None],w]).astype(np.float32)]
        for _ in range(3): LV.append(cv2.resize(LV[-1],None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
        for i,p,U in s.L:
            M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],p,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-3,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+4,[s.pg.W,s.pg.H]); uu,vv=np.meshgrid(np.arange(x0,x1),np.arange(y0,y1)); q=np.stack([np.clip(uu,U[:,0].min(),U[:,0].max()),np.clip(vv,U[:,1].min(),U[:,1].max()),np.ones(uu.shape)],-1)@M
            d=s.PM*np.sqrt(np.linalg.norm(M[0])*np.linalg.norm(M[1])); l=int(np.clip(round(np.log2(max(d,1e-6))),0,3)); T=LV[l]; f=.5**l; o=cv2.remap(T,((q[...,0]-s.a0)*s.PM*f-.5).astype(np.float32),((s.b1-q[...,1])*s.PM*f-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); tx=np.sqrt(np.linalg.norm(M[0])*np.linalg.norm(M[1])); beyond=np.maximum(np.maximum(s.a0-q[...,0],q[...,0]-(s.a0+s.w/s.PM)),np.maximum(q[...,1]-s.b1,(s.b1-s.h/s.PM)-q[...,1]))>1.2*tx; o=o*~beyond[...,None]; k=o[...,3:]; sl=(slice(y0,y1),slice(x0,x1))      # past the picture's own edge nothing is laid (its last row had been drawn out over all that lay beyond)
            if beyond.sum()>400 and (o[...,3]>.5).any(): print('  piece %d (%s) goes on past the picture: %.0f%% of it left as it was'%(i,s.pg.ms[s.pg.tm[i]],100*beyond.mean()))
            if k.max()<=.003: continue
            img[sl]=np.clip(img[sl]*(1-k)+o[...,:3]+.5,0,255).astype(np.uint8)
            for m,val in also: c=m[sl].copy(); c[k[...,0]>.02]=val; m[sl]=c
def seam(cost):                                                          # cheapest way from the left to the right through a cost (rows x columns): the row for each column
    c=cost.astype(np.float64).copy()
    for j in range(1,c.shape[1]): u=np.r_[1e18,c[:-1,j-1]]; d=np.r_[c[1:,j-1],1e18]; c[:,j]+=np.minimum(np.minimum(u,c[:,j-1]),d)
    r=np.zeros(c.shape[1],int); i=int(c[:,-1].argmin())
    for j in range(c.shape[1]-1,-1,-1):
        r[j]=i
        if j: lo=max(i-1,0); i=lo+int(c[lo:i+2,j-1].argmin())
    return r
