# front.py (after.py) : the front of the house next door. It is only ever seen along its own length, from less than half a metre before it (every turn to and from the Story),
#   and that is just how the Story painting saw it: laid on the wall by its own projection the picture is enlarged by a fifth at most. So the wall wears the painting, ivy and all,
#   and where the painting's frame ends the same plaster, door post and door go on down to the ground.
from eye import *
import sheets
ZF=-7.679; X0,X1,Y0,Y1=12.77,18.565,-.8,8.254; PM=360
def run(A,pg,q):
    V=View('story'); st=cv2.imread(R+'out/story.png')[...,:3].astype(np.float32); h,w=st.shape[:2]; P=Plane(pg,2,ZF,X0-.03,X1+.03,-1.02,Y1+.12,PM); x=np.clip(P.A,X0+.03,X1-.62)      # (its last pixels at either end are the outline and the sky beyond)
    u,v,_=V.project(np.stack([x,np.minimum(P.B,Y1-.02),np.full_like(x,ZF)],-1)); r=v*h-.5; new=look(st,u*w-.5,np.clip(r,0,h-1)); low=h-12.      # the frame's last rows are the paper's worn edge
    cut=(r>low).argmax(0); base=np.mean([new[np.maximum(cut-d,0),np.arange(P.w)] for d in range(3,37)],0)                                         # each column's own colour just over the frame's edge
    c=lambda x:int((x-X0+.03)*PM); base=base.astype(np.float32); wall=base[c(13.27):c(13.52)].mean(0); k=np.clip((14.10-x[0])/.10,0,1)[:,None]; base=base*(1-k)+wall*k      # bare plaster up to the door's stone: no ivy grows down there
    k=np.log(np.maximum(x-V.e[0],.5))*abs(ZF-V.e[2]); g=sheets.lay_on('plaster',k,-P.B,2.4/2048,PM*4); g=1+(g/np.maximum(cv2.GaussianBlur(g,(0,0),40),1)-1)*.8      # grain as it looks along a wall
    down=np.maximum(np.arange(P.h)[:,None]-cut[None],0)/PM; ext=base[None]*g*(1-.28*np.clip(down/2.6,0,1))[...,None]; m=np.clip((r-(low-26))/26,0,1); m=(m*m*(3-2*m))[...,None]; new=new*(1-m)+ext*m
    d=np.maximum(P.B+.3,0); new*=(1-.42*np.exp(-(d/.10)**1.1)*(r>low))[...,None]; P.write(A,np.clip(new,0,255).astype(np.float32),np.ones((P.h,P.w),np.float32))
    cv2.imwrite(R+'out/_front.jpg',np.clip(new,0,255).astype(np.uint8)); print('front: the painting reaches down to y %.2f at the near corner, %.2f at the far one'%(P.b1-cut[12]/PM,P.b1-cut[-14]/PM))
