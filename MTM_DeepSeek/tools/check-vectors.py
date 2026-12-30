"""Reference expectations. Run the real C# tests separately."""
from pathlib import Path
import json
def select(delay,deltas):
    streak=0;count=0
    while count<20 and (count+1)*delay<=10000:
        d=deltas[min(count,len(deltas)-1)]
        count+=1
        streak=streak+1 if d is not None and d<=0.05 else 1
        if streak==5:return count,count*delay,False
    return count,min(10000,count*delay if count==20 else 10000),True
rows=json.loads((Path(__file__).resolve().parents[1]/'fixtures/settling.json').read_text())
for r in rows:
    if select(r['delay'],r['diff'])!=(r['frame'],r['time'],r['warning']):raise ValueError(r['id'])
print(len(rows),'reference timing vectors passed')
