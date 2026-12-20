"""Bake the CC0 MakeHuman shapes and garments to an interleaved Unity vertex stream."""
import gzip, json, struct, zipfile
from collections import defaultdict
from pathlib import Path
from functools import lru_cache

root=Path(__file__).resolve().parents[2]
src=root/'Library/RossiAtelier'
out=root/'Assets/_Project/Resources/Atelier'
out.mkdir(parents=True,exist_ok=True)
pack=zipfile.ZipFile(src/'pack.zip')
styles=zipfile.ZipFile(src/'hair.zip')
def obj(text):
    xyz,uv,faces=[],[],defaultdict(list)
    group='main'
    for line in text.splitlines():
        p=line.split()
        if not p: continue
        if p[0]=='v': xyz.append(tuple(map(float,p[1:4])))
        if p[0]=='vt': uv.append(tuple(map(float,p[1:3])))
        if p[0]=='g': group=p[1]
        if p[0]=='f': faces[group].append([tuple(int(j)-1 for j in i.split('/')[:2]) for i in p[1:]])
    return xyz,uv,faces

base,uv,groups=obj((src/'base.obj').read_text(encoding='utf8'))
rig=json.loads((src/'rig.mixamo_unity.json').read_text())
names=['Hips','Spine','Spine1','Spine2','Neck','Head']
for side in ['Left','Right']:
    names.extend(side+part for part in ('Arm','ForeArm','Hand','UpLeg','Leg','Foot'))
weights=[defaultdict(float) for _ in base]
for key,entries in json.loads((src/'weights.mixamo_unity.json').read_text())['weights'].items():
    k=key.split(':')[1]
    if 'Hand' in k:k=k.split('Hand')[0]+'Hand'
    if 'ToeBase' in k:k=k.replace('ToeBase','Foot')
    if 'Shoulder' in k or 'Breast' in k:k='Spine2'
    if 'Buttock' in k:k='Hips'
    if k not in names:k='Head'
    for i,w in entries: weights[i][names.index(k)]+=w

@lru_cache(None)
def target(name):
    with gzip.open(src/(name+'.target.gz'),'rt') as f:
        return [(int(i),float(x),float(y),float(z)) for i,x,y,z in
                (line.split() for line in f if line[0].isdigit())]

def centre(points,name):
    ids=set(i for f in groups[name] for i,t in f)
    return tuple(sum(points[i][j] for i in ids)/len(ids) for j in range(3))

@lru_cache(None)
def pattern(name):
    folder=name+'/'
    archive=styles if name.startswith(('hair/toigo','hair/rehman','hair/culturalibre')) else pack
    cfg=archive.read(next(x for x in archive.namelist() if x.startswith(folder) and x.endswith('.mhclo'))).decode('utf8')
    data=archive.read(next(x for x in archive.namelist() if x.startswith(folder) and x.endswith('.obj'))).decode('utf8')
    xyz,tex,parts=obj(data)
    scale=[None]*3
    lines=cfg.splitlines()
    for line in lines:
        if '_scale ' in line and line[0] in 'xyz':
            _,a,b,l=line.split()[:4]
            scale['xyz'.index(line[0])]=(int(a),int(b),float(l))
    idx=next(i for i,l in enumerate(lines) if l.startswith('verts '))+1
    raw=[l for l in lines[idx:] if l.strip() and l.strip()[0].isdigit()][:len(xyz)]
    mapping=[list(map(float,l.split())) for l in raw]
    assert len(mapping)==len(xyz)
    return tex,sum(parts.values(),[]),mapping,scale

def fit(points,name):
    tex,faces,mapping,scales=pattern(name)
    scale=[abs(points[a][j]-points[b][j])/l for j,(a,b,l) in enumerate(scales)]
    fitted=[]; influences=[]
    for m in mapping:
        if len(m)==1:
            i=int(m[0]);fitted.append(points[i]);influences.append(weights[i]);continue
        refs=list(zip(map(int,m[:3]),m[3:6]))
        fitted.append([sum(points[i][j]*w for i,w in refs)+m[6+j]*scale[j] for j in range(3)])
        influence=defaultdict(float)
        for i,k in refs:
            for b,w in weights[i].items():influence[b]+=w*k
        influences.append(influence)
    return fitted,tex,faces,influences

def texture(name,path):
    dst=out/(name+'.png')
    if not dst.exists():dst.write_bytes(pack.read(path))
def diffuse(name,folder):
    if name.startswith(('toigo','rehman','culturalibre')):
        filename=next(x for x in styles.namelist() if x.startswith(folder+'/') and x.endswith('.png') and not any(k in x for k in ('NORMAL','_spec')))
        (out/(name+'.png')).write_bytes(styles.read(filename))
        return
    texture(name,next(x for x in pack.namelist() if x.startswith(folder+'/') and '_diffuse' in x and x.endswith('.png')))

