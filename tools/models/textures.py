"""Original, procedurally generated tileable textures (1 tile = 1 metre)."""
import numpy as np, os, sys
from PIL import Image
out=sys.argv[1]; os.makedirs(out,exist_ok=True)
N=512; rng=np.random.default_rng(7)
def noise(beta):
    f=np.fft.fftfreq(N)*N; r=np.hypot(*np.meshgrid(f,f)); r[0,0]=1e9
    a=np.fft.ifft2(np.fft.fft2(rng.normal(size=(N,N)))/r**beta).real
    return (a-a.mean())/a.std()
def save(n,rgb): Image.fromarray((np.clip(rgb,0,1)*255).astype('uint8')).save(f'{out}/{n}.png')
def normal(n,h,s):
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*s; dy=(np.roll(h,-1,0)-np.roll(h,1,0))*s
    v=np.dstack([-dx,dy,np.ones_like(h)]); v/=np.linalg.norm(v,axis=2,keepdims=True); save(n,v*.5+.5)
def ms(n,m,s): save(n,np.dstack([m,m,m,s]))
def tint(c,l): return np.array(c)[None,None]*l[...,None]
big,mid,fine=noise(1.6),noise(1.0),noise(.4)
# matt black signal paint, dusty
d=np.clip(.5+.12*big+.05*mid,0,1); dust=np.array([.30,.27,.23])
a=tint([.038,.039,.041],1+.025*fine); a=a+(dust-a)*(d**3*.02)[...,None]
save('SignalBlack_Albedo',a); normal('SignalBlack_Normal',mid*.3+fine*.15,.07); ms('SignalBlack_MetallicSmoothness',np.full((N,N),.65),np.clip(.1-.03*d,0,1))  # nearly black even in headlights
# aluminium paint / galvanised steel
a=tint([.42,.43,.43],1+.02*big+.015*mid+.008*fine); st=np.clip(big-1.1,0,1)[...,None]*.1
a=a*(1-st)+np.array([.36,.27,.20])*st
save('SignalSteel_Albedo',a); normal('SignalSteel_Normal',mid*.3+fine*.1,.07); ms('SignalSteel_MetallicSmoothness',np.full((N,N),.3),np.clip(.22+.015*mid-.1*st[...,0],0,1))  # low, or headlights blow it out
# concrete
pits=np.clip(fine-2.2,0,1)
a=tint([.53,.51,.47],1+.04*big+.03*mid+.02*fine-.2*pits)
save('SignalConcrete_Albedo',a); normal('SignalConcrete_Normal',mid*.5+fine*.4-pits*2,.2); ms('SignalConcrete_MetallicSmoothness',np.zeros((N,N)),np.full((N,N),.12))
# lens: concentric fresnel steps, neutral so the material colour tints it
y,x=np.mgrid[0:N,0:N]/(N-1)*2-1; r=np.hypot(x,y); saw=(r*14)%1
save('SignalLens_Albedo',np.repeat((.72+.28*saw)[...,None],3,2))
s=.35*np.where(r>1/14,1,0); v=np.dstack([x/np.maximum(r,1e-6)*s*(1-saw*.4),-y/np.maximum(r,1e-6)*s*(1-saw*.4),np.ones_like(r)])
v/=np.linalg.norm(v,axis=2,keepdims=True); save('SignalLens_Normal',v*.5+.5)

# Fresnel signal lens: concentric prisms around a plain centre. Lens UVs are planar, centre (.5,.5), radius .5.
y,x=(np.mgrid[0:N,0:N]+.5)/N*2-1; r=np.hypot(x,y)
RINGS,CENTRE=9,.28
s=np.clip((r-CENTRE)/(.96-CENTRE),0,1)*RINGS
ridge=np.where((r>CENTRE)&(r<.96),(s%1)**1.5,0)          # sawtooth profile of each prism
save('LensFresnel_Albedo',np.repeat((.72+.28*np.where((r>CENTRE)&(r<.96),ridge,.9))[...,None],3,2))
normal('LensFresnel_Normal',ridge,2.0)

# foundation bolts: dark oily rust, against pale concrete and grey steel
a=tint([.30,.15,.07],1+.12*mid+.08*fine)
save('SignalBolt_Albedo',a); normal('SignalBolt_Normal',mid*.3+fine*.2,.15); ms('SignalBolt_MetallicSmoothness',np.full((N,N),.35),np.full((N,N),.3))
# rust patches: mottled orange and dark brown
m=np.clip(.5+.3*mid+.2*fine,0,1)[...,None]
a=np.array([.22,.10,.05])*(1-m)+np.array([.46,.22,.08])*m
save('Rust_Albedo',a); normal('Rust_Normal',mid*.4+fine*.4,.4); ms('Rust_MetallicSmoothness',np.zeros((N,N)),np.full((N,N),.08))
