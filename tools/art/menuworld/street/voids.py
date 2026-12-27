# voids.py [least cells] : the standing street looked at from every place along it and along all the ways: openings one can look through, small and closed all round. Real ones (between the well's posts, through leaves, under beams) are among them: the rest is a fault
#   -> prints them, the largest first: size (cells of 2.5 cm), how many eyes see it, where its rim stands (x, y, depth), whose rim, and the eye that sees it largest; look/street/voids.json
import sys,os,pickle,json,time; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
os.environ.setdefault('MADE','thin'); os.environ.setdefault('OMP_NUM_THREADS','1')
import numpy as np,cv2,multiprocessing as mp
import cullst as C
from pvw import *
from scipy import ndimage as nd
STEP=.025; BACK=bool(os.environ.get('BACK'))                                  # BACK=1: where one sees the coarse sheet behind it all, of any size and also beside the open sky: a side or a wall is missing there
def job(a):
    li,ex,ey,ez,w=a; S,N,F=LV[li]; X=np.arange(max(ex-13,-.0),min(ex+13,61.9),STEP); Y=np.arange(1.47,7.58,STEP); xx,yy=np.meshgrid(X,Y); P=np.stack([xx,yy,np.full(xx.shape,.8*w)],-1).reshape(-1,3); E=np.array([ex,ey,ez]); d=P-E; d/=np.linalg.norm(d,axis=1)[:,None]; n=len(d); live=np.arange(n); at=np.full(n,5.); hit=np.full(n,-1); Z=np.zeros((n,3),np.float32)
    for _ in range(14):
        o=E+d[live]*at[live][:,None]; r=S.s.run(o.astype(np.float32),d[live].astype(np.float32),output=1); p=r['primID'].astype(int); k=p>=0; live=live[k]
        if not len(live): break
        p=p[k]; t=at[live]+r['tfar'][k]; H_=E+d[live]*t[:,None]; full=F[p]; ok=full.copy(); q=np.flatnonzero(~full)
        if len(q):
            b=np.clip(np.nan_to_num(bary(S.tri,p[q],H_[q]),nan=1/3,posinf=1/3,neginf=1/3),0,1); uv=(S.uv[p[q]]*b[...,None]).sum(1); al=np.zeros(len(q))
            for i in np.unique(S.tx[p[q]]): z=S.tx[p[q]]==i; im=S.pics[i]; u=np.clip(uv[z].astype(int),0,[im.shape[1]-1,im.shape[0]-1]); al[z]=im[u[:,1],u[:,0],3]
            ok[q]=al>110
        hit[live[ok]]=p[ok]; Z[live[ok]]=H_[ok]; at[live]=t+1e-3; live=live[~ok]
    hg=hit.reshape(xx.shape); m=hg<0 if not BACK else np.isin(hg,BK); L,k=nd.label(m); out=[]
    if not k: return out
    ob=nd.find_objects(L); sz=np.bincount(L.ravel())[1:]; zg=Z.reshape(xx.shape+(3,))
    for i,(s,c) in enumerate(zip(ob,sz)):
        if c<LEAST or not BACK and (c>5000 or s[0].start==0 or s[1].start==0 or s[0].stop==m.shape[0] or s[1].stop==m.shape[1]): continue
        g=(slice(max(s[0].start-1,0),s[0].stop+1),slice(max(s[1].start-1,0),s[1].stop+1)); z=L[g]==i+1; rim=nd.binary_dilation(z)&~z&(hg[g]>=0)
        if not rim.any(): continue
        zz=zg[g][rim]; nn=N[hg[g][rim]]; u,cc=np.unique(nn,return_counts=True); o=np.argsort(-cc)[:3]; y_,x_=np.argwhere(z)[int(z.sum()//2)]; j=(y_+g[0].start,x_+g[1].start); out.append((int(c),*[float(v) for v in np.median(zz,0)],[NM[v] for v in u[o]],(ex,ey,ez,w),(float(xx[j]),float(yy[j]),.8*w)))
    return out
if __name__=='__main__':
    t0=time.time(); a=[x for x in sys.argv[1:] if x.isdigit()]; LEAST=int(a[0]) if a else 3; row=np.load('/tmp/w/street_bare.npy',mmap_mode='r'); names=C.NAMES; Ms=[pickle.load(open(R+f'street/{MADE}_{n}.pkl','rb'))['M'] for n in names]; LV=[]; NM=[]
    if os.environ.get('NOBACK'):                                             # without the coarse sheet behind it all: what it hides
        for M in Ms: M.parts=[p for p in M.parts if p['who']!='backing']
    levels=[1.] if 'one' in sys.argv else [.5,1.]
    for n,M in zip(names,Ms): NM+=sorted({n[:3]+'.'+p['who']+('.live' if p['i']<0 else '.leaf' if p['k'] else '') for p in M.parts})
    ix={q:i for i,q in enumerate(NM)}
    for w in levels:
        S=Set(Ms,row,w); N=[];F=[]
        for n,M in zip(names,Ms):
            for p in M.parts:
                if w>=.3 and p['i']<0 and p['sh'][0]<0 or p.get('night') and not NIGHT: continue
                im=np.asarray(row) if p['i']<0 else M.items[p['i']][0]; t=np.asarray(p['t'],int); q=p['p']
                if p['i']<0: a0=np.maximum(np.floor(q.min(0)).astype(int)-3,0); b0=np.ceil(q.max(0)).astype(int)+4; f=C.opaque(np.asarray(row[a0[1]:b0[1],a0[0]:b0[0]]),q-a0,t)
                else: f=C.opaque(im,q*np.asarray(M.items[p['i']][1]),t)
                N+=[np.full(len(t),ix[n[:3]+'.'+p['who']+('.live' if p['i']<0 else '.leaf' if p['k'] else '')])]; F.append(f&(p['k']==0))
        LV.append((S,np.concatenate(N),np.concatenate(F))); PA=None
        BK=np.flatnonzero(np.isin(LV[-1][1],[i for i,q in enumerate(NM) if q.endswith('.backing')]))
    Ey=C.eyes(); A=np.arange(0,C.END+2.9,3.); A[-1]=C.END; J=[(int(np.argmin([abs(e[3]-w) for w in levels])),C.HUB+al+e[0],e[1],e[2],levels[int(np.argmin([abs(e[3]-w) for w in levels]))]) for al in A for e in Ey if e[3]>.3]; print(len(J),'looks; %.0f s'%(time.time()-t0),flush=True)
    with mp.get_context('fork').Pool(int(os.environ.get('NP','8'))) as P: Q=[q for r in P.imap_unordered(job,J) for q in r]
    G={}
    for q in Q: k=(round(q[1]/.3),round(q[2]/.2),round(q[3]/.5)); G.setdefault(k,[]).append(q)
    L=sorted(((max(v,key=lambda q:q[0]),len(v)) for v in G.values()),key=lambda a:-a[0][0]*min(a[1],12)); json.dump([(q,n) for q,n in L],open(R+'look/street/voids.json','w'))
    for q,n in L[:int(os.environ.get('TOP','70'))]: print('%5d cells, %3d eyes | rim %.2f %.2f d %.2f | %s | eye %.2f %.2f %.2f w %.1f towards %.2f %.2f'%(q[0],n,q[1],q[2],q[3],', '.join(q[4]),*q[5],*q[6][:2]))
    print(len(L),'places; %.0f s'%(time.time()-t0))
