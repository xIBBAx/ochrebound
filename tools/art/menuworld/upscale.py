# upscale.py <in.png> <out.png> <w> <h> : Real-ESRGAN x4plus for the ink, the painting itself for tooth and colour
import cv2, numpy as np, sys, subprocess, os
src,dst,W,H=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); T='/mnt/d/ochrebound-handoff/menu360/up/_in.png'; O='/mnt/d/ochrebound-handoff/menu360/up/_out.png'
i=cv2.imread(src); cv2.imwrite(T,i); w=lambda p:p.replace('/mnt/d/','D:\\').replace('/','\\')
subprocess.run(['./realesrgan-ncnn-vulkan.exe','-i',w(T),'-o',w(O),'-n','realesrgan-x4plus','-s','4','-t','192'],cwd='/mnt/d/ochrebound-tools/realesrgan',stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,check=True)
a=cv2.resize(i,(W,H),interpolation=cv2.INTER_LANCZOS4).astype(np.float32); b=cv2.resize(cv2.imread(O),(W,H),interpolation=cv2.INTER_AREA).astype(np.float32); os.remove(O)
b+=cv2.GaussianBlur(a,(0,0),18)-cv2.GaussianBlur(b,(0,0),18); cv2.imwrite(dst,np.clip(.65*b+.35*a+.5,0,255).astype(np.uint8)); print(dst,W,H)
