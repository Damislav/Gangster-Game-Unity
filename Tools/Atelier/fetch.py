"""Fetch only the CC0 character data used by bake.py. No extra Python dependencies."""
from pathlib import Path
from hashlib import sha256
from urllib.request import urlopen
from shutil import copyfileobj

project=Path(__file__).resolve().parents[2]
cache=project/'Library/RossiAtelier'
cache.mkdir(parents=True,exist_ok=True)
assets='https://files.makehumancommunity.org/asset_packs/'
github='https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/src/mpfb/data/'
def location(name):
    if name=='pack.zip':return assets+'makehuman_system_assets/makehuman_system_assets_cc0.zip'
    if name=='hair.zip':return assets+'hair01/hair01_cc0.zip'
    if name.endswith('.json'):return github+'rigs/standard/'+name
    if name=='base.obj':return github+'3dobjs/base.obj'
    part=name.split('-')[0]
    return github+'targets/'+(part if part in ('chin','head','nose') else 'macrodetails')+'/'+name

for line in Path(__file__).with_name('sources.sha256').read_text().splitlines():
    expected,name=line.split()
    path=cache/name
    if not path.exists():
        print('Downloading',name)
        with urlopen(location(name),timeout=180) as source, path.with_suffix('.partial').open('wb') as dest:
            copyfileobj(source,dest)
        path.with_suffix('.partial').replace(path)
    with path.open('rb') as f:
        digest=sha256()
        while data:=f.read(1048576):digest.update(data)
        if digest.hexdigest().upper()!=expected:
            raise ValueError('Asset changed. Inspect the source before rebaking: '+name)
