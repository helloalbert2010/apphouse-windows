"""Redraw AppHouse.ico. Only this artwork step needs Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageColor

root = Path(__file__).resolve().parents[1]
s = 4
canvas = Image.new('RGBA', (s*256, s*256))
def rect(box, r, top, bottom, shade=(0,0,0,32), offset=2, blur=2, highlight=70):
    x,y,a,b = (int(value*s) for value in box)
    mask = Image.new('L',canvas.size)
    ImageDraw.Draw(mask).rounded_rectangle((x,y,a,b),r*s,255)
    shadow = Image.new('L',canvas.size)
    shadow.paste(mask,(0,int(offset*s)))
    layer = Image.new('RGBA',canvas.size,shade)
    canvas.alpha_composite(Image.composite(layer,Image.new('RGBA',canvas.size),shadow.filter(ImageFilter.GaussianBlur(blur*s))))
    layer = Image.new('RGBA',canvas.size)
    draw = ImageDraw.Draw(layer)
    start,stop = map(ImageColor.getrgb,(top,bottom))
    for j in range(y,b+1):
        p = (j-y)/(b-y)
        draw.line((x,j,a,j),fill=tuple(round((1-p)*k+p*v) for k,v in zip(start,stop))+(255,))
    canvas.paste(layer,mask=mask)
    shine = Image.new('RGBA',canvas.size)
    ImageDraw.Draw(shine).rounded_rectangle((x,y,a,b),r*s,outline=(255,255,255,highlight),width=s)
    canvas.alpha_composite(shine)
rect((9,7,247,245),55,'#ffffff','#e7e8ee',(18,30,58,65),3,3.8,235)
rect((45,51,211,91),20,'#a9aeb9','#d1d3d9',(26,42,76,15),1,1,65)
pen=ImageDraw.Draw(canvas)
pen.ellipse((58*s,60*s,76*s,78*s),outline='white',width=4*s)
pen.line((74*s,76*s,81*s,83*s),fill='white',width=4*s)
for i,(a,b) in enumerate([('#54caff','#0080ff'),('#7ae951','#06c450'),('#ff8192','#ff1845'),('#ffcd56','#ff8a00'),('#d486ff','#9b35ed'),('#a1acbc','#607083')]):
    x,y=50+(i%3)*58,108+(i//3)*54
    rect((x,y,x+40,y+39),10,a,b,(6,15,37,44),2,1.8,85)
canvas.resize((256,256),Image.Resampling.LANCZOS).save(root/'AppHouse.ico',sizes=[(n,n) for n in (16,20,24,32,40,48,64,96,128,256)])
