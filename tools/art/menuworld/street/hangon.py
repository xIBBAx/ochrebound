# hangon.py : what stands behind each loose thing of the street's plane (sprites, cloths, lights at night) at rest: for its top edge, its middle and its foot the owner, its depth and how far it comes down when the street stands. -> the table in MenuStreet.cs
import sys,os,pickle,collections; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
os.environ.setdefault('MADE','made')
from pvw import *
from embreex import rtcore_scene as rs; from embreex.mesh_construction import TriangleMesh
NAMES=('paper','garden','works','bakery','well','stairs','wall'); AT=dict(paper=(-1,5.8),garden=(8.5,18),works=(17.9,24.9),bakery=(24.6,34.1),well=(33.3,43.2),stairs=(42,51.5),wall=(50,62)); W=.005
def load(n):
    M=pickle.load(open(R+f'street/{os.environ["MADE"]}_{n}.pkl','rb'))['M']; T=[];Y=[];N=[];F=[]
    for p in M.parts:
        if p.get('night') or (p['i']<0 and p['sh'][0]<0): continue
        v=p['v'].copy(); v[:,0]+=W*p['dx']; v[:,1]+=W*p['dy']; v[:,2]*=W*200; T.append(v[p['t']]); Y.append(p['dy'][p['t']].mean(1)); N.append(p['who']); F+=[len(N)-1]*len(p['t'])
    s=rs.EmbreeScene(robust=True); TriangleMesh(s,np.concatenate(T).astype(np.float32)); return s,np.concatenate(Y),N,np.array(F)
S={}
if __name__=='__main__':
    rows=[l.rstrip('\n').split('\t') for l in open(R+'out/_scene.txt') if 'Plane L4/' in l]; done=set()
    for r in rows:
        path=r[7]; x0,x1=[float(v) for v in r[4][2:].split('..')]; y0,y1=[float(v) for v in r[5][2:].split('..')]; key=path+'%.1f'%x0
        if key in done or 'Street models' in path or 'firefly' in path or 'flight' in path or path.count('/')==1 and path.endswith(')') and 'L4/L4' in path or 'bridge face' in path: continue
        done.add(key); mid=(x0+x1)/2; n=[k for k in NAMES if AT[k][0]<=mid<=AT[k][1]]
        if not n: print('%-62s -'%path[9:]); continue
        out=[]
        for nm,y in(('top',y1-.04*(y1-y0)-.01),('mid',(y0+y1)/2),('foot',y0+.04*(y1-y0)+.01)):
            c=collections.Counter(); zs={}
            for k in n:
                if k not in S: S[k]=load(k)
                s,Y,N,F=S[k]; xs=np.linspace(x0+.04*(x1-x0),x1-.04*(x1-x0),15); o=np.c_[xs,np.full(15,y),np.full(15,-3.)].astype(np.float32); d=np.tile(np.float32([0,0,1]),(15,1)); h=s.run(o,d,output=1); p=h['primID'].astype(int); z=(h['tfar']-3)/200/W
                for a,b in zip(p[p>=0],z[p>=0]): m=N[F[a]]; c[m]+=1; zs.setdefault(m,[]).append((b,Y[a]))
            out.append(nm+' '+' '.join('%s*%d z%.2f dy%+.2f'%(m,q,np.median([v[0] for v in zs[m]]),np.median([v[1] for v in zs[m]])) for m,q in c.most_common(4)))
        print('%-58s %5.2f..%5.2f %.2f..%.2f | %s'%(path[9:67],x0,x1,y0,y1,' | '.join(out)))
