# lama.py : fill(img bgr u8, mask bool) -> bgr u8 ; works on a square window round the hole, 512 px
import cv2, numpy as np, onnxruntime as ort
_s=None
def fill(img,mask,pad=1.0,grow=3):
    global _s
    if _s is None: _s=ort.InferenceSession('/mnt/d/ochrebound-tools/models/lama_fp32.onnx',providers=['CPUExecutionProvider'])
    m=cv2.dilate(mask.astype(np.uint8),np.ones((2*grow+1,)*2,np.uint8)); ys,xs=np.nonzero(m); H,W=m.shape; cx,cy=(xs.min()+xs.max())//2,(ys.min()+ys.max())//2; r=int(max(xs.max()-xs.min(),ys.max()-ys.min())*(.5+pad*.5))+16; r=min(r,min(H,W)//2)
    x0=int(np.clip(cx-r,0,W-2*r)); y0=int(np.clip(cy-r,0,H-2*r)); c=img[y0:y0+2*r,x0:x0+2*r]; k=m[y0:y0+2*r,x0:x0+2*r]
    a=cv2.resize(c,(512,512),interpolation=cv2.INTER_AREA if r>256 else cv2.INTER_CUBIC)[...,::-1].astype(np.float32)/255; b=(cv2.resize(k.astype(np.float32),(512,512))>.01).astype(np.float32)
    n=[i.name for i in _s.get_inputs()]; o=_s.run(None,{n[0]:a.transpose(2,0,1)[None],n[1]:b[None,None]})[0][0].transpose(1,2,0); o=o if o.max()>2 else o*255
    o=cv2.resize(o[...,::-1].astype(np.float32),(2*r,2*r),interpolation=cv2.INTER_CUBIC); w=cv2.GaussianBlur(k.astype(np.float32),(0,0),1.5)[...,None]; w=np.maximum(w,k[...,None]); out=img.copy(); out[y0:y0+2*r,x0:x0+2*r]=np.clip(c*(1-w)+o*w+.5,0,255).astype(np.uint8); return out
