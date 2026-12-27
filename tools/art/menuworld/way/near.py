# blender: share of each picture where the paint is met too close; nearest thing to the eye's way
import sys,math,json,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R='/mnt/d/ochrebound-handoff/menu360/'; q=np.load(R+'grey/shell_cut.npz'); v,n,t,g,isl,uv=[q[k] for k in('v','n','tri','group','island','uv')]; W_,H_=int(q['size']),int(q['height'])
U=uv*[W_,H_]; a=v[t]; b=U[t]; A3=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1); d1=b[:,1]-b[:,0]; d2=b[:,2]-b[:,0]; A2=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]); dens=np.sqrt(A2/np.maximum(A3,1e-9))
bv=BVHTree.FromPolygons([tuple(p) for p in v],[tuple(x) for x in t],epsilon=0.0); W,H=96,54
for f in sys.argv[sys.argv.index('--')+1:]:
    L=json.load(open(f)); S={}
    for a_,b_,s,x,y,z,yaw,pit,fov in L:
        yw,pt=math.radians(yaw),math.radians(pit); B=np.array([[math.cos(yw),0,math.sin(yw)],[0,1,0],[-math.sin(yw),0,math.cos(yw)]])@np.array([[1,0,0],[0,math.cos(pt),-math.sin(pt)],[0,math.sin(pt),math.cos(pt)]]); th=math.tan(math.radians(fov)/2); e=Vector((x,y,z)); X,Y=np.meshgrid(((np.arange(W)+.5)/W*2-1)*th*16/9,(1-(np.arange(H)+.5)/H*2)*th); D=np.stack([X,Y,np.ones_like(X)],-1)@B.T; big=0; gz=0
        for j in range(H):
            for i in range(W):
                h=bv.ray_cast(e,Vector(D[j,i]))
                if h[0] is None: continue
                k=h[2]; depth=h[3]/np.linalg.norm(D[j,i]); m=2160/(2*th*depth)/dens[k]
                N_=n[t[k][0]]; dn=np.linalg.norm(D[j,i]); co=abs(float(N_@D[j,i]))/dn
                if depth<0.95 and abs(N_[1])<.7: big+=1
                if co<.075 and h[3]<3.2 and g[k]<2 and abs(N_[1])<.7: gz+=1
        c=bv.find_nearest(e); S.setdefault((a_,b_),[]).append((s,100*big/(W*H),c[3],100*gz/(W*H)))
    print('==',f)
    for k,r in S.items(): r=np.array(r); print('%-16s near paint: worst %4.1f%% at %.2f s, mean %4.1f%%   nearest %.2f m at %.2f s   edge on: worst %4.1f%% at %.2f s, sum %5.1f'%('-'.join(k),r[:,1].max(),r[r[:,1].argmax(),0],r[:,1].mean(),r[:,2].min(),r[r[:,2].argmin(),0],r[:,3].max(),r[r[:,3].argmax(),0],r[:,3].sum()))
