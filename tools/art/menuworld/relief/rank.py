# rank.py : where the picture would change most if what is painted on a wall stood out by a hand's breadth. Every way of the menu at home and off the film in the children's room, by rays:
# for each piece of the solid (and each quarter metre of the street's front plate) the sum over time of its share of the picture x how many 4K pixels 10 cm of relief moves there.
# out: relief/rank.txt (pieces, biggest first), relief/rank_l4.npy (the street's front plate, metres from the camera), relief/rank.npz (score per piece and way)
import sys,os,json; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools','/mnt/d/ochrebound-handoff/menu360/tools/light','/mnt/d/ochrebound-handoff/menu360/tools/way']
from page import *
import poses as Q
os.makedirs(R+'relief',exist_ok=True)
BEND={(0,1):(-.5,0,1.),(1,2):(-.7,0,1.2),(1,4):(-.5,0,.8),(3,4):(2.2,0,0),(0,3):(.5,0,.6),(2,3):(.8,0,.4)}; HOME=Q.P.copy(); N=Q.N
IN=HOME.copy(); IN[0]=(1.9,3.93,-12.35,-90,0,47.38); BIN=dict({k:v+(0,0) for k,v in BEND.items()}); 
for i,c in enumerate([(8.2,4.3,-8.4),(6.2,4.3,-9.9),(9.4,4.0,-8.4),(5.0,4.3,-10.3)],1): BIN[(0,i)]=tuple(np.array(c)-(IN[0,:3]+IN[i,:3])/2)+(0,0)
def poses_(inside,step=.05):
    Q.P[:]=IN if inside else HOME; B=BIN if inside else {k:v+(0,0) for k,v in BEND.items()}
    for i in range(5):
        for j in range(5):
            if i==j or (inside and 0 not in(i,j)): continue
            last=-1
            for t,e,l in Q.weights(i,j):
                if t<last+step: continue
                last=t; x,a=Q.at(e,l,B); f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(Q.P[:,5]/2)))))); yield i,j,t,x,a,f
                if l[j]>.997: break
if __name__=='__main__':
    q=np.load(R+'grey/shell.npz'); S,T=solid(q); isl=q['island'][q['tri'][:,0]]; n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); n/=np.maximum(np.linalg.norm(n,axis=1),1e-12)[:,None]; K=int(isl.max())+1
    w,h=192,108; xx,yy=np.meshgrid((np.arange(w)+.5)/w*2-1,1-(np.arange(h)+.5)/h*2); score=np.zeros((K,40)); share=np.zeros((K,40)); L4=np.zeros((40,280)); near=np.full(K,1e9); L3=0.; names=[]
    for inside in(False,True):
        for i,j,t,x,a,f in poses_(inside):
            nm=('in ' if inside else '')+N[i]+'-'+N[j]; k=names.index(nm) if nm in names else (names.append(nm) or len(names)-1)
            D=basis(dict(yaw=a[0],pitch=a[1])); th=np.tan(np.radians(f)/2); d=np.stack([xx*th*16/9,yy*th,np.ones_like(xx)],-1).reshape(-1,3)@D.T; L=np.linalg.norm(d,axis=1); d/=L[:,None]
            r=S.run(np.repeat(x[None].astype(np.float32),len(d),0),d.astype(np.float32),output=1); p=r['primID'].astype(int); tf=np.where(p>=0,r['tfar'],1e9)
            tz=np.where(d[:,2]>1e-4,-x[2]/np.maximum(d[:,2],1e-4),1e9); X=x[0]+d[:,0]*tz; Y=x[1]+d[:,1]*tz; on=(tz<tf)&(X>-.86)&(X<78.3)&(Y>-.2)&(Y<8.4)&(tz<1e8)       # (the front plate, taken as full below its roofs)
            ny=np.where(on,2,0); nn=np.where(on[:,None],[0,0,1.],n[np.maximum(p,0)]); dist=np.where(on,tz,tf)*(d@D[:,2]); s=np.sqrt(np.maximum(0,1-(d*nn).sum(1)**2)); par=np.minimum(.1*s*1080/th/np.maximum(dist,.3),200)
            ok=(p>=0)&~on; np.add.at(score[:,k],isl[p[ok]],par[ok]*.05/(w*h)); np.add.at(share[:,k],isl[p[ok]],.05/(w*h)); np.minimum.at(near,isl[p[ok]],dist[ok])
            if not inside: gx=((X[on]-x[0]+5)*4).astype(int); gy=(Y[on]*4+2).astype(int); g=(gx>=0)&(gx<280)&(gy>=0)&(gy<40); np.add.at(L4,(gy[g],gx[g]),par[on][g]*.05/(w*h))
    np.save(R+'relief/rank_l4.npy',L4); np.savez(R+'relief/rank.npz',score=score,share=share,near=near,names=np.array(names)); ms=[str(m) for m in q['mats']]; g_=np.zeros(K,int); g_[isl]=q['group']; m_=np.zeros(K,int); m_[isl]=q['mat']; lo=np.full((K,3),1e9); hi=-lo
    np.minimum.at(lo,isl,T.min(1)); np.maximum.at(hi,isl,T.max(1)); tot=score.sum(1); o=np.argsort(-tot)
    with open(R+'relief/rank.txt','w') as f:
        for k in o[:400]:
            b=np.argsort(-score[k])[:3]; f.write('%5d %-3s %-8s %7.3f  share %6.3f s near %5.1f m  x %7.2f..%7.2f y %6.2f..%6.2f z %7.2f..%7.2f  %s\n'%(k,'NME'[g_[k]] if g_[k]<3 else g_[k],ms[m_[k]],tot[k],share[k].sum(),near[k],lo[k,0],hi[k,0],lo[k,1],hi[k,1],lo[k,2],hi[k,2],' '.join('%s %.2f'%(names[c] if c<len(names) else '?',score[k,c]) for c in b)))
    print('pieces',K,'solid total %.2f'%tot.sum(),'front plate %.2f'%L4.sum())
