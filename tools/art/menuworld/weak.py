# weak.py (after legs.py) : paint that a picture only saw edge on, or from far off, is a smear when you stand before it. On masonry, plaster and
# paving it gives way to the flat sheets (fill.py), wherever the picture had less than a fifth of the points the surface needs.
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
C=cv2.imread(R+'out/_a_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v,uv,n,t,isl,mt,g=[q[k] for k in('v','uv','n','tri','island','mat','group')]; ms=[str(x) for x in q['mats']]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tm=np.zeros(isl.max()+1,int); tg=tm.copy(); tm[isl[t[:,0]]]=mt; tg[isl[t[:,0]]]=g; low=set(np.unique(isl[t[q['low']][:,0]]).tolist()); LIM=float(sys.argv[1]) if len(sys.argv)>1 else .2; hit=0; tot=0; note=[]
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]; m=ms[tm[i]]; nr=n[idx[0]] if len(idx) else None
    if len(idx)<3 or i in low or not(m=='plaster' or m=='cob' or (m=='stone' and abs(nr[1])<.7)): continue
    if m=='cob' and v[idx][:,0].min()>25.9: continue                       # the far lane stays the Story painting's, coarse as it is: nobody comes nearer than the painter did, and other stones in between broke the kerb
    U=uv[idx]*[W,H]; x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); sl=(slice(y0,y1+1),slice(x0,x1+1)); c=C[sl]; k=K[sl]; s=(cv2.GaussianBlur((k<LIM*128).astype(np.float32),(0,0),3)>.5)&(c>0); tot+=(c>0).sum()
    if s.any(): c=c.copy(); c[s]=0; C[sl]=c; hit+=s.sum(); P=v[idx]; note.append((int(s.sum()),m,P.mean(0).round(1).tolist(),nr.round(1).tolist(),round(float(s.mean()),2)))
note.sort(key=lambda a:-a[0]); print('\n'.join(str(a) for a in note[:25])); print('too coarse: %d texels, %.1f%% of the masonry painted'%(hit,100*hit/max(tot,1))); cv2.imwrite(R+'out/_a_ok.png',C)
