import numpy as np, sys, time
from PIL import Image
from scipy.ndimage import gaussian_filter
from mats import MATS
TEX='/home/claude/work/tex'
_cache={}
def tex(name, suffix):
    k=name+suffix
    if k not in _cache:
        try: _cache[k]=np.asarray(Image.open(f'{TEX}/{name}_{suffix}.png').convert('RGBA'),np.float32)/255
        except Exception: _cache[k]=None
    return _cache[k]
def sample(t, uv, point=False):
    H,W=t.shape[:2]
    u=uv[:,0]*W-0.5; v=(1-uv[:,1])*H-0.5
    if point:
        return t[np.floor(v+0.5).astype(int)%H, np.floor(u+0.5).astype(int)%W]
    x0=np.floor(u).astype(int); y0=np.floor(v).astype(int); fx=(u-x0)[:,None]; fy=(v-y0)[:,None]
    g=lambda yy,xx:t[yy%H,xx%W]
    return (g(y0,x0)*(1-fx)+g(y0,x0+1)*fx)*(1-fy)+(g(y0+1,x0)*(1-fx)+g(y0+1,x0+1)*fx)*fy

def look(eye,target,up=(0,1,0)):
    eye=np.array(eye,float); f=np.array(target,float)-eye; f/=np.linalg.norm(f)
    r=np.cross(f,up); r/=np.linalg.norm(r); u=np.cross(r,f)
    return eye,r,u,f

