# storyfar.py : what lies behind the street when the menu looks down it, whole: one sky, and the far town in its mist (concepts/out/storyfar.png).
#   The Story painting had its own sky only between its houses, and those houses are not the street's: wherever the street's roofs stand elsewhere,
#   bits of that sky and of that town hung there with cut edges. Now the page has the whole distance on it, everywhere but on the room itself.
# in: concepts/out/storyfar.png out/story.png cond/story.npz cond/story_fringe.png   out: up/story_far.png (rgba, a: town), out/story.png
import sys; sys.path.insert(0,'/mnt/d/ochrebound-handoff/menu360/tools')
from lib import *; import subprocess, hashlib
raw=R+'concepts/out/storyfar.png'; big=R+'up/storyfar_x.png'; W,H=3840,2160; ss=lambda a,b,x:(lambda k:k*k*(3-2*k))(np.clip((x-a)/(b-a),0,1)); G=lambda a,s:cv2.GaussianBlur(a,(0,0),s)
if not os.path.exists(big) or os.path.getmtime(big)<os.path.getmtime(raw): subprocess.run([sys.executable,R+'tools/upscale.py',raw,big,str(W),str(H)],check=True)
F=cv2.imread(big).astype(np.float32); V=View('story'); L=V.layers(); near=cv2.resize(L['near'].astype(np.uint8),(W,H),interpolation=cv2.INTER_NEAREST)
# the town, apart from the sky: what differs from the mist of its own height
y=(np.arange(H)+.5)/H; x=(np.arange(W)+.5)/W; s=cv2.resize(F,(W//4,H//4),interpolation=cv2.INTER_AREA); row=np.median(s,1); row=cv2.GaussianBlur(row[:,None].astype(np.float32),(1,0),0,sigmaY=3) if 0 else cv2.GaussianBlur(row.astype(np.float32),(1,9),2); mist=np.repeat(cv2.resize(row[:,None],(1,H),interpolation=cv2.INTER_LINEAR).reshape(H,1,3),W,1)
d=np.abs(G(F,.8)-G(mist,2)).max(-1); band=ss(.655,.672,y)*(1-ss(.700,.716,y)); tall=np.zeros((H,W),np.float32)
for cx,w_,top in((.560,.022,.618),(.6935,.018,.606)): tall=np.maximum(tall,(np.abs(x-cx)<w_)[None]*(ss(top-.004,top,y)*(1-ss(.700,.716,y)))[:,None])
a=ss(9,30,d)*np.maximum(band[:,None],tall); a=cv2.morphologyEx(a.astype(np.float32),cv2.MORPH_CLOSE,np.ones((9,9),np.uint8)); n,l,st,_=cv2.connectedComponentsWithStats((a>.35).astype(np.uint8)); keep=np.isin(l,np.flatnonzero(st[:,4]>400)); keep=G(cv2.dilate(keep.astype(np.uint8),np.ones((13,13),np.uint8)).astype(np.float32),2); a=G(a*keep,.8)
a=G(cv2.erode((a>.5).astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(5,5))).astype(np.float32),.9)                      # to its own ink: a rim of sky round a tower would shine before the giant
print('the town covers %.2f%% of the page'%(100*(a>.5).mean()))
bank=(ss(.674,.738,y)*.86)[:,None]                                        # the mist it stands in lies before the giant's foot, and by night it is mist too, not sky with stars in it. (In the sky's cube only: on the page
cv2.imwrite(R+'up/story_far.png',np.dstack([F,np.maximum(a,bank)*255]).clip(0,255).astype(np.uint8))      #   it would stain the edges of what stands near)
# the page: the room as it was painted, and beside its edge whatever the painter let stick out past it; the distance everywhere else
page=R+'out/story.png'; src=R+'out/_story_in.png'; mark=R+'out/_story_in.txt'; md=lambda p:hashlib.md5(open(p,'rb').read()).hexdigest()
if story_page()==page: open(src,'wb').write(open(page,'rb').read())
P=cv2.imread(src,-1).astype(np.float32); assert P.shape==(H,W,4)
far0=cv2.resize((L['far']).astype(np.uint8),(W,H),interpolation=cv2.INTER_NEAREST)>0; dist=cv2.distanceTransform(1-near,cv2.DIST_L2,5); card=cv2.imread(R+'cond/story_fringe.png',0); card=cv2.dilate(cv2.resize(card,(W,H),interpolation=cv2.INTER_NEAREST),np.ones((5,5),np.uint8))>0
own=P[...,3]/255*(1-ss(26,60,dist))*far0*(~card)*(np.arange(W)[None]>2300); rim=near>0; own=np.where(rim,1,own)[...,None]                 # left of the gate nothing of the room stands before the sky
# The wall that ends the street on the right, its eaves, corbel and shutters, as they are drawn: traced along the ink (px of the 3840 x 2160 page).
# The mask had been guessed from what differs from the sky, and kept strips of sky before the giant's shoulder and lost pieces of the eaves.
import storyend as E_                                                       # the house ends where the solid house ends: past that line there is paving, the gate and the giant (storyend.py)
O=cv2.imread(R+'up/story.png').astype(np.float32); O=E_.ink(E_.paving(E_.front(O))[0]); EDGE=[(2637.5,470),(2645,478.3),(2650.8,481.3),(2640.8,488.3),(2639.2,495.8),(2641.7,503.3),(2650.8,510.8),(2652.5,512.5),(2644.2,518.3),(2642.2,525),(2645,534.2),(2651.7,540.8),(2655.8,543.3),(2650,548.3),(2648.3,555.8),(2650.8,564.2),(2659.2,571.3),(2660,572.5),(2652.5,579.2),(2651.2,586.7),(2654.2,594.2),(2662.5,600),(2661.7,601.2),(2656.3,606.7),(2655.3,614.2),(2658.3,622.5),(2664.2,628.3),(2669.2,629.7),(2673.3,627.5),(2675.3,623.3),(2677.5,625.8),(2680,630),(2683.3,632),(2686.7,631.2),(2710.8,621.7),(2712.5,634.2),(2715.5,653.3),(2717.5,661.7),(2721.7,665.3),(2726.7,665.5),(2753.3,661.3),(2788.,660.4)]
FLOOR=1746; EDGE+=[(float(E_.xe(y_)),float(y_)) for y_ in np.arange(664,2161,4.)]+[(float(E_.xe(2164.)),2164.)]
BX0,BX1,BY=2540,3150,2160; wall=np.zeros((BY*4,(BX1-BX0)*4),np.uint8); cv2.fillPoly(wall,[np.int32((np.float32(EDGE+[(3170,2164),(3170,470)])-[BX0-.5,-.5])*4)],255); wall[:662*4]=cv2.erode(wall,np.ones((5,5),np.uint8))[:662*4]
q=O[:480,BX0:BX1]; warm=((q[...,2]-q[...,0]>62)|(q.sum(-1)<300)).astype(np.uint8); warm=cv2.morphologyEx(warm,cv2.MORPH_CLOSE,np.ones((7,7),np.uint8)); warm=cv2.morphologyEx(warm,cv2.MORPH_OPEN,np.ones((5,5),np.uint8)); n_,l_,s_,_=cv2.connectedComponentsWithStats(warm); warm=np.maximum.accumulate(np.isin(l_,1+np.flatnonzero(s_[1:,4]>1500)).astype(np.uint8),1); wall[:474*4]=cv2.resize(warm[:474]*255,((BX1-BX0)*4,474*4),interpolation=cv2.INTER_LINEAR)     # up the tiles, from the ink outwards nothing is warm but they
wall=cv2.resize(wall,(BX1-BX0,BY),interpolation=cv2.INTER_AREA).astype(np.float32)/255; T_=np.zeros((H,W),np.float32); T_[:BY,BX0:BX1]=wall; box=np.zeros((H,W),bool); box[:BY,BX0:BX1]=True
low=np.arange(H)[:,None]>=FLOOR; T_=np.where(low&box,np.maximum(T_,own[...,0]),T_)                       # the lane itself stays the painting's
own=np.where(box,T_,own[...,0])[...,None]; src_=np.where(box[...,None],O,P[...,:3])
o=src_*own+F*(1-own); al=np.where(box,np.maximum(T_,a),np.where(rim,P[...,3]/255,np.maximum(own[...,0],a))); out=np.dstack([o,al*255]).clip(0,255).astype(np.uint8); cv2.imwrite(page,out); open(mark,'w').write(md(page)); np.save(R+'out/_story_own.npy',own[...,0].astype(np.float16))
v=out[...,:3].copy(); v[out[...,3]>128]=v[out[...,3]>128]//2+np.array([0,0,110],np.uint8); cv2.imwrite('/tmp/storyfar.jpg',cv2.resize(np.vstack([out[...,:3],v]),(1920,2160),interpolation=cv2.INTER_AREA),[1,90])
