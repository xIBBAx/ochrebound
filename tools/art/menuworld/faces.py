# faces.py : carry the finished node paintings onto the hub faces -> what is painted already, what is still clay
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
os.makedirs(R+'faces',exist_ok=True); DONE=[f for f in FACES if os.path.exists(R+f'paint/{f}.png')]; SRC=NODES+DONE; VW={v:View(v) for v in SRC}; IM={v:cv2.imread(R+f'paint/{v}.png').astype(np.float32) for v in SRC}
MS={}
for v in SRC:                                                          # soft trust: away from silhouettes and from the frame
    L=VW[v].layers(); MS[v]={}
    for k in('near','ext','far'):
        H_,W_=L[k].shape; m=np.zeros((H_+2,W_+2),np.uint8); m[1:-1,1:-1]=L[k]&(True if v in NODES else cv2.resize(cv2.imread(R+f'paint/{v}_ok.png',0),(W_,H_),interpolation=cv2.INTER_AREA)>250); d=cv2.distanceTransform(m,cv2.DIST_L2,5)[1:-1,1:-1]; MS[v][k]=np.clip((d-3)/6,0,1).astype(np.float32)
        z=VW[v].depth()[k]; e=(np.abs(cv2.Laplacian(np.where(z>1e5,1e4,z),cv2.CV_32F))>.06*np.minimum(z,1e4)).astype(np.uint8); d=cv2.distanceTransform(1-e,cv2.DIST_L2,5); MS[v][k]*=np.clip((d-2)/4,0,1)
        if v=='story' and k=='near': MS[v][k]*=~(VW[v].points(np.where(z>1e5,1e4,z))[...,0]>12.3)       # a column it paints past its own pier
def gather(P,n,layer):
    num=np.zeros(P.shape[:-1]+(3,),np.float32); den=np.zeros(P.shape[:-1],np.float32); best=np.zeros_like(den)
    for v in SRC:
        w=VW[v]; u,vv,z,ok=visible(w,layer,P)
        a=np.where(ok,sample(MS[v][layer],u,vv),0); q=quality(w,P,n) if n is not None else np.ones_like(a)/w.t
        W=(a*np.maximum(q,1e-4)**4*(1 if v in NODES else .03)).astype(np.float32); num+=W[...,None]*sample(IM[v],u,vv,cv2.INTER_CUBIC); den+=W; best=np.maximum(best,a)
    return num/np.maximum(den,1e-20)[...,None],best
if __name__=='__main__':
    tot=0
    for f in [x for x in FACES if x not in DONE]:
        F=View(f); z=F.depth(); L=F.layers(); h,w=z['near'].shape; S=1254; c=cv2.imread(R+f'cond/{f}.png').astype(np.float32); out=c.copy(); cov=np.zeros((h,w),np.float32)
        for k in('near','ext','far'):
            d=z[k]; m=L[k]&(d<1e6)|(L[k]&(k=='far'))
            d=np.where(d>1e6,2000.,d); P=F.points(d); g=np.stack([np.gradient(P,axis=1),np.gradient(P,axis=0)],0); n=np.cross(g[0],g[1]); n/=np.linalg.norm(n,axis=-1,keepdims=True)+1e-12
            if k=='far':                                                 # sky: any eye agrees, compare by the painted far mask
                num=np.zeros_like(out); den=np.zeros((h,w),np.float32); bb=den.copy()
                for v in SRC:
                    V=VW[v]; u,vv,zz=V.project(P); ok=(zz>.02)&(u>0)&(u<1)&(vv>0)&(vv<1); a=np.where(ok,sample(MS[v]['far'],u,vv),0).astype(np.float32)*(1 if v in NODES else .05); num+=a[...,None]*sample(IM[v],u,vv,cv2.INTER_CUBIC); den+=a; bb=np.maximum(bb,np.minimum(a*(1 if v in NODES else 20),1))
                col,a=num/np.maximum(den,1e-9)[...,None],bb
            else: col,a=gather(P,n,k)
            a=np.where(m,a,0); out=out*(1-a[...,None])+col*a[...,None]; cov=np.maximum(cov,a)
        cov=np.where(L['live'],1,cov); cv2.imwrite(R+f'faces/{f}_part.png',np.clip(out+.5,0,255).astype(np.uint8)); cv2.imwrite(R+f'faces/{f}_mask.png',(cov*255).astype(np.uint8)); print(f,'painted or live %.0f%%'%(cov.mean()*100))
    s=[cv2.resize(cv2.imread(R+(f'paint/{f}.png' if f in DONE else f'faces/{f}_part.png')),(640,640),interpolation=cv2.INTER_AREA) for f in FACES]; cv2.imwrite('/tmp/faces.jpg',np.vstack([np.hstack(s[:3]),np.hstack(s[3:])]))
