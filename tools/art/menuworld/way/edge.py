# blender -b --factory-startup -P tools/way/edge.py -- file.json ... : for every way: share of the picture on walls seen edge on (cos < .1, to 15 m), on near paint
# (< .95 m), on paint drawn out more than 3 times; sums over the turn (percent x seconds) and the faces that carry most of it
import sys,math,json,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R='/mnt/d/ochrebound-handoff/menu360/'; q=np.load(R+'grey/shell_cut.npz'); v,n,t,g,isl,uv,mt=[q[k] for k in('v','n','tri','group','island','uv','mat')]; mats=[str(m) for m in q['mats']]; W_,H_=int(q['size']),int(q['height'])
U=uv*[W_,H_]; a=v[t]; b=U[t]; A3=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1); d1=b[:,1]-b[:,0]; d2=b[:,2]-b[:,0]; dens=np.sqrt(np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0])/np.maximum(A3,1e-9))
bv=BVHTree.FromPolygons([tuple(p) for p in v],[tuple(x) for x in t],epsilon=0.0); W,H=96,54
def name(k): N_=n[t[k][0]]; ax=int(np.abs(N_).argmax()); return '%s %s%s%.2f'%(mats[mt[k]],'+-'[int(N_[ax]<0)],'xyz'[ax],v[t[k][0]][ax])
for f in sys.argv[sys.argv.index('--')+1:]:
    L=json.load(open(f)); S={}; who={}
    for a_,b_,s,x,y,z,yaw,pit,fov in L:
        yw,pt=math.radians(yaw),math.radians(pit); B=np.array([[math.cos(yw),0,math.sin(yw)],[0,1,0],[-math.sin(yw),0,math.cos(yw)]])@np.array([[1,0,0],[0,math.cos(pt),-math.sin(pt)],[0,math.sin(pt),math.cos(pt)]]); th=math.tan(math.radians(fov)/2); e=Vector((x,y,z)); X,Y=np.meshgrid(((np.arange(W)+.5)/W*2-1)*th*16/9,(1-(np.arange(H)+.5)/H*2)*th); D=np.stack([X,Y,np.ones_like(X)],-1)@B.T; c=[0,0,0]; key=(a_,b_)
        for j in range(H):
            for i in range(W):
                h=bv.ray_cast(e,Vector(D[j,i]))
                if h[0] is None: continue
                k=h[2]; dn=np.linalg.norm(D[j,i]); depth=h[3]/dn; N_=n[t[k][0]]; co=abs(float(N_@D[j,i]))/dn; wall=abs(N_[1])<.7
                if wall and co<.1 and h[3]<15: c[0]+=1; w=who.setdefault(key,{}); w[name(k)]=w.get(name(k),0)+1
                if wall and depth<.95: c[1]+=1; w=who.setdefault(key,{}); w['NEAR '+name(k)]=w.get('NEAR '+name(k),0)+1
                if 2160/(2*th*depth)/dens[k]>3: c[2]+=1
        S.setdefault(key,[]).append((s,)+tuple(100*q_/(W*H) for q_ in c)+(bv.find_nearest(e)[3],))
    print('==',f.split('/')[-1])
    for k,r in S.items():
        r=np.array(r); dt=np.gradient(r[:,0]) if len(r)>1 else [0]; top=sorted(who.get(k,{}).items(),key=lambda p:-p[1])[:4]
        print('%-14s edge on: worst %4.1f%% at %.2f sum %.2f | near: worst %4.1f%% at %.2f sum %.2f | drawn out: worst %4.1f%% sum %.2f | nearest %.2f m | %s'%('-'.join(k),r[:,1].max(),r[r[:,1].argmax(),0],(r[:,1]*dt).sum(),r[:,2].max(),r[r[:,2].argmax(),0],(r[:,2]*dt).sum(),r[:,3].max(),(r[:,3]*dt).sum(),r[:,4].min(),'; '.join('%s %d'%p for p in top)))
