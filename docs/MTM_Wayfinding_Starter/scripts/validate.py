"""Python 3.10+ with jsonschema. Local starter checks only."""
import sys,json,math,heapq,re
from pathlib import Path
import xml.etree.ElementTree as ET
import jsonschema
root=Path(__file__).resolve().parents[1]
schema=json.loads((root/'maps/schema.json').read_text())
def require(ok,msg):
    if not ok: raise ValueError(msg)
def unique(xs):
    xs=list(xs)
    require(len(xs)==len(set(xs)),f'Duplicate key in {xs[:8]}')
def validate(d,folder):
    jsonschema.Draft202012Validator(schema,format_checker=jsonschema.FormatChecker()).validate(d)
    for k in ['buildings','floors','assets']:
        require(d[k],k+' empty')
        unique(a['id'] for a in d[k])
    floors={f['id']:f for f in d['floors']}
    for f in floors.values():
        require(f['buildingId'] in {b['id'] for b in d['buildings']},'Unknown building')
        p=folder/f['plan']
        require(p.is_file() and p.resolve().parent==folder.resolve(),'Missing or external plan')
        if p.suffix=='.svg':
            xml=p.read_text()
            require(not re.search(r'<!DOCTYPE|<!ENTITY|<script|href|@import|url\((?!#)',xml,re.I),'Unsupported SVG content')
            ET.fromstring(xml)
        for k in ['nodes','zones','aisles']: unique(a['id'] for a in f[k])
        for a in f['aisles']: require(a['zoneId'] in {z['id'] for z in f['zones']},'Invalid aisle')
        nodes={n['id']:(n['x'],n['y']) for n in f['nodes']}
        for n in f['nodes']+f.get('controlPoints',[]): bounds(n,f)
        unique(tuple(sorted((e['a'],e['b']))) for e in f['edges'])
        for e in f['edges']:
            a,b=e['a'],e['b']
            require(a in nodes and b in nodes and a!=b,'Bad edge '+a+'/'+b)
            require(e['metres']+1e-8>=math.dist(nodes[a],nodes[b]),'Edge shorter than geometry')
    for a in d['assets']:
        require(a['floorId'] in floors,'Unknown floor')
        f=floors[a['floorId']]
        for n in [a]+a.get('polygon',[]):bounds(n,f)
        require(a['node'] in {n['id'] for n in f['nodes']},'Unknown approach')
        require(a['zoneId'] in {z['id'] for z in f['zones']},'Unknown zone')
        if a.get('aisleId'):require(any(i['id']==a['aisleId'] and i['zoneId']==a['zoneId'] for i in f['aisles']),'Wrong aisle')
    for k,t in [('beacons','Beacon'),('checkpoints','Checkpoint')]:
        unique(b['assetId'] for b in d[k])
        require({b['assetId'] for b in d[k]}=={a['id'] for a in d['assets'] if a['type']==t},'Missing or incorrect '+k)
    unique((b['uuid'].lower(),b['major'],b['minor']) for b in d['beacons'])
    unique(b['token'] for b in d['checkpoints'])
def bounds(n,f):
    require(0<=n['x']<=f['width'] and 0<=n['y']<=f['height'],'Outside floor')
def route(f,start,end):
    adj={n['id']:[] for n in f['nodes']}
    for e in f['edges']:
        if e['open']:
            for a,b in [('a','b'),('b','a')]:adj[e[a]].append((e[b],e['metres']))
    q=[(0,start,[start])];seen=set()
    while q:
        cost,n,path=heapq.heappop(q)
        if n in seen:continue
        if n==end:return cost,path
        seen.add(n)
        for b,m in adj[n]:heapq.heappush(q,(cost+m,b,path+[b]))
    return None
if __name__=='__main__':
    p=Path(sys.argv[1]) if len(sys.argv)>1 else root/'maps/demo/map.json'
    d=json.loads(p.read_text(encoding='utf8'));validate(d,p.parent)
    print('Starter validation passed',p)
    if len(sys.argv)>2:
        floor,start,end=sys.argv[2:]
        print(route(next(f for f in d['floors'] if f['id']==floor),start,end) or 'No route')
