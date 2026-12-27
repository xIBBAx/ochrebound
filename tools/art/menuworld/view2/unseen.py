# unseen.py : which pieces of the page no eye ever sees: not at rest, not in any of the twenty turns, not on the ways off the film, the pointer anywhere, on any screen from 4:3 to 32:9 (rays are cast a tenth wider than the widest). Writes out/_unseen.npy (rays that met each piece)
import sys; sys.argv=['x']; exec(open('/mnt/d/ochrebound-handoff/menu360/tools/view2/sharpin.py').read().split("if __name__=='__main__':\n    J=jobsin()")[0])
NI=None
def cnt(a):
    e,yaw,pit,fov=a; B_=basis(dict(yaw=yaw,pitch=pit)); t_=np.tan(np.radians(fov)/2)*1.06; X_,Y_=np.meshgrid((np.arange(420)+.5)/420*2-1,1-(np.arange(140)+.5)/140*2); j=np.random.default_rng(int(abs(yaw*1000))%99991).random(2)*2-1; d=np.stack([(X_+j[0]/420)*t_*2.6,(Y_+j[1]/140)*t_*1.05,np.ones_like(X_)],-1).reshape(-1,3)@B_.T
    r=S.run(np.repeat(np.array(e,np.float32)[None],len(d),0),d.astype(np.float32),output=1); p=r['primID'].astype(int); p=p[p>=0]; return np.bincount(isl[p],minlength=int(isl.max())+1)
if __name__=='__main__':
    init(); J=[]; poses.P[0]=(7.42,3.806867,-9,0,0,45.86) if False else poses.P[0]
    import importlib, ways_table
    # the street's own ways, then the ways off the film
    P0=np.array([7.42,3.806867,-9.,0.,0.,45.86]); keep=poses.P[0].copy(); poses.P[0]=P0
    def add(a): 
        f,t,s,x,y,z,yaw,pit,fov,l,px,py=a; e=np.array([x,y,z])
        for i,v in enumerate(NAMES[1:]):
            LY,LP,LX,LV=LOOK[v]; k=l[i+1]; yaw+=k*LY*px; pit-=k*LP*py; r=np.radians(yaw); e=e+[k*LX*px*np.cos(r),k*LV*py,-k*LX*px*np.sin(r)]
        J.append((e,yaw,pit,fov))
    [add(a) for a in jobs('ways')]; [add(a) for a in jobs('rest')]; n=len(J); poses.P[0]=keep; [add(a) for a in jobsin()]; print(n,'+',len(J)-n,'frames')
    with mp.Pool(10,init) as pool: C=sum(pool.imap_unordered(cnt,J,chunksize=16))
    np.save(R+'out/_unseen.npy',C)
    q=np.load(R+'grey/shell.npz'); W,H=int(q['size']),int(q['height']); U_=(q['uv'].astype(float)*[W,H])[q['tri']]; d1,d2=U_[:,1]-U_[:,0],U_[:,2]-U_[:,0]; A2=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0])/2; ar=np.bincount(isl,A2,minlength=len(C)); un=(C==0)&(ar>0); print('never met: %d pieces, %.2f Mpx of the page; met by under 40 rays: %.2f Mpx'%(un.sum(),ar[un].sum()/1e6,ar[(C<40)&(C>0)].sum()/1e6))
    T0=q['v'][q['tri']]; 
    for i in np.argsort(-ar*un)[:30]:
        k=isl==i; u=U_[k].reshape(-1,2); b=T0[k].reshape(-1,3); print('%5d %.3f Mpx at %d,%d %dx%d'%(i,ar[i]/1e6,u[:,0].min(),u[:,1].min(),np.ptp(u[:,0]),np.ptp(u[:,1])),'n',np.round(Nn[k][0],1),'x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f group %d'%(b[:,0].min(),b[:,0].max(),b[:,1].min(),b[:,1].max(),b[:,2].min(),b[:,2].max(),grp[k][0]))
