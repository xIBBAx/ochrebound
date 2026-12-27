# page.py : the page at a quarter of its size as places in the world: for every texel the point it stands for, the way it faces (towards the air the eyes are in), its island. grey/light_page.npz
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
from embreex import rtcore_scene as rs
from embreex.mesh_construction import TriangleMesh
Q=4
def solid(q=None):
    q=q or np.load(R+'grey/shell.npz'); T=q['v'][q['tri']].astype(np.float32); s=rs.EmbreeScene(); TriangleMesh(s,T.reshape(-1,3,3)); return s,T
def build():
    q=np.load(R+'grey/shell.npz'); v,uv,nr,isl,tri=q['v'].astype(np.float64),q['uv'].astype(np.float64),q['n'].astype(np.float64),q['island'],q['tri']; W,H=int(q['size']),int(q['height']); w,h=W//Q,H//Q; K=int(isl.max())+1
    order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(K+1)); s,T=solid(q); eyes=q['eyes'].astype(np.float32); mt=np.zeros(K,int); mt[isl[tri[:,0]]]=q['mat']; g=np.zeros(K,int); g[isl[tri[:,0]]]=q['group']; mats=[str(m) for m in q['mats']]
    I=np.full((h,w),-1,np.int32); P=np.zeros((h,w,3),np.float32); Nn=np.zeros((K,3),np.float32); U=uv*[w,h]-.5; own=np.zeros((h,w),np.uint8)
    for t in tri: cv2.fillConvexPoly(I,np.round(U[t]*16).astype(np.int32),int(isl[t[0]]),cv2.LINE_8,4)
    own[I>=0]=1; near=I.copy()
    for _ in range(2):                                                    # two texels past every island: the gutter the bilinear tap and the smaller sizes reach into
        d=cv2.dilate((near+1).astype(np.float32),np.ones((3,3),np.uint8)).astype(np.int32)-1; near=np.where(near<0,d,near)
    yy,xx=np.mgrid[0:h,0:w]; rng=np.random.default_rng(1); flip=0
    for i in range(K):
        idx=order[st[i]:st[i+1]]
        if len(idx)<3: continue
        a=U[idx]; M,*_=np.linalg.lstsq(np.c_[a,np.ones(len(a))],v[idx],rcond=None); lo,hi=a.min(0),a.max(0); x0,y0=np.maximum(np.floor(lo).astype(int)-3,0); x1,y1=np.minimum(np.ceil(hi).astype(int)+4,[w,h]); sl=(slice(y0,y1),slice(x0,x1)); m=near[sl]==i
        if not m.any(): continue
        inn=np.minimum(.35,(hi-lo)/2*.5); X=np.clip(xx[sl][m],lo[0]+inn[0],hi[0]-inn[0]); Y=np.clip(yy[sl][m],lo[1]+inn[1],hi[1]-inn[1]); p=np.c_[X,Y,np.ones(len(X))]@M; P[sl][m]=p
        n=nr[idx[0]]; n=n/max(np.linalg.norm(n),1e-9); k=rng.integers(0,len(p),24); c=p[k].astype(np.float32); see=[]
        for sg in(1.,-1.):
            o=c+n.astype(np.float32)*sg*3e-3; O=np.repeat(o,len(eyes),0); D=np.tile(eyes,(len(o),1))-O; L=np.linalg.norm(D,axis=1); f=(D@n.astype(np.float32))*sg>0; hit=np.ones(len(O),bool)
            if f.any(): r=s.run(O[f],(D[f]/L[f,None]).astype(np.float32),dists=(L[f]-.02).astype(np.float32),query='OCCLUDED'); hit[f]=r!=-1
            see.append((~hit).sum())
        sg=1. if see[0]>=see[1] and see[0]>0 else -1. if see[1]>0 else 0.
        if sg==0.:                                                       # nobody sees it: the side with more air
            oc=[]
            for q_ in(1.,-1.): D=rng.normal(0,1,(len(c)*8,3)).astype(np.float32); D/=np.linalg.norm(D,axis=1)[:,None]; D*=np.where(D@(n*q_)<0,-1,1)[:,None]; r=s.run(np.repeat(c+n.astype(np.float32)*q_*3e-3,8,0),D.astype(np.float32),query='DISTANCE'); oc.append(np.minimum(r,5).mean())
            sg=1. if oc[0]>=oc[1] else -1.
        flip+=sg<0; Nn[i]=n*sg
    np.savez_compressed(R+'grey/light_page.npz',P=P,I=near,own=own,N=Nn,mat=mt,group=g,mats=np.array(mats)); print('texels',int(own.sum()),'with gutter',int((near>=0).sum()),'islands',K,'turned round',flip)
if __name__=='__main__': import time; t=time.time(); build(); print(round(time.time()-t,1),'s')
