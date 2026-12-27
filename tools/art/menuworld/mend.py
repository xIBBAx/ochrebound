# mend.py (after repack, once) : what the blockout left open. Between the pier's cap (y 7.45) and the ring of the bridge over the lane its side towards the room was never closed: a square
#   of sky stood in the stone beside the tiles, for every eye but the Sound painting's own. The face gets its own place on the page (free until now), and lib's View.depth() knows it (lib.MENDS).
# grey/shell.npz -> grey/shell.npz (the old one: grey/shell_open.npz)
import sys,shutil; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *
# pieces that got too little room on the page for how near the turns pass them: the head of the farther small column in the third bay (its slab's front and side, and the picture of its leaves).
#   Whatever of it lies in one plane moves together to a free place, drawn finer (heads.py paints it): (some point of the plane, its normal, texels a metre, place on the page)
HEAD=dict(lo=(10.88,4.38,-8.42),hi=(11.26,4.82,-8.0)); MOVES=[('front',(10.89,4.7,-8.02),(0,0,1),(3992,1230)),('side',(10.89,4.7,-8.2),(1,0,0),(3992,1312)),('leaves',(11.0761,4.4977,-8.2048),(.9487,0,-.3161),(3992,1384))]; DENS=360.
def moves(q):
    W,H=int(q['size']),int(q['height']); q['uv_was']=q['uv'].copy(); v=q['v'].astype(np.float64); lab=np.full(len(v),-1)
    for g,(name,p,n,at) in enumerate(MOVES):
        n=np.array(n,float)/np.linalg.norm(n); e=np.cross([0,1,0],n); e*=np.sign(e[np.abs(e).argmax()]); got=[]
        for i in range(int(q['island'].max())+1):
            k=np.flatnonzero(q['island']==i)
            if len(k)<3 or (v[k].min(0)<np.array(HEAD['lo'])-1e-3).any() or (v[k].max(0)>np.array(HEAD['hi'])+1e-3).any() or np.abs((v[k]-p)@n).max()>.004: continue
            got.append(k)
        k=np.concatenate(got); a,b=v[k]@e,v[k,1]; q['uv'][k]=(np.stack([(a-a.min())*DENS+at[0],(b.max()-b)*DENS+at[1]],-1)+.5)/[W,H]; lab[k]=g; print('moved',name,len(got),'pieces to',at,'%dx%d'%((a.max()-a.min())*DENS,(b.max()-b.min())*DENS))
    q['moved']=lab.astype(np.int8)
def run():
    q=np.load(R+'grey/shell.npz'); q={k:q[k] for k in q.files}
    if 'mended' in q: print('mended already'); return
    shutil.copyfile(R+'grey/shell.npz',R+'grey/shell_open.npz'); W,H=int(q['size']),int(q['height']); mats=[str(m) for m in q['mats']]
    for m in MENDS:
        x,(y0,y1),(z0,z1),(px,py),D=m['x'],m['y'],m['z'],m['page'],m['dens']; n=len(q['v']); w,h=(z1-z0)*D,(y1-y0)*D
        v=np.array([[x,y0,z0],[x,y0,z1],[x,y1,z1],[x,y1,z0]],np.float32); uv=np.array([[px,py+h],[px+w,py+h],[px+w,py],[px,py]])+.5; q['v']=np.concatenate([q['v'],v]); q['uv']=np.concatenate([q['uv'],(uv/[W,H]).astype(np.float32)]); q['n']=np.concatenate([q['n'],np.repeat(np.array([[-1,0,0]],np.float32),4,0)]); i=int(q['island'].max())+1; q['island']=np.concatenate([q['island'],np.full(4,i,np.int32)])
        q['tri']=np.concatenate([q['tri'],np.array([[n,n+1,n+2],[n,n+2,n+3]],np.int32)]); add=dict(group=0,page=0,mat=mats.index(m['mat']),low=False,spur=False,yard=False)
        for k,a in add.items(): q[k]=np.concatenate([q[k],np.full(2,a,q[k].dtype)])
        print(m['name'],'piece',i,'page px %d,%d %dx%d'%(px,py,w,h))
    moves(q); q['mended']=np.array(1); np.savez_compressed(R+'grey/shell.npz',**q)
if __name__=='__main__': run()
