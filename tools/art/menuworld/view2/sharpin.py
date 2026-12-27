# sharpin.py : the audit of sharp.py for the ways off the film in the children's room (and back): which faces of the room are shown drawn out there, and how much. Writes out/_sharp_in.npz
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools/view2')
src=open('/mnt/d/ochrebound-handoff/menu360/tools/view2/sharp.py').read().replace("share=l[i+1]\n","share=l[i+1]+(l[0] if i==3 else 0.)\n").split("if __name__=='__main__':")[0]
exec(src)
FILM=(1.9,3.93,-12.35,-90.,0.,47.38); ROUND=[(8.2,4.3,-8.4),(6.2,4.3,-9.9),(9.4,4.0,-8.4),(5.0,4.3,-10.3)]
poses.P[0]=FILM; B={k:v+(0,0) for k,v in BEND.items() if 0 not in k}
for i in range(1,5): B[(0,i)]=tuple(np.array(ROUND[i-1])-(poses.P[0,:3]+poses.P[i,:3])/2)+(0.,0.)
def jobsin():
    o=[]
    for i,j in [(0,k) for k in range(1,5)]+[(k,0) for k in range(1,5)]:
        last=-1
        for t,e,l in poses.weights(i,j):
            if t<last+.04: continue
            last=t; x,a=poses.at(e,l,B); f=np.degrees(2*np.arctan(np.exp(l@np.log(np.tan(np.radians(poses.P[:,5]/2)))))); o.append((NAMES[i],NAMES[j],round(t,3),*map(float,x),*map(float,a),float(f),l.copy(),0.,0.))
            if l[j]>.995: break
    return o
if __name__=='__main__':
    J=jobsin(); print(len(J),'frames'); init(); r=job(J[5]); print('one frame',r[0],r[1])
    with mp.Pool(10,init) as pool: Q_=pool.map(job,J,chunksize=4)
    bad=np.array([r[1] for r in Q_]); tri=sum(r[2] for r in Q_); np.savez_compressed(R+'out/_sharp_in.npz',tri=tri,bad=bad,key=np.array([str(r[0]) for r in Q_]))
    print('all frames: softer than .5 mean %.1f%% , .33 %.1f%% , .2 %.2f%%'%tuple(bad.mean(0)))
    for i in np.argsort(-bad[:,1])[:12]: print(Q_[i][0],'<.5 %.1f%%  <.33 %.1f%%  <.2 %.1f%%'%tuple(bad[i]))
    # by face: triangles of one island together
    tot=tri.sum(); T_=T; n=Nn; c=T_.mean(1); o={}
    for t in np.nonzero(tri)[0]:
        k=(int(isl[t]),); o.setdefault(k,[0,[]]); o[k][0]+=tri[t]; o[k][1].append(t)
    for k,(s,ts) in sorted(o.items(),key=lambda q:-q[1][0])[:32]:
        v=T_[ts].reshape(-1,3); m=n[ts].mean(0); print('island %5d  %4.1f%%  normal %s  x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f  tris %d group %d'%(k[0],100*s/tot,np.round(m,1),v[:,0].min(),v[:,0].max(),v[:,1].min(),v[:,1].max(),v[:,2].min(),v[:,2].max(),len(ts),grp[ts[0]]))
