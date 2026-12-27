# relief_pieces.py : which pieces of the solid gave way to walls with things on them (their numbers in grey/shell.npz), and which old piece says where the lamps' light on a place is kept
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
import numpy as np, os
R='/mnt/d/ochrebound-handoff/menu360/'; LIST=R+'relief/gone.txt'
def gone(): return np.array([int(w) for l in(open(LIST) if os.path.exists(LIST) else []) for w in l.split('#')[0].split()],int)
_l=None
def places():
    """every flat piece: its plane and where a place on it lies on the page"""
    global _l
    if _l is None:
        q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; W,H=int(q['size']),int(q['height']); SH=H*2//3; _l=[]
        for i in range(int(isl.max())+1):
            t=q['tri'][isl==i]
            if len(t)==0: continue
            idx=np.unique(t); P=q['v'][idx].astype(float); U=q['uv'][idx].astype(float)*[W,H]; pg=int(q['page'][np.flatnonzero(isl==i)[0]]); U[:,1]-=SH if pg else 0; U/=[W,SH//2 if pg else SH]; U[:,1]=1-U[:,1]      # as the engine reads it
            c=P.mean(0); s=np.linalg.svd(P-c,full_matrices=False)[2]; e=(P-c)@s[:2].T; M,*_=np.linalg.lstsq(np.c_[e,np.ones(len(e))],U,rcond=None); _l.append(dict(i=i,c=c,a=s[:2],n=s[2] if len(s)>2 else np.zeros(3),lo=e.min(0),hi=e.max(0),M=M,g=int(q['group'][np.flatnonzero(isl==i)[0]]),page=pg,near=t is not None))
    return _l
def light(P,ids):
    """world places -> where the lamps' map keeps the light of the nearest of these old pieces"""
    P=np.asarray(P,float); best=np.full(len(P),1e9); o=np.zeros((len(P),2))
    for k in places():
        if k['i'] not in ids: continue
        e=(P-k['c'])@k['a'].T; q=np.clip(e,k['lo']+.01,k['hi']-.01); d=np.sqrt(((P-k['c'])@k['n'])**2+((e-q)**2).sum(1)); u=np.c_[q,np.ones(len(q))]@k['M']; u[:,1]=u[:,1]*((1/3) if k['page'] else (2/3))+(0 if k['page'] else 1/3); m=d<best; best[m]=d[m]; o[m]=u[m]
    return o
def loggia():
    """those of the given up pieces that belonged to the loggia"""
    q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; g=np.unique(isl[q['group']<2]); return tuple(int(i) for i in gone() if i in g)
