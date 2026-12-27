# vaults.py : the outline of every arch of the arcade, from the holes in the street's own plates, for the passages behind them.
#   Leaves that hang into an opening are the plate's and stay in front; the stone behind them is a smooth arch.
# in: Resources/Atmosphere/bridge_depth*.png/.json    out: Resources/Atmosphere/bridge_vaults.json
import json, numpy as np, cv2
A='/mnt/d/ochrebound/unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere/'
J=json.load(open(A+'bridge_depth.json')); ppm=J['ppm']; y1=J['band_y'][1]; UP=4; arches=[]
for k,c in enumerate(J['chunks']):
    i4=cv2.imread(A+c['file']+'.png',-1).astype(np.float32); a=i4[...,3]/255; h,w=a.shape
    pale=((i4[...,:3].min(-1)>140)&(a>.02)|(a<.5)).astype(np.uint8); reach=cv2.dilate((a<.5).astype(np.uint8),np.ones((25,25),np.uint8)); n_,lb=cv2.connectedComponents(pale*reach); far=np.unique(lb[a<.5]); a=np.where(np.isin(lb,far[far>0]),0,a)      # daylight painted at the edge of the hole belongs to the hole sx=w/c['tex'][2]; sy=h/c['tex'][3]; top=c['tex'][1]+c['tex'][3]
    sx=w/c['tex'][2]; sy=h/c['tex'][3]; top=c['tex'][1]+c['tex'][3]; foot=int(np.floor((top-0.03)*sy)); a=a[:foot]; a=np.concatenate([a,np.repeat(a[-1:],24,0)])          # each pier goes straight on down
    b=cv2.resize(a,None,fx=UP,fy=UP,interpolation=cv2.INTER_CUBIC); hole=(b<.5).astype(np.uint8); d=lambda r:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,2*r+1)); P=80
    hole=cv2.copyMakeBorder(hole,P,P,P,P,cv2.BORDER_REPLICATE); hole[:P]=0; hole=cv2.morphologyEx(cv2.morphologyEx(hole,cv2.MORPH_CLOSE,d(int(.10*ppm*UP))),cv2.MORPH_OPEN,d(int(.12*ppm*UP))); f=cv2.GaussianBlur(hole.astype(np.float32),(0,0),.045*ppm*UP); f=f[P:-P,P:-P]
    n,lab=cv2.connectedComponents((f>.5).astype(np.uint8))
    for i in range(1,n):
        m=lab==i; xs=np.nonzero(m[foot*UP-UP])[0]
        if len(xs)<.4*ppm*UP: continue
        cx=xs.mean()/UP/sx+c['tex'][0]
        if not c['quad'][0]<=cx<c['quad'][1]: continue
        L=[];lv=.42                                                   # a finger's breadth inside the stone, so that no light shows between
        for r in range(foot*UP-1,-1,-2):                              # up the left side and down the right, to the hundredth of a pixel
            row=f[r]; q=np.nonzero((row>lv)&m[r])[0]
            if not len(q): break
            x0,x1_=q[0],q[-1]; l=x0-min(1,(row[x0]-lv)/max(row[x0]-row[x0-1],1e-4)) if x0>0 else x0; g=x1_+min(1,(row[x1_]-lv)/max(row[x1_]-row[x1_+1],1e-4)) if x1_+1<len(row) else x1_
            L.append((l,g,r))
        l_=[(p[0],p[2]) for p in L]; r_=[(p[1],p[2]) for p in L[::-1]]; pts=np.array(l_+r_,np.float64)
        if pts[0,0]<4 or pts[-1,0]>w*UP-4: print('cut by the plate end',round(cx,2)); 
        pts=np.c_[(pts[:,0]+.5)/UP/sx+c['tex'][0], top-(pts[:,1]+.5)/UP/sy]
        s=np.r_[0,np.cumsum(np.hypot(*np.diff(pts,axis=0).T))]; t=np.linspace(0,s[-1],max(24,int(s[-1]/.05))); pts=np.c_[np.interp(t,s,pts[:,0]),np.interp(t,s,pts[:,1])]
        g=np.array([.06,.24,.40,.24,.06]); q=np.pad(pts,((2,2),(0,0)),'edge'); mid=np.stack([np.convolve(q[:,j],g,'valid') for j in(0,1)],1); pts[2:-2]=mid[2:-2]
        pts=np.r_[[[pts[0,0],-1.05]],pts,[[pts[-1,0],-1.05]]]; arches.append(dict(chunk=k,p=[round(float(v),4) for v in pts.ravel()])); print(k,'x %.2f..%.2f top %.2f points %d'%(pts[:,0].min(),pts[:,0].max(),pts[:,1].max(),len(pts)))
