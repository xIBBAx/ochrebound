# swatch.py : the largest painted squares of each surface kind, brought to 150 px a metre, as a contact sheet
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
import numpy as np, cv2, pickle
R='/mnt/d/ochrebound-handoff/menu360/'; PX=150.
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0)>0
q=np.load(R+'grey/shell.npz'); W=int(q['size']);H=int(q['height']); v,uv,n,t,g,isl,mt=[q[k] for k in('v','uv','n','tri','group','island','mat')]; ms=[str(x) for x in q['mats']]
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); ti=isl[t[:,0]]; tm=np.zeros(isl.max()+1,int); tg=tm.copy(); tm[ti]=mt; tg[ti]=g
def kind(m,nr): 
    s='up' if nr[1]>.7 else 'dn' if nr[1]<-.7 else 'side'
    return m+'_'+(s if m in('stone','plaster','tile','cob','wood') else 'any')
P={}
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3: continue
    U=uv[idx]*[W,H]; V=v[idx]; x0,y0=np.floor(U.min(0)).astype(int); x1,y1=np.ceil(U.max(0)).astype(int); m=C[y0:y1,x0:x1]
    if m.size<400 or m.mean()<.05: continue
    M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],V,rcond=None); dens=1/np.linalg.norm(M[0]); 
    d=cv2.distanceTransform(np.pad(m,1).astype(np.uint8),cv2.DIST_C,3)[1:-1,1:-1]
    for _ in range(3):
        r=int(d.max())-2; y,x=np.unravel_index(d.argmax(),d.shape)
        if r*2/dens<.18 or r<10: break
        crop=A[y0+y-r:y0+y+r,x0+x-r:x0+x+r]; k=kind(ms[tm[i]],n[idx[0]]); s=PX/dens
        ax=np.abs(M[0]/np.linalg.norm(M[0])); P.setdefault((k,int(tg[i])),[]).append((2*r/dens,dens,cv2.resize(crop,None,fx=s,fy=s,interpolation=cv2.INTER_AREA if s<1 else cv2.INTER_CUBIC),i,M[:2]/np.linalg.norm(M[0]))); d[max(y-2*r,0):y+2*r,max(x-2*r,0):x+2*r]=0
for k in P: P[k].sort(key=lambda a:-a[0]*min(a[1]/PX,1.2))
pickle.dump(P,open(R+'out/_sw.pkl','wb'))
rows=[]
for k in sorted(P):
    row=np.full((170,1900,3),40,np.uint8); x=170; cv2.putText(row,f'{k[0]} g{k[1]}',(2,80),0,.5,(255,255,255),1)
    for a in P[k][:12]:
        c=cv2.resize(a[2],(160,160),interpolation=cv2.INTER_AREA) if a[2].shape[0]>160 else a[2]
        if x+c.shape[1]>1900: break
        row[4:4+c.shape[0],x:x+c.shape[1]]=c; cv2.putText(row,f'{a[0]:.1f}m {a[1]:.0f}',(x+2,166),0,.4,(0,255,255),1); x+=c.shape[1]+4
    rows.append(row); print(k,len(P[k]))
cv2.imwrite(R+'out/_sw.jpg',np.concatenate(rows),[1,85])
