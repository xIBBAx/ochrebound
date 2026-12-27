# bake.py [rays] : the light of the turned world, traced on the solid itself, for every texel of the page (page.py). grey/light_bake.npz
#   ao    how much open air a place has close by (cosine weighted, near things count most)
#   sky   how much of the open sky it sees
#   sun   how much of the painted sun reaches it (a sun as broad as a hand at arm's length: soft edges, softer the further off the thing is)
#   env   the light that comes to it from everything round it, in the paint's own colours (the world lights itself with its own paint)
#   lamp  what each of the four lamps throws on it: direct, with soft shadows, and once more off the walls, floor and beams
import sys,time; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); from page import *
from multiprocessing import get_context
SUN=(np.radians(-22.),np.radians(45.)); SUNV=np.array([np.sin(SUN[0])*np.cos(SUN[1]),np.sin(SUN[1]),np.cos(SUN[0])*np.cos(SUN[1])],np.float32); REACH=1.7
# a lamp: a small ball (middle, radius) or the lit wall (lowest corner, two edges, the way it shines); how strong; how far it carries before the dark has it
LAMPS=[dict(at=(2.54,5.33,-13.38),r=.10,k=1.0,far=11.),dict(at=(-.655,2.80,-14.15),u=(0,0,3.6),v=(0,2.1,0),n=(1,0,0),k=1.0,far=16.),dict(at=(13.435,4.60,-7.18),r=.09,k=1.0,far=9.),dict(at=(8.7,5.15,-10.9),r=.16,k=1.0,far=9.)]
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def halton(n,b): i=np.arange(1,n+1); r=np.zeros(n); f=1./b; k=i.copy(); 
def r2(n): g=1.32471795724474602596; i=np.arange(n)+.5; return np.stack([(i/g)%1,(i/g/g)%1],1).astype(np.float32)
def frame(n):                                                             # Duff: two axes to every normal, without a jump but one
    s=np.where(n[:,2]>=0,1.,-1.).astype(np.float32); a=-1/(s+n[:,2]); b=n[:,0]*n[:,1]*a; return np.stack([1+s*n[:,0]**2*a,s*b,-s*n[:,0]],1),np.stack([b,s+n[:,1]**2*a,-n[:,1]],1)
G={}
def init():
    G['s'],_=solid()
def job(a):
    kind,ys,xs,seed,nr=a; s=G['s']; P,N_,I,PAINT,SKY,TM,LD=G0['P'],G0['N'],G0['I'],G0['paint'],G0['sky'],G0['tm'],G0['lamp']; rng=np.random.default_rng(seed); p=P[ys,xs]; n=N_[I[ys,xs]]; m=len(p); o0=p+n*3e-3; t_,b_=frame(n); out=[]
    if kind=='gather':
        ao=np.zeros(m,np.float32); sk=np.zeros(m,np.float32); env=np.zeros((m,3),np.float32); lb=np.zeros((m,4),np.float32); Q_=r2(nr); rot=rng.random((m,2)).astype(np.float32)
        for k in range(nr):
            u=(Q_[k]+rot)%1; r=np.sqrt(u[:,0]); ph=2*np.pi*u[:,1]; z=np.sqrt(np.maximum(1-u[:,0],0)); d=(t_*(r*np.cos(ph))[:,None]+b_*(r*np.sin(ph))[:,None]+n*z[:,None]).astype(np.float32)
            q=s.run(o0,d,output=1); pid=q['primID']; tf=q['tfar']; h=pid>=0; ao+=np.where(h,np.minimum(tf/REACH,1)**.8,1.); up=d[:,1]; sk+=~h
            c=np.zeros((m,3),np.float32); e=np.zeros((m,4),np.float32)
            if h.any():
                tr=TM[pid[h]]; uu,vv=q['u'][h][:,None],q['v'][h][:,None]; uv=tr[:,0]*(1-uu-vv)+tr[:,1]*uu+tr[:,2]*vv; j=np.clip(uv[:,0].astype(int),0,I.shape[1]-1); i=np.clip(uv[:,1].astype(int),0,I.shape[0]-1); c[h]=PAINT[i,j]; e[h]=LD[i,j]*PAINT[i,j].mean(-1,keepdims=True)*1.25
            mi=~h; c[mi]=SKY[0]*np.clip(up[mi],0,1)[:,None]+SKY[1]*(1-np.clip(up[mi],0,1))[:,None]; env+=c; lb+=e
        return kind,ys,xs,(ao/nr,sk/nr,env/nr,lb/nr)
    if kind=='sun':
        ns=nr; Q_=r2(ns); rot=rng.random((m,2)).astype(np.float32); a,b=frame(SUNV[None]); acc=np.zeros(m,np.float32); c=n@SUNV; f=c>.01
        for k in range(ns):
            u=(Q_[k]+rot)%1; r=.030*np.sqrt(u[:,0]); ph=2*np.pi*u[:,1]; d=SUNV+a*(r*np.cos(ph))[:,None]+b*(r*np.sin(ph))[:,None]; d=(d/np.linalg.norm(d,axis=1)[:,None]).astype(np.float32); acc[f]+=s.run(o0[f],d[f],query='OCCLUDED')==-1
        return kind,ys,xs,acc/ns
    if kind=='lamp':
        E=np.zeros((m,4),np.float32); Q_=r2(nr)
        for l,L in enumerate(LAMPS):
            rot=rng.random((m,2)).astype(np.float32); at=np.array(L['at'],np.float32)
            if 'r' in L:
                f=np.linalg.norm(at-p,axis=1)<L['far']
                if not f.any(): continue
                P_,O_,N0=p[f],o0[f],n[f]
                for k in range(nr):
                    u=(Q_[k]+rot[f])%1; z=1-2*u[:,0]; r=np.sqrt(np.maximum(1-z*z,0)); ph=2*np.pi*u[:,1]; q=at+L['r']*np.stack([r*np.cos(ph),z,r*np.sin(ph)],1); D=q-O_; R_=np.linalg.norm(D,axis=1); D/=R_[:,None]; c=(D*N0).sum(1); g=c>0; e=np.zeros(len(P_),np.float32)
                    if g.any(): v=s.run(O_[g],D[g].astype(np.float32),dists=np.maximum(R_[g]-.24-L['r'],.01).astype(np.float32),query='OCCLUDED')==-1; e[g]=v*c[g]/(R_[g]**2+.06)*np.clip(1-(R_[g]/L['far'])**4,0,1)**2
                    E[np.flatnonzero(f),l]+=e/nr
            else:
                U,V_,n0=[np.array(L[k_],np.float32) for k_ in('u','v','n')]; f=(p[:,0]>at[0]+.01)&(np.linalg.norm(at+U/2+V_/2-p,axis=1)<L['far']); area=np.linalg.norm(U)*np.linalg.norm(V_)
                if not f.any(): continue
                P_,O_,N0=p[f],o0[f],n[f]
                for k in range(nr):
                    u=(Q_[k]+rot[f])%1; q=at+U*u[:,:1]+V_*u[:,1:]+n0*.02; D=q-O_; R_=np.linalg.norm(D,axis=1); D/=R_[:,None]; c=(D*N0).sum(1); c2=-(D@n0); g=(c>0)&(c2>0); e=np.zeros(len(P_),np.float32)
                    if g.any(): v=s.run(O_[g],D[g].astype(np.float32),dists=np.maximum(R_[g]-.03,.01).astype(np.float32),query='OCCLUDED')==-1; e[g]=v*c[g]*c2[g]*area/np.pi/(R_[g]**2+.02)
                    E[np.flatnonzero(f),l]+=e/nr
        return kind,ys,xs,E
