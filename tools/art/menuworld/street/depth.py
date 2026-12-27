# depth.py : the four sheets' depth pictures laid together over the row, on one scale -> street/d.npy (float32, row px; bigger = nearer; nan where nothing is painted)
import sys; sys.path[:0]=['/mnt/d/ochrebound-handoff/menu360/tools/street']
import cv2,numpy as np
from strow import R,A,PPU,TOP,X0,W,H,SHEETS,px,m
if __name__=='__main__':
    P=[]
    for k,(f,x) in enumerate(SHEETS): a=cv2.imread(A+f,-1)[...,3]; d=np.load(R+f'street/dep_{k}_0.npy'); P.append((int(round((x-X0)*PPU)),a,d)); print(k,a.shape,d.shape)
    s={1:(1.,0.)}
    def tie(a,b):
        """lay b's depth on a's by what both show"""
        ua,A_,Da=P[a]; ub,B_,Db=P[b]; l=max(ua,ub); r=min(ua+A_.shape[1],ub+B_.shape[1]); h=min(A_.shape[0],B_.shape[0]); i=(slice(0,h,4),slice(l-ua,r-ua,4)); j=(slice(0,h,4),slice(l-ub,r-ub,4)); ok=(A_[i]>250)&(B_[j]>250)&(np.abs(cv2.imread(A+SHEETS[a][0],-1)[i][...,:3].astype(int)-cv2.imread(A+SHEETS[b][0],-1)[j][...,:3].astype(int)).sum(-1)<60); x,y=Db[j][ok],(Da[i]*s[a][0]+s[a][1])[ok]
        for it in range(6):
            q=np.polyfit(x,y,1); e=np.abs(np.polyval(q,x)-y); k=e<np.percentile(e,80); x,y=x[k],y[k]
        s[b]=tuple(q); print(a,b,'alike',ok.sum(),'->',q,'left %.3f'%np.abs(np.polyval(q,x)-y).mean())
    tie(1,0); tie(1,2); tie(2,3)
    D=np.full((H,W),np.nan,np.float32); C=np.zeros((H,W),np.float32)
    for k,(u,a,d) in enumerate(P):                                         # the sheet on top is the one that is seen; over eighty px either side of its edge the two go over into one another
        w=min(a.shape[1],W-u); h=a.shape[0]; e=np.minimum(cv2.distanceTransform((a[:,:w]>128).astype(np.uint8),cv2.DIST_L2,5)/80.,1.); v=d[:,:w]*s[k][0]+s[k][1]; o=D[:h,u:u+w]; old=np.isfinite(o); new=a[:,:w]>40; mix=np.where(old&new,np.where(old,o,0)*(1-e)+v*e,np.where(new,v,o)); D[:h,u:u+w]=mix
    np.save(R+'street/d.npy',D); l,u=np.nanpercentile(D,[1,99]); print('from',l,'to',u); o=cv2.applyColorMap((np.nan_to_num((D-l)/(u-l)).clip(0,1)*255).astype(np.uint8),cv2.COLORMAP_TURBO); o[~np.isfinite(D)]=0
    rows=[cv2.resize(o[150:1700,i:i+4400],(1900,669),interpolation=cv2.INTER_AREA) for i in range(0,W-4000,4344)]; cv2.imwrite('/tmp/w/d_row.jpg',np.vstack(rows),[1,88])
    # the ground before the houses: what the network says against how far a level floor is at that height in the picture (eye 3.807, floor 2.054 under it)
    for x0 in range(15,62,3):
        a,b=[int(px(k,0)[0]) for k in(x0,x0+3)]; o=[]
        for y in(1.86,1.9,1.94,1.98,2.02,2.06): v=int(px(0,y)[1]); q=D[v-2:v+3,a:b]; o.append('%.2f'%np.nanmedian(q))
        print(x0,'d on rows y 1.86..2.06:',*o,' quay front',*['%.2f'%np.nanmedian(D[int(px(0,y)[1])-2:int(px(0,y)[1])+3,a:b]) for y in(1.0,1.2,1.35,1.6,1.75)])
