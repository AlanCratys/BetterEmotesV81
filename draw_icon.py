from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
S=5
bg="#0c131b"
ink="#fbf5de"
accent="#c299ff"
im=Image.new("RGB",(256*S,256*S),bg)
d=ImageDraw.Draw(im)
def pts(p):return [(int(x*S),int(y*S)) for x,y in p]
def line(p,c,w):d.line(pts(p),c,w*S,joint="curve")
def disc(x,y,r,c):d.ellipse(pts([(x-r,y-r),(x+r,y+r)]),fill=c)
def poly(p,c):d.polygon(pts(p),c)
def label(x,y,t,size,c,tracking):
 f=ImageFont.truetype('consolab.ttf',size*S)
 for ch in t:
  d.text((x*S,y*S),ch,font=f,fill=c,anchor='ls')
  x+=f.getlength(ch)/S+tracking
for v in range(0,257,16):
 line([(v,0),(v,256)],'#17202a',1)
 line([(0,v),(256,v)],'#17202a',1)
for a,b in [(0,9),(209,256)]:d.rectangle((0,a*S,256*S,b*S),fill=accent)
label(14,29,'ALAN / TEAM',16,ink,0.9)
label(181,29,'V81.04',16,accent,0)
for x,i in [(19,1),(237,-1)]:
 for y,j in [(46,1),(194,-1)]:line([(x+20*i,y),(x,y),(x,y+20*j)],accent,4)
def box(x,y,u,v,r,c,b=None,w=0):
 d.rounded_rectangle(pts([(x,y),(u,v)]),radius=r*S,fill=c,outline=b,width=w*S)
orange='#ff893e'
rust='#ce4b22'
metal='#383653'
# Suit and shoulder harness
poly([(36,194),(40,159),(54,140),(83,129),(121,125),(162,142),(182,194)],orange)
poly([(37,194),(45,163),(67,148),(61,194)],rust)
poly([(65,137),(80,133),(91,194),(75,194)],bg)
poly([(126,135),(146,140),(130,194),(114,194)],bg)
box(88,164,117,181,2,ink,bg,3)
line([(94,172),(110,172)],bg,3)
box(68,120,140,150,12,bg)
# Helmet and respirator
box(53,52,148,143,39,orange,bg,5)
box(48,84,66,117,6,metal,bg,4)
box(62,75,152,122,20,bg)
box(71,82,145,111,13,metal)
poly([(77,102),(80,90),(88,87),(121,87),(113,94),(88,94)],ink)
poly([(119,94),(126,87),(136,87),(129,94)],accent)
box(87,113,135,143,10,metal,bg,5)
for x in [98,109,120]:line([(x,122),(x,133)],bg,5)
# Glove, back of hand facing viewer
poly([(145,194),(149,166),(202,166),(213,194)],orange)
box(145,159,207,180,4,accent,bg,5)
box(135,104,218,170,22,ink,bg,6)
box(162,47,188,135,12,ink,bg,6)
box(142,97,166,136,11,ink,bg,5)
box(184,97,206,136,11,ink,bg,5)
box(202,108,221,140,9,ink,bg,5)
box(155,125,209,151,6,ink)
box(127,119,151,150,11,ink,bg,5)
poly([(139,146),(151,143),(154,154),(174,158),(200,157),(199,164),(153,164)],'#d3bcf5')
for p in [[(149,77),(139,63)],[(199,77),(209,62)],[(200,88),(218,85)]]:line(p,accent,5)
label(15,244,'EMOTES',37,bg,6)
for x in [207,221,235]:poly([(x,245),(x+10,217),(x+17,220),(x+7,248)],bg)
im.resize((256,256),Image.Resampling.LANCZOS).save('thunderstore/icon.png')
Path('artifacts/Release100').mkdir(parents=True,exist_ok=True)
im.resize((64,64),Image.Resampling.LANCZOS).save('artifacts/Release100/thumb.png')
