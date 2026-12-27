# holes.py : is everything built? Along every turn, rays through the whole picture: whatever is met from behind is the inside of something that has no other side.
#   blender -b --factory-startup -P blender/holes.py -- [along ...]     out: grey/holes.txt
import sys,os,math,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R='/mnt/d/ochrebound-handoff/menu360/'; q=np.load(R+'grey/shell_cut.npz'); v,n,t,g,isl,mt=[q[k] for k in('v','n','tri','group','island','mat')]; ms=np.array([str(x) for x in q['mats']])
c=v[t].mean(1); tm=ms[mt]; lo=lambda a,b:((c>np.array(a))&(c<np.array(b))).all(1)
hang=(g==0)&(lo((13.35,2.70,-7.72),(15.26,3.70,-7.0))&np.isin(tm,('cloth','wood'))|lo((13.28,3.58,-7.72),(13.60,4.22,-7.26))&np.isin(tm,('dark','brass'))|lo((28.9,4.65,-8.2),(34.1,4.90,-7.7))&(tm=='stone')|lo((12.70,-1.02,-7.70),(18.60,-.28,-7.60))&(tm=='stone')); keep=(g<2)&~hang&(tm!='card'); T=t[keep]; I=isl[T[:,0]]; NN=n[T[:,0]]
bv=BVHTree.FromPolygons([tuple(p) for p in v],[tuple(x) for x in T],epsilon=0.0); W,H=160,90; cnt={}; tot=0
for line in open(R+'grey/ways.txt'):
    p=line.split(); a,b=p[:2]; s,x,y,z,yaw,pit,fov=[float(k) for k in p[2:]]; yw,pt=math.radians(yaw),math.radians(pit)
    B=np.array([[math.cos(yw),0,math.sin(yw)],[0,1,0],[-math.sin(yw),0,math.cos(yw)]])@np.array([[1,0,0],[0,math.cos(pt),-math.sin(pt)],[0,math.sin(pt),math.cos(pt)]]); th=math.tan(math.radians(fov)/2); e=Vector((x,y,z))
    X,Y=np.meshgrid(((np.arange(W)+.5)/W*2-1)*th*16/9,(1-(np.arange(H)+.5)/H*2)*th); D=np.stack([X,Y,np.ones_like(X)],-1)@B.T
    for j in range(H):
        for i in range(W):
            h=bv.ray_cast(e,Vector(D[j,i]))
            if h[0] is None: continue
            k=h[2]; tot+=1
            m=int(float(NN[k]@D[j,i])<0); r=cnt.setdefault(int(I[k]),[[0,None],[0,None]])[m]; r[0]+=1; w_=abs(i-W/2)+abs(j-H/2)
            if r[1] is None or w_<r[1][0]: r[1]=(w_,a,b,s,int((i+.5)*12),int((j+.5)*12),[round(float(w),2) for w in h[0]],round(h[3],2))
# a face of something solid is only ever seen from one side
L=[]
for k,r in sorted(cnt.items(),key=lambda r:-min(r[1][0][0],r[1][1][0])):
    if min(r[0][0],r[1][0])==0: continue
    f=I==k; P=v[T[f]].reshape(-1,3); w=r[0] if r[0][0]<r[1][0] else r[1]; L.append(f'{k} {ms[mt[keep][f][0]]} n {NN[f][0].round(1)} {P.min(0).round(2)} {P.max(0).round(2)} rays {r[0][0]} / {r[1][0]} e.g. {w[1][1:]}')
open(R+'grey/holes.txt','w').write('\n'.join(L)); print('rays that met something',tot,'faces seen from both sides',len(L)); print('\n'.join(L[:70]))
