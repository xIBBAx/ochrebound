# join.py (after lanehouses.py and loggia.py) : both models on one sheet, 8192 wide -> out/relief.{png,bin,npz}
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/relief')
from kit import *; import pickle, relief_pieces as RP
LANE=(2197,2198,2201,2250,2184,2182,2181,2248,2249,1599,1600)
def both():
    M=Model()
    for f in('lane_model','loggia_model'):
        it,pa=pickle.load(open(R+f'out/{f}.pkl','rb')); n=len(M.items); M.items+=it; M.parts+=[dict(p,i=p['i']+n) for p in pa]
    return M
FINE=dict(second=.60,gable=.62,further=.55,lilac=.82,p0r=.7,p0f=.7,cap0=.7)     # what stands far off needs no more than a screen of 4K can show of it from the nearest place it is seen from
def smaller(M):
    w={p['i']:p['wall'] for p in M.parts}
    for i,n in w.items():
        f=FINE.get(n,1.)
        if f==1.: continue
        t,k=M.items[i]; h_,w_=t.shape[:2]; a,b=max(4,int(round(w_*f))),max(4,int(round(h_*f)))
        if a<w_ and b<h_: M.items[i]=(cv2.resize(t,(a,b),interpolation=cv2.INTER_AREA),(k[0]*a/w_,k[1]*b/h_))
def areas(M):
    seen={}; 
    for p in M.parts: seen.setdefault(p['i'],p['wall'])
    o={}
    for i,w in seen.items(): h_,w_=M.items[i][0].shape[:2]; o[w]=o.get(w,0)+(h_+12)*(w_+12)/1e6
    return sorted(o.items(),key=lambda k:-k[1])
if __name__=='__main__':
    M=both(); smaller(M)
    if 'areas' in sys.argv: print(' '.join(f'{k}:{v:.2f}' for k,v in areas(M))); raise SystemExit
    M.pack(8192); import glow; glow.charts(M); write(M,None,'relief')
