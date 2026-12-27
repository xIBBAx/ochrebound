# carry.py (after.py, first) : the pieces that reroom.py gave another place take their paint with them (fill.py still laid it out the old way). A stamp gets its piece's mean colour; the niche's new side the plaster of the pilaster it belongs to.
from eye import *
from sheet import Sheet
def run(A,pg,q):
    if 'roomed' not in q: return
    W,H=int(q['size']),int(q['height']); lab=q['moved'].astype(int); old=q['uv_page'].astype(np.float64)*[W,H]-.5; src=A.copy(); n=[0,0]; v=q['v'].astype(np.float64)
    pl=np.flatnonzero(q['island']==895); u=old[pl]; a,b=np.floor(u.min(0)).astype(int)+2,np.ceil(u.max(0)).astype(int)-2; plaster=np.median(src[a[1]+(b[1]-a[1])//2:b[1],a[0]:b[0]].reshape(-1,3),0)*.86
    for i in np.unique(q['island'][lab==60]):
        k=np.flatnonzero((q['island']==i)&(lab==60)); T=Texels(pg,int(i)); u=old[k]; a,b=np.floor(u.min(0)).astype(int),np.ceil(u.max(0)).astype(int)+1; A[T.sl]=np.median(src[max(a[1],0):b[1],max(a[0],0):b[0]].reshape(-1,3),0); n[1]+=1
    for s in range(int(q['sheet'].max())+1):
        T=Sheet(pg,q,s); new=np.zeros(T.X.shape,np.uint8); at=np.zeros(T.X.shape[:2],int)-1
        for i in T.isles:
            k=np.flatnonzero((q['island']==i)&(q['sheet']==s)); m=(np.abs(((T.X-v[k[0]])*q['n'][k[0]]).sum(-1))<2e-3)&(np.abs((T.N*q['n'][k[0]]).sum(-1))>.999)
            if (lab[k]==61).all(): new[m]=plaster; continue
            M,*_=np.linalg.lstsq(np.c_[v[k],np.ones(len(k))],old[k],rcond=None); o=np.c_[T.X[m],np.ones(m.sum())]@M; lo,hi=old[k].min(0),old[k].max(0); f=((o>=lo-.6)&(o<=hi+.6)).all(1); o=np.clip(o,lo-.2,hi+.2).astype(np.float32); c=np.concatenate([cv2.remap(src,o[j:j+30000,:1],o[j:j+30000,1:],cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)[:,0] for j in range(0,len(o),30000)]); y,x=np.nonzero(m); f|=at[y,x]<0; new[y[f],x[f]]=c[f]; at[y[f],x[f]]=1; n[0]+=1
        A[T.sl]=new; T.margin(A)
    print('carry: %d pieces at their new place, %d stamps'%tuple(n))