def bake(number,skin,age,roundness,jaw,nose,hair,eye,hat):
    female='female' in skin
    gender='female' if female else 'male'
    tone='african' if 'african' in skin else 'caucasian'
    points=[list(v) for v in base]
    shapes={tone+'-'+gender+'-young':1-age,tone+'-'+gender+'-old':age,
            'head-round' if roundness>0 else 'head-square':abs(roundness),
            'chin-height-incr':jaw*.46,'chin-width-incr':jaw,'nose-width2-incr':nose}
    for shape,factor in shapes.items():
        for i,x,y,z in target(shape):
            p=points[i];p[0]+=x*factor;p[1]+=y*factor;p[2]+=z*factor
    bones=[centre(points,rig['mixamorig:'+n]['head']['cube_name']) for n in names]
    if number==0:print(list(zip(names,bones)))
    def coords(v):return (-v[0]*.1,v[1]*.1,v[2]*.1)
    stream=bytearray()
    for b in bones:stream.extend(struct.pack('<3f',*coords(b)))
    def layer(kind,name,geo):
        xyz,tex,faces,influences=geo
        vertices={};indices=[]
        for f in faces:
            corners=[vertices.setdefault(pair,len(vertices)) for pair in f]
            for i in range(1,len(f)-1):indices.extend((corners[0],corners[i+1],corners[i]))
        key=name.encode()
        stream.extend(struct.pack('<BBii',kind,len(key),len(vertices),len(indices))+key)
        for i,t in vertices:
            influence=influences[i]
            pairs=sorted(((w,b) for b,w in influence.items() if w>0),reverse=True)[:4]
            if kind in (3,4,5,6):pairs=[(1,5)]
            if not pairs:pairs=[(1,0)]
            pairs+=[(0,0)]*(4-len(pairs))
            total=sum(w for w,b in pairs)
            stream.extend(struct.pack('<5f4B4f',*coords(xyz[i]),*tex[t],*(b for w,b in pairs),*(w/total for w,b in pairs)))
        stream.extend(struct.pack('<%di'%len(indices),*indices))
        if number in (0,2):print(name,len(vertices),len(indices)//3)
    # Only export skin visible beyond the collar, cuffs and hem.
    visible=[]
    for face in groups['body']:
        if any(points[i][1]>bones[4][1]-.36 or
               (female and points[i][1]>bones[4][1]-1.25 and abs(points[i][0])<.33 and points[i][2]>.05) or
               weights[i].get(8,0)>.02 or weights[i].get(14,0)>.02 or
               (female and bones[11][1]+.6<points[i][1]<bones[9][1]-.8) for i,t in face):
            visible.append(face)
    diffuse(skin,'skins/'+skin)
    layer(0,skin,(points,uv,visible,weights))
    suit=gender+'_elegantsuit01'
    shoe='shoes03' if female else 'shoes04'
    for kind,name,folder in [(1,suit,'clothes/'+suit),(2,shoe,'clothes/'+shoe),(3,hair,'hair/'+hair)]:
        diffuse(name,folder)
        geo=fit(points,folder)
        if kind==3:
            for v in geo[0]:
                x,y,z=[v[j]-bones[5][j] for j in range(3)]
                if hat and y>.55:v[1]=bones[5][1]+.55+(y-.55)*.63
        layer(kind,name,geo)
    texture(eye,'eyes/materials/'+eye+'_eye.png')
    layer(4,eye,fit(points,'eyes/low-poly'))
    brow='eyebrow005' if female else 'eyebrow001'
    texture(brow,'eyebrows/'+brow+'/'+brow+'.png')
    layer(5,brow,fit(points,'eyebrows/'+brow))
    (out/('Look%02d.bytes'%number)).write_bytes(stream)

profiles=[
('middleage_caucasian_male',.46,-.47,.38,.16,'short01','brown',True),
('young_caucasian_male2',.30,.3,-.25,.25,'short02','grey',False),
('young_caucasian_female',.13,.18,-.25,-.2,'toigo_curled_under_bob','green',False),
('young_caucasian_male',.05,-.28,.15,-.26,'culturalibre_hair_02','blue',False),
('young_caucasian_male2',.12,.1,.32,-.13,'short01','grey',True),
('middleage_african_male',.34,-.24,.15,.08,'short03','brown',True),
('middleage_caucasian_male',.58,.44,.28,.35,'short02','green',True),
('young_african_female',.1,.23,-.13,.08,'rehmanpolanski_hair_bun_brown','brown',False),
('young_caucasian_male',.18,.48,-.17,.17,'short02','brown',False),
('young_caucasian_male2',.23,-.5,.4,.12,'short03','brown',True),
('middleage_caucasian_female',.40,-.18,.04,.05,'toigo_blunt_bob_with_bangs','grey',False),
('young_african_male',.14,.28,.32,.01,'short01','brown',False),
('young_caucasian_female2',.04,-.2,-.18,-.13,'toigo_inverted_bob','blue',False),
('middleage_caucasian_male',.5,-.35,.2,.3,'short01','green',True),
('young_caucasian_male',.08,.31,-.23,-.25,'short02','blue',True)]
for i,p in enumerate(profiles):bake(i,*p)
