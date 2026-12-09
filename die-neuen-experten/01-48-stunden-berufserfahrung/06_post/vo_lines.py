# Cut the VO take into script lines, tighten internal pauses, slight tempo lift.
import numpy as np, soundfile as sf, subprocess, json, sys
SRC="/tmp/claude-0/s/983644612364/scratchpad/vo48.wav"
TEMPO=float(sys.argv[1]) if len(sys.argv)>1 else 1.06
MAXGAP=0.30
lines={"L01":(0.0,4.6),"L02":(5.40,9.70),"L03":(10.10,13.50),"L04":(14.0,17.30),"L05":(17.9,23.65),
"L06":(23.95,29.40),"L07":(30.05,34.35),"L08a":(34.8,35.85),"L08b":(36.3,37.85),"L09":(38.55,41.95),"L10":(42.3,46.5)}
a,sr=sf.read(SRC)
win=int(0.02*sr)
out={}
for k,(s,e) in lines.items():
    x=a[int(s*sr):int(e*sr)].copy()
    # energy envelope
    n=len(x)//win; env=np.array([np.sqrt(np.mean(x[i*win:(i+1)*win]**2)) for i in range(n)])
    thr=max(env.max()*0.03, 1e-4); quiet=env<thr
    # trim lead/tail silence to 60 ms
    nz=np.where(~quiet)[0]; st=max(nz[0]-3,0); en=min(nz[-1]+4,n)
    keep=[]; i=st
    while i<en:
        if quiet[i]:
            j=i
            while j<en and quiet[j]: j+=1
            run=j-i; maxr=int(MAXGAP/0.02)
            if run>maxr:
                keep.append((i, i+maxr//2)); keep.append((j-maxr//2, j))
            else: keep.append((i,j))
            i=j
        else:
            j=i
            while j<en and not quiet[j]: j+=1
            keep.append((i,j)); i=j
    segs=[x[p*win:q*win] for p,q in keep]
    # short crossfades
    y=segs[0]
    for sgm in segs[1:]:
        f=min(int(0.01*sr),len(y),len(sgm))
        if f>0:
            r=np.linspace(0,1,f); y=np.concatenate([y[:-f], y[-f:]*(1-r)+sgm[:f]*r, sgm[f:]])
        else: y=np.concatenate([y,sgm])
    tmp=f"vo_lines/{k}_raw.wav"; sf.write(tmp,y,sr)
    subprocess.run(["ffmpeg","-loglevel","error","-y","-i",tmp,"-af",f"atempo={TEMPO}",f"vo_lines/{k}.wav"],check=True)
    d=len(sf.read(f"vo_lines/{k}.wav")[0])/sr; out[k]=round(d,3)
json.dump(out,open("vo_lines/durations.json","w"),indent=1)
print(out, "total", round(sum(out.values()),2))
