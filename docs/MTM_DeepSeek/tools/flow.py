"""Run from the repository root. State lives outside the projects in the extracted kit."""
import json,re,sys,subprocess,os,datetime
from pathlib import Path
KIT=Path(__file__).resolve().parents[1]
ROOT=KIT.parent
STATE=KIT/'.run'
def read(p):return p.read_text(encoding='utf-8-sig')
def get(p):return json.loads(read(p))
def write(p,data):
    p.parent.mkdir(exist_ok=True,parents=True)
    tmp=p.with_suffix('.tmp')
    tmp.write_text(json.dumps(data,indent=2,ensure_ascii=False),encoding='utf8')
    os.replace(tmp,p)
def need(ok,msg):
    if not ok:raise ValueError(msg)
cards={r['id']:r for r in get(KIT/'workflow.json')}
def lint():
    done=set()
    while True:
        more={i for i,c in cards.items() if set(c['depends'])<=done}-done
        if not more:break
        done.update(more)
    need(len(done)==len(cards)==51,'Unknown or cyclic card dependency')
    keys=[]
    for i,c in cards.items():
        body=read(KIT/'tasks'/f'{i}.md')
        if i!='A01':body2=read(KIT/'features'/(c['feature']+'.md'))
        for key,item in zip(c['keys'],c['checks']):
            need(key+' '+item in body and (i=='A01' or key+' '+item in body2),'Card drift '+key)
            keys.append(key)
    need(len(set(keys))==len(keys)==180,'Coverage changed')
    print('51 cards, 180 checks. References and dependency graph passed.')
def form(i):return STATE/(i+'.json')
def load(i):
    c=cards[i]
    return get(form(i)) if form(i).exists() else dict(id=i,status='open',feature_dir='',results={key:'' for key in c['keys']},views={v:'' for v in c['views']},evidence_files=[],verification='',reason='')
def real(s):
    return isinstance(s,str) and len(s.strip())>=18 and not re.match(r'(?i)^\s*(todo|pending|n/a|placeholder|tbd|skip|blocked)\b',s)
def local(name):
    p=(ROOT/name).resolve()
    need(p.is_relative_to(ROOT) and not p.is_relative_to(KIT) and p.is_file(),f'Missing repository evidence {name}')
    return p
def feature(c,rec,done=False):
    if c['id']=='A01':return
    folder=rec['feature_dir'].replace(chr(92),'/').rstrip('/')
    need(re.fullmatch(r'specs/[0-9]{3,}-[A-Za-z0-9_-]+',folder),'Use real specs/NNN-name directory')
    spec,plan,tasks=(read(local(folder+'/'+name+'.md')) for name in ['spec','plan','tasks'])
    need(len(spec.strip())>80 and len(plan.strip())>80,'Incomplete Spec Kit artifacts')
    need(re.search('Constitution Check',plan,re.I) and re.search(r'(?im)^\s*(?:[-*] )?MTM-CONSTITUTION:\s*PASS\s*$',plan),'Complete the actual Constitution Check and add MTM-CONSTITUTION: PASS')
    found=set()
    for key in c['keys']:
        lines=[l for l in tasks.splitlines() if re.match(r'^\s*- \[[ xX]\]\s+T\d{3,}\b',l) and re.search(r'(?<![\w.])'+re.escape(key)+r'(?!\d)',l)]
        need(len(lines)==1,'Expected exactly one task line for '+key)
        task=re.search(r'\bT\d{3,}\b',lines[0])[0]
        need(task not in found,'Do not combine checks on one task')
        found.add(task)
        if done:need(re.match(r'^\s*- \[[xX]\]',lines[0]),'Unchecked '+key)
def validate(c,r):
    need(r['id']==c['id'] and set(r['results'])==set(c['keys']),'Wrong card/check IDs')
    feature(c,r,True)
    views=r.get('views',{})
    need(set(views)==set(c['views']) and all(real(t) for t in views.values()) and len(set(views.values()))==len(views),'Each linked UI guide requires a distinct construction or verification result')
    answers=[str(x).strip() for x in r['results'].values()]
    need(all(real(x) for x in answers) and len(answers)==len(set(answers)),'Each check requires a distinct observed result of at least 18 characters')
    need(real(r['verification']),'Provide actual command, outcome, test counts or measurement')
    need(isinstance(r['evidence_files'],list) and r['evidence_files'],'List repository-relative evidence paths')
    for p in r['evidence_files']:local(p)
    if c['gate'] in ['windows','hardware']:
        need(real(r.get('device_result','')),'Provide actual Windows/device evidence and environment')
    if c['id']=='H03':need('AC11' in r['verification'] and 'partial' in r['verification'].lower(),'Document AC11 partial coverage')
def shell(cmd):
    print('Running',*cmd,flush=True)
    subprocess.run(cmd,cwd=ROOT,check=True)
