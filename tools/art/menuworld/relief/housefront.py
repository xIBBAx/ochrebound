# housefront.py : each house of the lane as one picture seen square on, in metres (190.7 px each): the drawing from up/row.png and up/row2.png where they have it, the tone from the page as it is now.
# out: relief/front_<house>.png, relief/front_<house>_page.png (the page's own, to compare), relief/fronts.json (x0, top y, z)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools']
from lib import *
D=190.7; HOUSES=dict(orange=(-4.10,-.80,1.40,8.70,.06),lilac=(-12.95,-4.10,1.40,7.70,.30),second=(-20.60,-12.95,1.40,9.40,.30),tall=(-1.30,4.20,6.30,12.05,.06)); EYES=dict(row=(-4.6,3.7,-9.),row2=(-19.,3.7,-9.)); T3=np.tan(np.pi/6)
ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1)); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s)
def spot(k,x,y,z): ex,ey,ez=EYES[k]; return ((x-ex)/(z-ez)/T3/1.5+1)/2*3072,(1-(y-ey)/(z-ez)/T3)/2*2048
def affine():
    """every upright piece of the lane that looks at the room: where a place of it lies on the page"""
    q=np.load(R+'grey/shell.npz'); isl=q['island'][q['tri'][:,0]]; W,H=int(q['size']),int(q['height']); o=[]
    for i in np.unique(isl[q['group']==2]):
        t=q['tri'][isl==i]; idx=np.unique(t); P=q['v'][idx].astype(float); n=q['n'][idx[0]]
        if abs(n[2])<.99 or np.ptp(P[:,2])>.02: continue
        U=q['uv'][idx].astype(float)*[W,H]; M,*_=np.linalg.lstsq(np.c_[P[:,:2],np.ones(len(P))],U,rcond=None); o.append(dict(i=int(i),z=float(P[:,2].mean()),lo=P[:,:2].min(0),hi=P[:,:2].max(0),M=M,page=int(q['page'][np.flatnonzero(isl==i)[0]]),d=float(np.sqrt(abs(np.linalg.det(M[:2]))))))
    return o,H
if __name__=='__main__':
    A,H=affine(); SH=H*2//3; page={0:cv2.imread(R+'out/surfaces.png').astype(np.float32),1:cv2.imread(R+'out/street.png').astype(np.float32)}; g=np.load(R+'out/_row_gain.npy'); im={k:cv2.imread(R+f'up/{k}.png').astype(np.float32) for k in EYES}; rec={}
    for h,(x0,x1,y0,y1,z) in HOUSES.items():
        w,hh=int(round((x1-x0)*D)),int(round((y1-y0)*D)); X,Y=np.meshgrid(x0+(np.arange(w)+.5)/D,y1-(np.arange(hh)+.5)/D); pg=np.zeros((hh,w,3),np.float32); ok=np.zeros((hh,w),bool)
        for a in sorted(A,key=lambda a:-a['z']):                                # the nearest to the eye last
            if a['z']>z+.03 or a['z']<z-.35: continue
            m=(X>=a['lo'][0]-.003)&(X<=a['hi'][0]+.003)&(Y>=a['lo'][1]-.003)&(Y<=a['hi'][1]+.003)
            if m.sum()<50: continue
            u=np.stack([X,Y,np.ones_like(X)],-1)@a['M']; u[...,1]-=SH if a['page'] else 0; pg[m]=cv2.remap(page[a['page']],(u[...,0]-.5).astype(np.float32),(u[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)[m]; ok[m]=True
        cv2.imwrite(R+f'relief/front_{h}_page.png',pg.clip(0,255).astype(np.uint8)); rec[h]=dict(x0=x0,x1=x1,y0=y0,y1=y1,z=z,d=D)
        if h=='tall': out=pg; print(h,out.shape); cv2.imwrite(R+f'relief/front_{h}.png',out.clip(0,255).astype(np.uint8)); continue
        Xs,Ys=X.copy(),Y.copy()
        if h=='second': Xs=X-.07; Ys=np.where(Y>4,4+(Y-4)*(8.64-4)/(8.95-4),Y)       # (row.py onto)
        num=0; den=0
        for k in EYES:
            u,v=spot(k,Xs,Ys,z); s=ss(-12.5,-12.2,X); s=s if k=='row' else 1-s; s=s*((u>1)&(u<3071)&(v>1)&(v<2047)); num=num+s[...,None]*cv2.remap(im[k],(u-.5).astype(np.float32),(v-.5).astype(np.float32),cv2.INTER_LANCZOS4 if abs(1536/T3/1.5/(z+9)/D-1)<.2 else cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); den=den+s
        r=num/np.maximum(den,1e-3)[...,None]*g[0].astype(np.float32)+g[1].astype(np.float32); have=ok&(den>.5)&(X<(-.93 if h=='orange' else 99)); f=have.astype(np.float32)
        s_=28.; w_=G(f,s_); lo=lambda c:G(c*f[...,None],s_)/np.maximum(w_,1e-3)[...,None]; k=np.clip((lo(pg)+6)/(lo(r)+6),.72,1.35); k=np.where((w_>.02)[...,None],k,1); o=np.clip((r+6)*k-6,0,255); d_=np.abs(o-pg)[have].mean(); print(h,o.shape,'have %.0f%%'%(100*have.mean()),'tone moved by',np.round([np.percentile(k[have],5),np.median(k[have]),np.percentile(k[have],95)],3),'left %.1f of 255'%d_)
        if h=='orange': k=np.arange(o.shape[1]); k=np.where(k>593,2*593-k,k); o=o[:,k]      # from here the painter was shown the street's own plate: his leaves are turned over once more instead, so that none is cut
        cv2.imwrite(R+f'relief/front_{h}.png',o.astype(np.uint8))
    json.dump(rec,open(R+'relief/fronts.json','w'),indent=1)
