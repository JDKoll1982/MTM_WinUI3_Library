"""Append rack/press/equipment rows into a new draft file alongside the plan."""
import csv,json,sys
from pathlib import Path
from validate import validate
src,rows,out=map(Path,sys.argv[1:])
if src.resolve().parent!=out.resolve().parent:raise ValueError('Keep draft beside plan')
d=json.loads(src.read_text(encoding='utf8'))
with rows.open(encoding='utf-8-sig',newline='') as stream:
    for i,row in enumerate(csv.DictReader(stream),2):
        if row['type'] not in ('Rack','Press','Equipment'):raise ValueError(f'Unsupported type at row {i}')
        for k in ('x','y'):row[k]=float(row[k])
        row['keywords']=[s.strip() for s in row['keywords'].split('|') if s.strip()]
        if not row['aisleId']:row['aisleId']=None
        if not row['erpId']:del row['erpId']
        d['assets'].append(row)
d['revision']+=1
validate(d,out.parent)
with out.open('x',encoding='utf8') as stream:json.dump(d,stream,ensure_ascii=False,indent=2,allow_nan=False)