def gate(g):
    if g in ['layout','both']:
        shell([sys.executable,'-B','eng/check-layout.py','.'])
    if g in ['layout','both','review']:
        shell(['pwsh','-NoProfile','-File','tools/spec-kit/verify-setup.ps1'])
    if g in ['shots','way','both','windows','hardware']:
        family={'shots':'Screenshots','way':'Wayfinding'}.get(g,'Both')
        shell(['pwsh','-NoProfile','-File','eng/verify-libraries.ps1','-Library',family])
def complete(i):
    r=load(i)
    return r['status']=='verified' and bool(r.get('passed_at'))
def ready(i):return all(complete(d) for d in cards[i]['depends'])
def status():
    for state in ['verified','open','blocked']:
        ids=[i for i in cards if load(i)['status']==state]
        print(state,len(ids),' '.join(ids))
def report_check(folder):
    report=read(local(folder+'/mtm-verification.md'))
    for label in ['verify-tasks','verify.run','review.run','tdd.verify']:
        need(re.search(r'(?im)^'+re.escape(label)+r': PASS .{12,}$',report),'Gate report missing '+label+' in '+folder)
def audit():
    missing=[]
    folders=set()
    for i,c in cards.items():
        if not complete(i):missing.append(i);continue
        need(ready(i),'Invalidated dependency of '+i)
        rec=load(i);validate(c,rec)
        if i!='A01':folders.add(rec['feature_dir'])
    need(not missing,'Still open: '+' '.join(missing))
    for folder in folders:
        tasks=read(local(folder+'/tasks.md'))
        need(not re.search(r'(?m)^\s*- \[ \]',tasks),'Extra unchecked tasks in '+folder)
        report=read(local(folder+'/mtm-verification.md'))
        for label in ['verify-tasks','verify.run','review.run','tdd.verify']:
            need(re.search(r'(?im)^'+re.escape(label)+r': PASS .{12,}$',report),'Gate report missing '+label+' in '+folder)
    print('Evidence records consistent. AC11 remains PARTIAL. Manual review is still required.')
def main(args):
    cmd=args[0] if args else 'next'
    if cmd=='lint':return lint()
    need((ROOT/'SpecKit_Setup.md').is_file(),'Extract MTM_DeepSeek directly under repository root')
    if cmd=='status':return status()
    if cmd=='audit':return audit()
    if cmd=='next':
        i=next((key for key in cards if load(key)['status']=='open' and ready(key)),None)
        if i is None:status();return audit()
        if not form(i).exists():
            r=load(i)
            if cards[i]['gate'] in ['windows','hardware']:r['device_result']=''
            write(form(i),r)
        print('OPEN',i,'feature',cards[i]['feature'],'evidence',form(i).relative_to(ROOT))
        return print(read(KIT/'tasks'/f'{i}.md'))
    need(len(args)>=2 and args[1] in cards,'Supply a known card ID')
    i=args[1];c=cards[i];r=load(i)
    if cmd=='reopen':
        changed={i}
        for _ in cards:changed.update(key for key,x in cards.items() if changed.intersection(x['depends']))
        for key in changed:
            if form(key).exists():
                data=load(key);data.update(status='open',passed_at=None,reason='Recheck prior evidence');write(form(key),data)
        return print('Reopened affected work',sorted(changed))
    need(ready(i),'Prerequisites missing')
    need(not complete(i),'Already verified. Use reopen if evidence changed.')
    if cmd=='block':
        reason=' '.join(args[2:]);need(real(reason),'Explain the blocker and recovery step')
        r.update(status='blocked',reason=reason);write(form(i),r);return
    need(r['status']=='open','Use reopen first')
    if cmd=='bind':
        need(len(args)==3 and i!='A01','Expected bind ID specs/NNN-slug')
        r['feature_dir']=args[2];feature(c,r);write(form(i),r);return print('Mapped',i)
    if cmd=='finish':
        validate(c,r)
        if i=='B02':shell([sys.executable,'-B',str(KIT/'tools/check-removal.py'),'.'])
        if i=='E01':shell([sys.executable,'-B',str(KIT/'tools/check-vectors.py')])
        if i!='A01':
            folder=r['feature_dir']
            text=read(local(folder+'/tasks.md'))
            if not re.search(r'(?m)^\s*- \[ \]',text):report_check(folder)
        gate(c['gate'])
        r.update(status='verified',passed_at=datetime.datetime.now(datetime.timezone.utc).isoformat(),reason='')
        write(form(i),r);return print('Recorded',i,'Run next')
    raise ValueError('Use lint, next, status, bind, finish, block, reopen or audit')
if __name__=='__main__':
    try:main(sys.argv[1:])
    except (ValueError,OSError,KeyError,subprocess.CalledProcessError,TypeError) as e:
        sys.exit('STOP: '+str(e))
