# sills_sheet.py : the clean sheet of sill stone (up/sills.png, second bay), in metres, for whoever needs a piece of bare stone in the Options painting's own hand
from lib import *
S={}
def stone(X,dens):
    if 'B' not in S: B=cv2.imread(R+'up/sills.png').astype(np.float32); k=B.shape[0]/1254; S['B']=B[int(455*k):int(795*k),int(330*k):int(700*k)]; S['pm']=1254/2.8*k      # between the pier's shadow and the joint: bare stone in the sun
    B,pm=S['B'],S['pm']; f=min(dens/pm,1.); b=B if f>.8 else cv2.resize(B,None,fx=f,fy=f,interpolation=cv2.INTER_AREA); f=b.shape[1]/B.shape[1]; h,w=b.shape[:2]; m=lambda a,n:np.abs((a%(2*n-2))-(n-1)).astype(np.float32); return cv2.remap(b,m((X[...,0]-6.45)*pm*f,w),m((-7.79-X[...,2])*pm*f,h),cv2.INTER_CUBIC)
