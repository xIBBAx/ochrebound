# quay.py (after weak.py) : the quay is one work from end to end, so it has one design: the coping and the course of blocks that the pictures
# "down" and "east" agree on, unrolled, joined along the cheapest path, and carried on for the whole length of the street.
import sys; sys.argv=['x']; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
PM=300; X0,XS,X1=-1.9,5.,16.4; ROWS=(('z',0.,-.14),('y',-.01,-.10),('w',-.10,-.80)); NR=[int(round(abs(b-a)*PM)) for _,a,b in ROWS]
def strip(v,x0,x1):
    V=View(v); im=cv2.imread(R+f'up/{v}.png'); x=x0+(np.arange(int(round((x1-x0)*PM)))+.5)/PM; out=[];ok=[]
    for (kind,a,b),k in zip(ROWS,NR):
        s=a+(b-a)*(np.arange(k)+.5)/k; XX,S=np.meshgrid(x,s); P=np.stack([XX,np.full_like(XX,-.01),S],-1) if kind=='z' else np.stack([XX,S,np.full_like(XX,-.14)],-1)
        u,vv,z,o=visible(V,'near',P,tol=.02); out.append(sample(im,u,vv,cv2.INTER_CUBIC).astype(np.float32)); ok.append(o)
    return np.concatenate(out),np.concatenate(ok)
def cut(e):
    c=e.copy()
    for i in range(1,len(c)): l=np.r_[1e18,c[i-1,:-1]]; r=np.r_[c[i-1,1:],1e18]; c[i]+=np.minimum(np.minimum(l,c[i-1]),r)
    m=np.zeros(e.shape,np.float32); j=int(c[-1].argmin())
    for i in range(len(c)-1,-1,-1):
        m[i,j:]=1
        if i: lo=max(j-1,0); j=lo+int(c[i-1,lo:j+2].argmin())
    return cv2.GaussianBlur(m,(0,0),1.5)
g=lambda q:cv2.GaussianBlur(q,(0,0),2)
D,dk=strip('down',X0,8.4); E,ek=strip('east',XS,X1); zt=NR[0]
# the top as "down" has it is seen too flat: its colour and joints from the lit front of it, its brushwork from the other picture's top
E[:6]=E[6:12][::-1]; hp=E[:zt]/np.maximum(cv2.GaussianBlur(E[:zt],(0,0),14),1); hp=np.clip(np.concatenate([hp]*3,1)[:,:D.shape[1]],.94,1.1); col=D[zt-13:zt-3].mean(0,keepdims=True); D[:zt]=(.8*col+.2*cv2.GaussianBlur(col,(0,0),30))*hp
o0,o1=6.05,7.95; a=D[:,int((o0-X0)*PM):int((o1-X0)*PM)]; best=None
for dx in range(-90,91,2):                                                # the same stones, a hand's breadth apart in the two pictures
    j=int((o0-XS)*PM)+dx
    if j<0: continue
    b=E[:,j:j+a.shape[1]]; f=lambda q:g(q.mean(-1)[zt:zt+NR[1]+120]); A_,B_=f(a),f(b); A_=A_-cv2.GaussianBlur(A_,(0,0),40); B_=B_-cv2.GaussianBlur(B_,(0,0),40); c=float((A_*B_).sum()/np.sqrt((A_**2).sum()*(B_**2).sum()))
    if best is None or c>best[0]: best=(c,dx)
print('the two pictures agree %.2f, shifted by %.0f cm'%(best[0],best[1]/PM*100)); j=int((o0-XS)*PM)+best[1]; b=E[:,j:j+a.shape[1]]
def tone(q,s=1.1*PM):                                                     # what light does slowly along the wall is taken out: it goes on for ever
    out=q.copy(); y=0
    for h in NR: p=q[y:y+h]; m=p.mean(0); m=np.stack([cv2.GaussianBlur(m[None,:,i],(0,0),s,borderType=cv2.BORDER_REFLECT)[0] for i in range(3)],-1); out[y:y+h]=p*(m.mean(0)/np.maximum(m,1))[None]; y+=h
    return out