def blur_page(X,I,s=1.0,n=1):                                             # soft within an island only
    return X
G0={}
if __name__=='__main__':
    NR=int(sys.argv[1]) if len(sys.argv)>1 else 96; t0=time.time(); d=np.load(R+'grey/light_page.npz'); G0['P'],G0['I'],G0['N']=d['P'],d['I'],d['N']; h,w=G0['I'].shape; q=np.load(R+'grey/shell.npz')
    A=cv2.imread(R+'out/_a_done.png'); G0['paint']=lin(cv2.resize(A,(w,h),interpolation=cv2.INTER_AREA)[...,::-1].astype(np.float32)/255).astype(np.float32); G0['tm']=(q['uv'][q['tri']]*[w,h]).astype(np.float32)
    G0['sky']=lin(np.array([[.42,.60,.88],[.80,.86,.93]],np.float32)).astype(np.float32)          # overhead, at the horizon (the painted sky's own)
    G0['lamp']=np.zeros((h,w,4),np.float32); ys,xs=np.nonzero(G0['I']>=0); print('texels',len(ys),round(time.time()-t0,1),'s',flush=True); CH=60000
    def run(kind,nr):
        t=time.time(); jobs=[(kind,ys[i:i+CH],xs[i:i+CH],i,nr) for i in range(0,len(ys),CH)]; res=[]
        with get_context('fork').Pool(9,initializer=init) as pool:
            for r in pool.imap_unordered(job,jobs): res.append(r)
        print(kind,nr,round(time.time()-t,1),'s',flush=True); return res
    E=np.zeros((h,w,4),np.float32)
    for _,y,x,e in run('lamp',48): E[y,x]=e
    G0['lamp']=E; SV=np.zeros((h,w),np.float32)
    for _,y,x,e in run('sun',40): SV[y,x]=e
    ao=np.ones((h,w),np.float32); sk=np.zeros((h,w),np.float32); env=np.zeros((h,w,3),np.float32); lb=np.zeros((h,w,4),np.float32)
    for _,y,x,(a,b,c,e) in run('gather',NR): ao[y,x]=a; sk[y,x]=b; env[y,x]=c; lb[y,x]=e
    np.savez(R+'grey/light_bake.npz',ao=ao.astype(np.float16),sky=sk.astype(np.float16),sun=SV.astype(np.float16),env=env.astype(np.float16),lamp=E,lampb=lb); print('done',round(time.time()-t0,1),'s')
