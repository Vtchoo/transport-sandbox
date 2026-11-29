"""Original TGV Sud-Est datum schematics; see companion guide for sources."""
from pathlib import Path
from html import escape
import xml.etree.ElementTree as ET

out = Path(__file__).resolve().parents[1] / 'docs/models/references/tgv/tgv-sud-est-modelling-measures.svg'
s = ['''<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="1660" viewBox="0 0 1200 1660" role="img" aria-labelledby="title desc">
<title id="title">TGV Sud-Est modelling datums</title>
<desc id="desc">Power car asymmetric overhangs, end and intermediate coach support stations, axle datums and shared bogie ownership. Metres. Contours are schematic.</desc>
<defs><marker id="a" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse"><path d="M0 0L10 5L0 10Z" fill="#244354"/></marker>
<style>text{font:16px Arial,sans-serif;fill:#244354}.title{font-size:29px;font-weight:bold}.section{font-size:21px;font-weight:bold}.small{font-size:14px}.body{fill:#ef9c52;stroke:#425969;stroke-width:2}.detail{fill:none;stroke:#425969;stroke-width:2}.guide{fill:none;stroke:#238d9a;stroke-dasharray:5 4}.dim{stroke:#244354;stroke-width:1.2;marker-start:url(#a);marker-end:url(#a)}.joint{fill:#33a6ae;stroke:#244354;stroke-width:2}</style></defs><rect width="1200" height="1560" fill="#f8fbfd"/>''']
def text(x,y,t,cls='',anchor='start'):
    s.append(f'<text x="{x}" y="{y}" class="{cls}" text-anchor="{anchor}">{escape(t)}</text>')
def line(x,y,xx,yy,cls='detail'):
    s.append(f'<path d="M{x} {y}L{xx} {yy}" class="{cls}"/>')
def rect(x,y,w,h,cls='body'):
    s.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" class="{cls}"/>')
def circle(x,y,r,cls='detail'):
    s.append(f'<circle cx="{x}" cy="{y}" r="{r}" class="{cls}"/>')
def dim(x,xx,y,t):
    line(x,y,xx,y,'dim'); text((x+xx)/2,y-9,t,anchor='middle')
def wheels(x,rail,scale=40):
    for off in [-1.5,1.5]: circle(x+off*scale,rail-.46*scale,.46*scale)
    line(x,rail-65,x,rail+28,'guide')

text(42,48,'TGV SUD-EST · MODELLING DIMENSIONS','title')
text(42,77,'Metres · SketchUp +Y forward (right in side views), +Z up · railhead Z=0')
text(42,100,'Datums follow the companion guide. Shells, nose and suspension outlines are schematic.','small')
text(42,143,'1  POWER CAR · origin halfway between bogie pivots','section')
scale=40; rear=105; pivot_rear=rear+3.13*scale; pivot_front=pivot_rear+14*scale; nose=rear+22.15*scale; rail=343
s.append(f'<path d="M{rear} {rail-28}V{rail-145}H{nose-170}L{nose-82} {rail-96}L{nose-12} {rail-49}H{nose}V{rail-28}Z" class="body"/>')
rect(rear+10,rail-130,600,40,'detail')
for p in [pivot_rear,pivot_front]: wheels(p,rail)
line(70,rail,1100,rail)
origin=(pivot_front+pivot_rear)/2; line(origin,rail-163,origin,rail+35,'guide')
text(origin,rail-175,'origin Y=0',anchor='middle')
dim(rear,pivot_rear,390,'3.130'); dim(pivot_rear,pivot_front,390,'14.000'); dim(pivot_front,nose,390,'5.020')
dim(rear,nose,432,'22.150 coupling envelope')
text(75,465,'Rear plane −10.130     Rear pivot −7.000     Front pivot +7.000     Nose plane +12.020','small')
text(75,488,'Height envelope 4.080 m; working width 2.814 m. Roof profile and pantographs require prototype views.','small')

text(42,538,'2  COACHES · shared-support centres, not solid body lengths','section')
left=100; right=left+18.7*40; end=right+3.145*40
for base,outer in [(721,True),(981,False)]:
    rect(left+7,base-125,(end if outer else right)-left-14,96)
    line(70,base,1100,base)
    circle(left,base-72,7,'joint'); wheels(left,base)
    if outer: wheels(right,base)
    else: circle(right,base-72,7,'joint'); wheels(right,base)
    dim(left,right,base+41,'18.700 between supports')
    if outer:
        dim(right,end,base+41,'3.145'); dim(left,end,base+81,'21.845 end-coach envelope')
        text(110,base-145,'R1/R8 · articulation at −9.350; outer powered bogie at +9.350; coupling plane +12.495','small')
    else:
        text(110,base-145,'R2–R7 · articulation planes at Y=±9.350 · no duplicate bogies at the joints','small')
text(80,1064,'Coach cross-section: width 2.814; rail-to-roof 3.432; floor 1.032 (ACTGV drawing).','small')

text(42,1112,'3  BOGIE DATUMS · powered and trailer frames differ','section')
rail=1290; center=295; bs=80
wheels(center,rail,bs); line(70,rail,540,rail); dim(center-120,center+120,1340,'3.000 axle centres')
text(center,1190,'Pivot origin at railhead',anchor='middle')
text(565,1170,'Wheel tread diameter: 0.920 m')
text(565,1200,'Axle origins: local Y=±1.500, Z=0.460')
text(565,1230,'Wheel-only longitudinal span: 3.920 m')
text(565,1260,'Frame length / height / width: not verified')
text(565,1290,'Gauge 1.435 m ≠ bogie overall width')

text(42,1400,'4  SHARED SUPPORTS · one bogie instance per joint','section')
for x,label in [(90,'R2 body'),(425,'R3 body'),(760,'R4 body')]:
    rect(x,1440,335,65); text(x+167,1478,label,anchor='middle')
for x in [425,760]:
    line(x,1440,x,1545,'guide'); rect(x-55,1520,110,25,'joint')
    text(x,1574,'ONE shared bogie',anchor='middle')
text(42,1618,'Full formation: M1 + R1…R8 + M2 = 200.190 m · 13 bogies = 6 powered + 7 trailer','small')
s.append('</svg>')
root = ET.fromstring('\n'.join(s))
# Inline the class rules as well, for SVG viewers that do not resolve embedded CSS.
rules = dict(__import__('re').findall(r'\.([\w-]+)\{([^}]+)\}', ''.join(s)))
for node in root.iter():
    if node.tag.endswith('text'):
        node.set('style', 'font-family:Arial,sans-serif;font-size:16px;fill:#244354;' + rules.get(node.get('class'), ''))
    elif node.get('class') in rules:
        node.set('style', rules[node.get('class')])
ET.register_namespace('', 'http://www.w3.org/2000/svg')
ET.ElementTree(root).write(out, encoding='utf-8', xml_declaration=True)
ET.parse(out)
assert abs(2*22.150+2*21.845+6*18.700-200.190)<1e-9
assert abs(5.020+14+3.130-22.150)<1e-9
assert abs(18.700+3.145-21.845)<1e-9
print(out)