arches.sort(key=lambda a:a['p'][0]); json.dump(dict(arches=arches),open(A+'bridge_vaults.json','w'),separators=(',',':')); print(len(arches),'arches')
im=[]
for k,c in enumerate(J['chunks']):
    i=cv2.imread(A+c['file']+'.png',-1); a=i[...,3:]/255.; i=cv2.resize((i[...,:3]*a+np.array([200,0,200])*(1-a)).astype(np.uint8),None,fx=3,fy=3); sx=i.shape[1]/c['tex'][2]; sy=i.shape[0]/c['tex'][3]
    for r in arches:
        if r['chunk']==k: p=np.array(r['p']).reshape(-1,2); cv2.polylines(i,[np.round(np.c_[(p[:,0]-c['tex'][0])*sx,(c['tex'][1]+c['tex'][3]-p[:,1])*sy]*16).astype(np.int32)],False,(255,255,0),2,cv2.LINE_AA,4)
    im+= [i[:,:3800],i[:,3800:][:, :3800]]
w_=max(x.shape[1] for x in im); cv2.imwrite('/tmp/va.jpg',cv2.resize(np.vstack([cv2.copyMakeBorder(x,0,8,0,w_-x.shape[1],0) for x in im]),None,fx=.52,fy=.52,interpolation=cv2.INTER_AREA))
# scraps of the old backdrop left standing in the openings (the painter saw daylight through them): a mask, on the plates' own metres, of what the
# stone of the passage has to cover once the view turns. Leaves are not scraps.
for k,c in enumerate(J['chunks']):
    i=cv2.imread(A+c['file']+'.png',-1).astype(np.float32); h,w=i.shape[:2]; sx=w/c['tex'][2]; sy=h/c['tex'][3]; top=c['tex'][1]+c['tex'][3]; m=np.zeros((h*4,w*4),np.uint8)
    for r in arches:
        p=np.array(r['p']).reshape(-1,2); cv2.fillPoly(m,[np.round(np.c_[(p[:,0]-c['tex'][0])*sx,(top-p[:,1])*sy]*4*16).astype(np.int32)],255,cv2.LINE_AA,4)
    m=cv2.resize(m,(w,h),interpolation=cv2.INTER_AREA).astype(np.float32)/255; b,g,rr,a=[i[...,j] for j in range(4)]; leaf=(g>=rr*.90)&(b<g*.80)&(rr<215)
    leaf=cv2.dilate(cv2.morphologyEx(leaf.astype(np.uint8),cv2.MORPH_OPEN,np.ones((2,2),np.uint8)),np.ones((3,3),np.uint8)); s=np.where((a>5)&(leaf==0),1.,0.).astype(np.float32); s=cv2.GaussianBlur(cv2.dilate(s,np.ones((3,3),np.uint8)),(0,0),.6)*m*(1-cv2.GaussianBlur(leaf.astype(np.float32),(0,0),.6))
    cv2.imwrite(A+f'bridge_scraps_{k}.png',(s*255).astype(np.uint8)); n_,_,st_,_=cv2.connectedComponentsWithStats((s>.4).astype(np.uint8)); print('scraps',k,int((s>.4).sum()))
    al=i[...,3:]/255; o=i[...,:3]*al+np.array([200,0,200])*(1-al); o=np.where(s[...,None]>.4,np.array([255,255,0]),o); v=o.astype(np.uint8); cv2.imwrite(f'/tmp/sc{k}.png',np.vstack([cv2.resize(v[:,j*w//3:(j+1)*w//3],(1700,int(h*1700/(w//3)))) for j in range(3)]))
