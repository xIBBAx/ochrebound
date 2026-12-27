# isl.py [group|all] [x0 x1 y0 y1 z0 z1] : the flat pieces of the solid, where they lie, how fine their paint is and where it is kept
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; T=q['v'][q['tri']]; ms=[str(m) for m in q['mats']]; W,H=int(q['size']),int(q['height']); U=q['uv'].astype(float)*[W,H]; G=sys.argv[1] if len(sys.argv)>1 else 'all'; b=[float(k) for k in sys.argv[2:8]] if len(sys.argv)>7 else None
c2=lambda a,b:a[:,0]*b[:,1]-a[:,1]*b[:,0]
for i in range(int(isl.max())+1):
    t=np.flatnonzero(isl==i)
    if len(t)==0 or (G!='all' and q['group'][t[0]]!=int(G)): continue
    P=T[t].reshape(-1,3); lo,hi=P.min(0),P.max(0)
    if b and not(hi[0]>=b[0] and lo[0]<=b[1] and hi[1]>=b[2] and lo[1]<=b[3] and hi[2]>=b[4] and lo[2]<=b[5]): continue
    u=U[q['tri'][t]]; a=np.linalg.norm(np.cross(T[t][:,1]-T[t][:,0],T[t][:,2]-T[t][:,0]),axis=1).sum()/2; e=np.abs(c2(u[:,1]-u[:,0],u[:,2]-u[:,0])).sum()/2; u=u.reshape(-1,2)
    print('%5d g%d %-8s %2d  x %7.2f..%7.2f y %6.2f..%6.2f z %7.2f..%7.2f  %4.0f px/m  page %d %s %s %s%s'%(i,q['group'][t[0]],ms[q['mat'][t[0]]],len(t),lo[0],hi[0],lo[1],hi[1],lo[2],hi[2],np.sqrt(e/max(a,1e-9)),q['page'][t[0]],u.min(0).round().astype(int),u.max(0).round().astype(int),'spur ' if q['spur'][t[0]] else '','yard' if q['yard'][t[0]] else ''))
