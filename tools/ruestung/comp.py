import json,re,sys
from PIL import Image
A='/home/user/Iphone/prototype/assets/'
L=json.loads(re.sub(r'^window\.LAY = |;\s*$','',open(A+'layers.js').read())); PZ=json.load(open('pk/pz.json'))
def frame(an,r,c,t,pieces=True):
    cols,rows,cell,bc=L['an'][an]; idx=r*cols+c; out=Image.new('RGBA',(cell,cell))
    o=L['off']['hb_'+an][idx]; sh=Image.open(A+'hb%s_%s.webp'%(t,an)); out.alpha_composite(sh.crop((c*bc,r*bc,(c+1)*bc,(r+1)*bc)),tuple(o))
    hc=L['hc']; ho=L['off']['hh_'+an][idx]; hh=Image.open(A+'hh_%s.webp'%an); y0=0*rows*hc
    out.alpha_composite(hh.crop((c*hc,y0+r*hc,(c+1)*hc,y0+(r+1)*hc)),tuple(ho))
    if pieces:
        f='s' if int(t)<3 else 'p'
        for k in ['leg_%s_0','leg_%s_1','boot_%s_0','boot_%s_1','sh_%s_0','sh_%s_1','helm_%s']:
            k=k%f; w,h,offs=PZ[k][an]; im=Image.open('pk/pz_%s%s_%s.webp'%(k,t,an)); out.alpha_composite(im.crop((c*w,r*h,(c+1)*w,(r+1)*h)),tuple(offs[idx]))
    return out
rows=[]
for an,r,c in [('idle',1,0),('run',3,4),('atk',6,6)]:
    ims=[frame(an,r,c,'0',False)]+[frame(an,r,c,str(t)) for t in range(6)]
    cell=ims[0].size[0]; strip=Image.new('RGB',(7*300,300),(52,48,44))
    for i,im in enumerate(ims): strip.paste(im.crop(((cell-300)//2,(cell-300)//2-20,(cell+300)//2,(cell+300)//2-20)),(i*300,0),im.crop(((cell-300)//2,(cell-300)//2-20,(cell+300)//2,(cell+300)//2-20)))
    rows.append(strip)
o=Image.new('RGB',(2100,900)); [o.paste(s,(0,i*300)) for i,s in enumerate(rows)]; o.save('comp.png'); o.resize((1050,450)).save('comp_small.png')