D,E=tone(D),tone(E); y=0
for h in NR: ref=E[y:y+h].mean((0,1)); D[y:y+h]*=ref/D[y:y+h].mean((0,1)); y+=h
a=D[:,int((o0-X0)*PM):int((o1-X0)*PM)]; b=E[:,j:j+a.shape[1]]; m=cut(((g(a)-g(b))**2).sum(-1).astype(np.float64))[...,None]; S=np.concatenate([D[:,:int((o0-X0)*PM)],a*(1-m)+b*m,E[:,j+a.shape[1]:]],1)
ov=int(1.3*PM); S=S[:,int(.25*PM):]; L,R_=S[:,:ov],S[:,-ov:]; m=cut(((g(L)-g(R_))**2).sum(-1).astype(np.float64))[...,None]; S=np.concatenate([R_*(1-m)+L*m,S[:,ov:-ov]],1); LEN=S.shape[1]/PM; print('goes on every %.2f m'%LEN)
# below the floor nothing is seen; the lowest rows go on down
S=np.concatenate([S,np.repeat(cv2.GaussianBlur(S[-60:-6].mean(0,keepdims=True),(0,0),60)*.6,int(.34*PM),0)],0); cv2.imwrite(R+'out/_quay.png',np.clip(S,0,255).astype(np.uint8)); PY=[np.pad(S,((0,0),(8,8),(0,0)),'wrap')]
A=cv2.imread(R+'out/_a_col.png'); C=cv2.imread(R+'out/_a_ok.png',0); q=np.load(R+'grey/shell.npz'); W=int(q['size']);H=int(q['height']); v,uv,n,t,gr,isl=[q[k] for k in('v','uv','n','tri','group','island')]; LA=np.zeros((H,W),np.uint8)
order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); tg=np.zeros(isl.max()+1,int); tg[isl[t[:,0]]]=gr; hit=0
for i in range(isl.max()+1):
    idx=order[st[i]:st[i+1]]
    if len(idx)<3 or tg[i]!=1: continue
    P=v[idx].astype(np.float64); nn=np.abs(n[idx[0]])
    if nn[0]>.7 or (nn[1]>.7 and P[:,1].mean()<-.05): continue                                    # its ends, its undersides: plain stone (fill.py)
    U=uv[idx]*[W,H]-.5; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],P,rcond=None); x0,y0=np.maximum(np.floor(U.min(0)).astype(int)-2,0); x1,y1=np.minimum(np.ceil(U.max(0)).astype(int)+2,[W-1,H-1]); xx,yy=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1)); X=np.c_[np.clip(xx.ravel(),U[:,0].min(),U[:,0].max()),np.clip(yy.ravel(),U[:,1].min(),U[:,1].max()),np.ones(xx.size)]@M
    ctr=P.mean(0)
    if nn[1]>.7: row=-X[:,2]*PM if ctr[1]>-.05 else np.full(len(X),zt+NR[1]-3.)                 # the coping's top; its underside
    elif ctr[1]>-.10: row=zt+(-.01-X[:,1])*PM
    else: row=zt+NR[1]+(-.10-X[:,1])*PM
    d=1/np.linalg.norm(M[0]); d2=1/np.linalg.norm(M[1]); k=PM/min(d,d2); T_=S
    if k>1.5: s_=k*.4; T_=cv2.GaussianBlur(np.pad(S,((0,0),(64,64),(0,0)),'wrap'),(0,0),s_)[:,64:-64]
    mx=((X[:,0]-X0)*PM)%S.shape[1]; T_=np.pad(T_,((0,0),(2,2),(0,0)),'wrap'); lo_,hi_=(0,zt-1) if nn[1]>.7 and ctr[1]>-.05 else (zt,zt+NR[1]-1) if ctr[1]>-.105 else (zt+NR[1],S.shape[0]-1)
    c_=cv2.remap(T_.astype(np.float32),(mx+1.5).astype(np.float32).reshape(xx.shape),np.clip(row-.5,lo_,hi_).astype(np.float32).reshape(xx.shape),cv2.INTER_LINEAR); A[y0:y1+1,x0:x1+1]=np.clip(c_+.5,0,255).astype(np.uint8); C[y0:y1+1,x0:x1+1]=255; LA[y0:y1+1,x0:x1+1]=165; hit+=1
print('quay cells',hit); cv2.imwrite(R+'out/_a_col.png',A); cv2.imwrite(R+'out/_a_ok.png',C); cv2.imwrite(R+'out/_a_laid.png',LA)
