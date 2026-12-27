# endvaults.py : the arches of the bridge past the last house (x 61.93; arcade.py) become passages like all the others:
#   their outlines go to the game's own list (Resources/Atmosphere/bridge_vaults.json, stretch 2), and the metre of stone that stood in each of them goes out of out/east.bin
# in: out/_east.npz   out: bridge_vaults.json (its first twenty untouched), out/east.bin
import numpy as np, json, struct
J='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere/bridge_vaults.json'; END=61.9285
z=np.load('out/_east.npz',allow_pickle=True); v,t,n,p=[z[k] for k in 'vtnp']; i=4; seg=[]
while np.abs(n[i:i+4]-np.array([0,-1.,0])).max()<1e-6 and np.allclose(v[i:i+4,2],[0,0,1,1]): seg.append(v[i:i+4]); i+=4
last=i; runs=[[seg[0][0,:2],seg[0][1,:2]]]
for s in seg[1:]:
    if np.abs(s[0,:2]-runs[-1][-1]).max()<1e-6: runs[-1].append(s[1,:2])
    else: runs.append([s[0,:2],s[1,:2]])
own=[a for a in json.load(open(J))['arches'] if a['p'][0]<END]; new=[]
for r in runs:
    r=np.array(r); k=r[r[:,1]>.0295]; j=int(np.argmax(np.hypot(*(np.roll(k,-1,0)-k).T)))+1; k=np.roll(k,-j,0); k=k if k[0,0]<k[-1,0] else k[::-1]      # the widest gap is the foot
    L=np.r_[0,np.cumsum(np.hypot(*np.diff(k,axis=0).T))]; s=np.linspace(0,L[-1],46); k=np.c_[np.interp(s,L,k[:,0]),np.interp(s,L,k[:,1])]
    q=np.pad(k,((2,2),(0,0)),mode='edge'); k[1:-1]=(.25*q[1:-3]+.5*q[2:-2]+.25*q[3:-1])[1:-1]                                       # an arch, no polygon
    d=np.gradient(k,axis=0); d/=np.hypot(*d.T)[:,None]; k=k+np.c_[-d[:,1],d[:,0]]*.005                                                  # half a centimetre into the stone: no light between it and the edge of its opening
    o=np.concatenate([[[k[0,0],-1.05]],k,[[k[-1,0],-1.05]]]); new.append(dict(chunk=2,p=[round(float(x),4) for x in o.ravel()])); print('x %.2f..%.2f crown %.2f feet y %.3f %.3f'%(k[:,0].min(),k[:,0].max(),k[:,1].max(),k[0,1],k[-1,1]))
json.dump({'arches':own+new},open(J,'w')); print(len(own),'arches as they were,',len(new),'new')
keep=np.ones(len(v),bool); keep[4:last]=False; to=np.cumsum(keep)-1; tr=t[keep[t].all(1)]; assert len(t)-len(tr)==2*len(seg); tr=to[tr]
with open('out/east.bin','wb') as f: f.write(struct.pack('<ii',int(keep.sum()),tr.size)); [f.write(x.astype(q).tobytes()) for x,q in((v[keep],'<f4'),(n[keep],'<f4'),(p[keep],'<f4'),(tr,'<i4'))]
print('corners',len(v),'->',int(keep.sum()),'triangles',len(t),'->',len(tr))
