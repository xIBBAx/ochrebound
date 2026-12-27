# worst.py [rows] : of all that the turns show (grey/heat.npz), which surfaces are made up rather than painted, and which are painted too thinly
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
h=np.load(R+'grey/heat.npz'); o=h['o']; turns=list(h['turns']); q=np.load(R+'grey/shell.npz'); W=int(q['size']); H=int(q['height']); v,uv,n,t,isl,mt=[q[k] for k in('v','uv','n','tri','island','mat')]; ms=[str(x) for x in q['mats']]; tm=np.zeros(isl.max()+1,int); tm[isl[t[:,0]]]=mt
C=cv2.imread(R+'out/_b_ok.png',0); K=cv2.imread(R+'out/_a_fine.png',0); x=np.clip((o[:,0]*W).astype(int),0,W-1); y=np.clip((o[:,1]*H).astype(int),0,H-1); I=o[:,2].astype(int); ok=C[y,x]>0; order=np.argsort(isl,kind='stable'); st=np.searchsorted(isl[order],np.arange(isl.max()+2)); dens=np.zeros(isl.max()+1)
for i in np.unique(I):
    idx=order[st[i]:st[i+1]]; U=uv[idx]*[W,H]; M,*_=np.linalg.lstsq(np.c_[U,np.ones(len(U))],v[idx].astype(np.float64),rcond=None); dens[i]=1/max(np.linalg.norm(M[0]),1e-9)
have=K[y,x]/128.*dens[I]; thin=ok&(K[y,x]<255)&(have<o[:,3]*.45); print('hits %d: painted %.1f%%, made up %.1f%%, painted but too thin for 1080 %.1f%%'%(len(o),100*ok.mean(),100*(~ok).mean(),100*thin.mean()))
print('turn by turn, made up:',', '.join('%s %.0f%%'%(turns[k],100*(~ok[o[:,4]==k]).mean()) for k in range(len(turns)))); rows=int(sys.argv[1]) if len(sys.argv)>1 else 30
for name,m in(('MADE UP',~ok),('THIN',thin)):
    c=np.bincount(I[m],minlength=isl.max()+1); print(name)
    for i in np.argsort(-c)[:rows]:
        if c[i]==0: break
        idx=order[st[i]:st[i+1]]; P=v[idx]; m2=m&(I==i); k=np.bincount(o[m2,4].astype(int)).argmax(); s=np.median(o[m2&(o[:,4]==k),5]); print('%5d %-8s %5.2f%%  n %s  %s..%s  most in %s at %.2f s, px/m wanted %.0f, atlas %.0f'%(i,ms[tm[i]],100*c[i]/len(o),n[idx[0]].round(0).astype(int).tolist(),P.min(0).round(2).tolist(),P.max(0).round(2).tolist(),turns[k],s,np.median(o[m2,3]),dens[i]))
