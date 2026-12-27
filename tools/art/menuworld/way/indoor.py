# indoor.py : the ways off the film in the children's room. For many middle points of each way: how near the eye passes to anything, how much of the picture is masonry met closer than a metre,
# how much is seen edge on. (The first view stands 2.5 m before the film; the other four are the menu's own.)
import sys, itertools, multiprocessing as mp; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/way')
from page import *
import poses as Q
Q.P[0]=(1.9,3.93,-12.35,-90.,0.,47.38); N=Q.N; w,h=96,54; xx,yy=np.meshgrid((np.arange(w)+.5)/w*2-1,1-(np.arange(h)+.5)/h*2)
g=np.random.default_rng(1).normal(size=(500,3)); BALL=(g/np.linalg.norm(g,axis=1)[:,None]).astype(np.float32)
def init():
    global S,Nn,isl
    q=np.load(R+'grey/shell.npz'); S,T=solid(q); n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); Nn=n/np.maximum(np.linalg.norm(n,axis=1),1e-12)[:,None]; isl=q['island'][q['tri'][:,0]]
def way(p,q,B):
    o=[]; last=-1
    for t,e,l in Q.weights(p,q,1/400):
        if t<last+.05: continue
        last=t; x,a=Q.at(e,l,B); f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(Q.P[:,5]/2)))))); o.append((t,x,a,f))
        if l[q]>.985: break
    return o
def job(a):
    i,c=a; B={(0,i):tuple(np.array(c[:3])-(Q.P[0,:3]+Q.P[i,:3])/2)+tuple(c[3:])}; r=[]
    for p,q in((0,i),(i,0)):
        near=[]; edge=[]; clear=9.; length=0; was=None
        for t,x,an,f in way(p,q,B):
            D=basis(dict(yaw=an[0],pitch=an[1])); th=np.tan(np.radians(f)/2); d=np.stack([xx*th*16/9,yy*th,np.ones_like(xx)],-1).reshape(-1,3)@D.T; L=np.linalg.norm(d,axis=1); d=(d/L[:,None]).astype(np.float32)
            k=S.run(np.repeat(x[None].astype(np.float32),len(d),0),d,output=1); pr=k['primID'].astype(int); hit=pr>=0; tf=np.where(hit,k['tfar'],99.); m=Nn[pr]; film=isl[pr]==891; wall=np.abs(m[:,1])<.7
            near.append(100*((tf<1.05)&wall&~film&hit).mean()); co=np.abs((m*d).sum(1)); edge.append(100*((co<.1)&hit&(tf<3.2)&wall).mean())
            b=S.run(np.repeat(x[None].astype(np.float32),len(BALL),0),BALL,output=1); clear=min(clear,float(np.where(b['primID'].astype(int)>=0,b['tfar'],9.).min())); length+=0 if was is None else np.linalg.norm(x-was); was=x
        r+=[max(near),float(np.mean(near)),float(np.mean(edge)),clear,length]
    return a,r
if __name__=='__main__':
    C={}
    for i in range(1,5): C[i]=[(x,y,z,yw,0.) for x in(4.6,5.2,5.6,6.2,6.8,7.4) for y in(4.0,4.3) for z in(-10.9,-10.3,-9.7,-9.2) for yw in(-12.,0.,12.)]
    J=[(i,c) for i in C for c in C[i]]; init(); print(len(J),job(J[0]))
    with mp.Pool(11,init) as pool: O=pool.map(job,J,chunksize=4)
    now={1:(5.6,4.3,-9.2,0.,0.),2:(6.2,4.3,-9.9,0.,0.),3:(6.6,4.3,-9.7,0.,0.),4:(5.0,4.3,-10.3,0.,0.)}
    for i in C:
        K=[job((i,now[i]))]+[o for o in O if o[0][0]==i]; cost=lambda r:(r[0]+r[5])*.5+(r[1]+r[6])*2+(r[2]+r[7])*1+60*max(0,.55-min(r[3],r[8]))*4+(r[4]+r[9])*.8
        print('==',N[0],N[i],'(largest near % there, mean, edge on, nearest m, length; the same back)')
        for a,r in [K[0]]+sorted(K[1:],key=lambda o:cost(o[1]))[:7]: print(a[1],'cost %.1f'%cost(r),' '.join('%.2f'%v for v in r))
