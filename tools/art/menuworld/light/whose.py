# whose.py : for every texel of light_page.npz how far its paint is one of the menu's own pictures (the five views, seen from their own places), 0..1. The rest was made between them: that is what may be lit anew. grey/light_whose.npz
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools'); sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/light')
sys.argv=[sys.argv[0],'none']; s_=open('/mnt/d/ochrebound-handoff/menu360/tools/bake.py').read(); exec(s_[:s_.index("if 'seen' in what")])
import time; t0=time.time(); d=np.load(R+'grey/light_page.npz'); I=d['I']; grp=d['group']; ys,xs=np.nonzero(I>=0); P=d['P'][ys,xs]; n=d['N'][I[ys,xs]]; g=grp[I[ys,xs]]; main=np.zeros(len(ys),np.float32); allw=np.zeros(len(ys),np.float32); best=np.zeros(len(ys),np.float32); who=np.zeros(len(ys),np.uint8); print('nodes',NODES,'between',BRIDGES,round(time.time()-t0,1),flush=True)
for layer,m in(('near',g<2),('ext',g==2)):
    idx=np.flatnonzero(m)
    for a0 in range(0,len(idx),400000):
        j=idx[a0:a0+400000]
        for k,v in enumerate(SRC):
            w=VW[v]; u,vv,z,ok=visible(w,layer,P[j],tol=.02); a=np.where(ok,sample(MS[v][layer],u,vv),0); W_=(a*np.maximum(quality(w,P[j],n[j]),1e-3)**7*WT[v]).astype(np.float64); allw[j]+=W_
            if v in NODES: main[j]+=W_; b=W_>best[j]; best[j]=np.where(b,W_,best[j]); who[j]=np.where(b,k+1,who[j])
sh=np.zeros(I.shape,np.float32); wh=np.zeros(I.shape,np.uint8); sh[ys,xs]=main/np.maximum(allw,1e-30); wh[ys,xs]=who; np.savez_compressed(R+'grey/light_whose.npz',share=sh.astype(np.float16),who=wh,names=np.array(SRC)); print('own paint of the views %.0f%%'%(100*(sh[ys,xs]>.5).mean()),round(time.time()-t0,1),'s')