def render(parts, shift, eye, target, fov=38, W=1600, H=900, ss=2, out='out.png', floor=True):
    t0=time.time()
    Ws,Hs=W*ss,H*ss
    eye_,r,u,f=look(eye,target)
    # gather
    P=[];N=[];UV=[];F=[];MID=[];off=0
    names=list(MATS.keys())
    for (j,m),chunks in parts.items():
        for c in chunks:
            P.append(c['P']+shift);N.append(c['N']);UV.append(c['UV']);F.append(c['F']+off);MID.append(np.full(len(c['F']),names.index(m)));off+=len(c['P'])
    P=np.vstack(P);N=np.vstack(N);UV=np.vstack(UV);F=np.vstack(F);MID=np.concatenate(MID)
    rel=P-eye_; cx=rel@r; cy=rel@u; cz=rel@f
    tf=np.tan(np.radians(fov)/2); asp=W/H
    sx=(cx/(cz*tf*asp)*0.5+0.5)*Ws; sy=(0.5-cy/(cz*tf)*0.5)*Hs
    # backface cull
    a,b,c=F[:,0],F[:,1],F[:,2]
    area=(sx[b]-sx[a])*(sy[c]-sy[a])-(sx[c]-sx[a])*(sy[b]-sy[a])
    ok=(cz[a]>0.3)&(cz[b]>0.3)&(cz[c]>0.3)&(area!=0)
    zbuf=np.full((Hs,Ws),1e9,np.float32); tid=np.full((Hs,Ws),-1,np.int32)
    L0=np.zeros((Hs,Ws),np.float32); L1=np.zeros((Hs,Ws),np.float32)
    order=np.where(ok)[0]
    for t in order:
        i0,i1,i2=F[t]
        x0,y0,x1,y1,x2,y2=sx[i0],sy[i0],sx[i1],sy[i1],sx[i2],sy[i2]
        # winding-agnostic: cull by normal vs view instead
        xa=int(max(np.floor(min(x0,x1,x2)),0)); xb=int(min(np.ceil(max(x0,x1,x2)),Ws-1))
        ya=int(max(np.floor(min(y0,y1,y2)),0)); yb=int(min(np.ceil(max(y0,y1,y2)),Hs-1))
        if xb<xa or yb<ya: continue
        gx,gy=np.meshgrid(np.arange(xa,xb+1)+0.5,np.arange(ya,yb+1)+0.5)
        den=(y1-y2)*(x0-x2)+(x2-x1)*(y0-y2)
        if den==0: continue
        l0=((y1-y2)*(gx-x2)+(x2-x1)*(gy-y2))/den
        l1=((y2-y0)*(gx-x2)+(x0-x2)*(gy-y2))/den
        l2=1-l0-l1
        m=(l0>=0)&(l1>=0)&(l2>=0)
        if not m.any(): continue
        # perspective-correct depth: interpolate 1/z
        iz=l0/cz[i0]+l1/cz[i1]+l2/cz[i2]
        z=1/np.maximum(iz,1e-9)
        sub=zbuf[ya:yb+1,xa:xb+1]
        m&=z<sub
        if not m.any(): continue
        sub[m]=z[m]; tid[ya:yb+1,xa:xb+1][m]=t
        L0[ya:yb+1,xa:xb+1][m]=l0[m]; L1[ya:yb+1,xa:xb+1][m]=l1[m]
    print('raster',round(time.time()-t0,1),'s')
    # shading
    img=np.zeros((Hs,Ws,3),np.float32); emis=np.zeros((Hs,Ws,3),np.float32)
    # background
    yy,xx=np.mgrid[0:Hs,0:Ws]
    ndcx=((xx+0.5)/Ws-0.5)*2*tf*asp; ndcy=(0.5-(yy+0.5)/Hs)*2*tf
    ray=f[None,None,:]+ndcx[...,None]*r+ndcy[...,None]*u; ray/=np.linalg.norm(ray,axis=2,keepdims=True)
    g=np.clip(0.5+0.5*ray[...,1],0,1)
    bg=np.stack([0.008+0.02*g,0.01+0.025*g,0.02+0.05*g],-1).astype(np.float32)
    if floor:
        with np.errstate(divide='ignore',invalid='ignore'):
            tt=-eye_[1]/ray[...,1]
        hit=(ray[...,1]<-0.001)&(tt>0)
        px=eye_[0]+ray[...,0]*tt; pz=eye_[2]+ray[...,2]*tt
        grid=((np.abs(px%2-1)>0.97)|(np.abs(pz%2-1)>0.97)).astype(np.float32)
        fade=np.exp(-np.sqrt(px**2+pz**2)/40)
        fl=np.stack([0.02+0.0*fade,0.022+0*fade,0.04+0*fade],-1)+grid[...,None]*fade[...,None]*np.array([0.08,0.04,0.18])
        bg=np.where(hit[...,None],fl,bg).astype(np.float32)
    img[:]=bg
    msk=tid>=0
    ids=tid[msk]; l0=L0[msk]; l1=L1[msk]; l2=1-l0-l1
    a,b,c=F[ids,0],F[ids,1],F[ids,2]
    iw0,iw1,iw2=1/cz[a],1/cz[b],1/cz[c]
    q0,q1,q2=l0*iw0,l1*iw1,l2*iw2; qs=q0+q1+q2; q0/=qs;q1/=qs;q2/=qs
    uv=UV[a]*q0[:,None]+UV[b]*q1[:,None]+UV[c]*q2[:,None]
    nn=N[a]*q0[:,None]+N[b]*q1[:,None]+N[c]*q2[:,None]; nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-9
    pp=P[a]*q0[:,None]+P[b]*q1[:,None]+P[c]*q2[:,None]
    # face normal for double-sided fix
    v=eye_-pp; v/=np.linalg.norm(v,axis=1,keepdims=True)
    flip=(nn*v).sum(1)<0; nn[flip]*=-1
    mid=MID[ids]
    col=np.zeros((len(ids),3),np.float32); em=np.zeros_like(col); metal=np.zeros(len(ids),np.float32); smooth=np.zeros(len(ids),np.float32)
    for k,nm in enumerate(names):
        s=mid==k
        if not s.any(): continue
        d=MATS[nm]; tb=tex(d['tex'],'BaseColor'); ms=tex(d['tex'],'MetalSmooth'); te=tex(d['tex'],'Emission')
        pt=(d['tex']=='PP_Glow')
        col[s]=sample(tb,uv[s],pt)[:,:3]*np.array(d['tint'],np.float32)
        m_=sample(ms,uv[s],pt); metal[s]=m_[:,0]; smooth[s]=m_[:,3]
        if te is not None and d['emis']: em[s]=sample(te,uv[s],pt)[:,:3]*d['emis']
    ld=np.array([0.5,0.8,0.55]); ld/=np.linalg.norm(ld)
    nl=np.clip((nn*ld).sum(1),0,1)
    fill=np.clip((nn*np.array([-0.7,0.2,0.4])).sum(1),0,1)*0.25
    hemi=0.10+0.14*(nn[:,1]*0.5+0.5)
    hv=ld+v; hv/=np.linalg.norm(hv,axis=1,keepdims=True)
    spec=np.clip((nn*hv).sum(1),0,1)**(8+smooth*120)*(0.2+smooth*0.9)
    refl=2*(nn*v).sum(1,keepdims=True)*nn-v
    envc=np.clip(0.1+0.5*refl[:,1:2],0,1)*np.array([0.45,0.5,0.85])
    diff=col*(hemi+nl*0.85+fill)[:,None]*(1-metal*0.6)[:,None]
    sh=diff+spec[:,None]*(0.3+0.7*metal[:,None])+col*envc*metal[:,None]*smooth[:,None]*1.2
    img[msk]=sh; emis[msk]=em
    # depth fog
    zz=zbuf[msk]; img[msk]=img[msk]*np.exp(-zz/180)[:,None]+bg[msk]*(1-np.exp(-zz/180))[:,None]
    img=img+emis
    # bloom
    b1=np.stack([gaussian_filter(np.clip(emis[...,i],0,2),4*ss) for i in range(3)],-1)
    b2=np.stack([gaussian_filter(np.clip(emis[...,i],0,2),14*ss) for i in range(3)],-1)
    img=img+b1*0.9+b2*0.9
    img=1-np.exp(-img*1.1)           # tone map
    img=img**(1/2.2)
    im=Image.fromarray((np.clip(img,0,1)*255).astype(np.uint8)).resize((W,H),Image.LANCZOS)
    im.save(out); print('saved',out,round(time.time()-t0,1),'s')
