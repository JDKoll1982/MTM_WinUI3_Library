"""Run from the repository root. State lives outside the projects in the extracted kit."""
import json,re,sys,subprocess,os,datetime
from pathlib import Path
import mtm_mcp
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
    need(len(done)==len(cards)==52,'Unknown or cyclic card dependency')
    keys=[]
    for i,c in cards.items():
        body=read(KIT/'tasks'/f'{i}.md')
        if i!='A01':body2=read(KIT/'features'/(c['feature']+'.md'))
        for key,item in zip(c['keys'],c['checks']):
            need(key+' '+item in body and (i=='A01' or key+' '+item in body2),'Card drift '+key)
            keys.append(key)
    need(len(set(keys))==len(keys)==184,'Coverage changed')
    print('52 cards, 184 checks. References and dependency graph passed.')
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
# Only receipts verified before the Auto migration retain their original evidence rules.
LEGACY={
    "A01": "2026-12-30T23:51:28.152230+00:00",
    "A02": "2026-12-30T23:52:42.703030+00:00",
    "A03": "2026-12-30T23:59:05.294001+00:00",
    "B01": "2026-12-31T00:01:16.777095+00:00",
    "B02": "2026-12-31T00:04:09.691731+00:00",
    "B03": "2026-12-31T00:05:48.983871+00:00",
    "C01": "2026-12-31T00:39:29.570246+00:00",
    "D01": "2026-12-31T00:28:18.853658+00:00",
    "D02": "2026-12-31T00:31:55.779536+00:00",
    "D03": "2026-12-31T00:34:33.411033+00:00",
    "R02": "2026-12-30T23:54:31.340644+00:00",
    "R04": "2026-12-30T23:56:10.639989+00:00"
}
RETIRED={'.github/workflows/'+name+'.yml' for name in ('factory-wayfinding','workflow-screenshots')}
def historical(r):
    return r['id'] in LEGACY and r.get('status')=='verified' and r.get('passed_at')==LEGACY[r['id']]
def local_ci():
    directory=ROOT/'.github/workflows'
    need(not directory.exists() or not any(p.suffix.lower() in {'.yml','.yaml'} for p in directory.iterdir()),
         'Hosted workflow detected. Preserve user files and report the conflict.')
    local('eng/verify-ci.ps1')
def auto_context(folder,done):
    ctx=get(local(folder+'/.spec-context.json'))
    need(ctx.get('unattended') is True,'Missing Companion unattended run. Inspect the actual Auto dispatch.')
    closed=[e.get('step') for e in ctx.get('history',[]) if isinstance(e,dict)
            and e.get('kind')=='complete' and not e.get('task') and not e.get('substep')]
    need('specify' in closed,'Missing Companion specify completion')
    if done:
        need(ctx.get('status')=='completed' and 'implement' in closed[closed.index('specify')+1:],
             'Companion has not completed implementation. Inspect status and manual checks.')
def route(i,r):
    found=set()
    if r['feature_dir']:found.add(r['feature_dir'])
    for name in ['tasks.md','spec.md','.spec-context.json']:
        for p in (ROOT/'specs').glob('*/'+name):
            if re.search(r'(?<![A-Za-z0-9])'+re.escape(i)+r'\.\d{2}\b',read(p)):
                found.add(p.parent.relative_to(ROOT).as_posix())
    need(len(found)<=1,'Multiple candidate folders. Inspect before continuing: '+str(sorted(found)))
    if found:
        folder=next(iter(found))
        path=local(folder+'/.spec-context.json')
        ctx=get(path)
        if ctx.get('status')=='completed':
            return 'VERIFY existing '+folder+' using EVIDENCE.md. Do not run Auto again.'
        return 'RESUME existing '+folder+' via Companion status and /speckit.companion.resume. Check manual gates first.'
    return (f"/speckit.companion.auto {i} only — {cards[i]['title']}. "
            f"Follow #file:MTM_DeepSeek/00-START-HERE.md and #file:MTM_DeepSeek/tasks/{i}.md . "
            "Follow #file:MTM_DeepSeek/MCP.md and use applicable MCP tools. Keep CI local. Stop if this card already has a feature.")
def feature(c,rec,done=False):
    if c['id']=='A01':return
    folder=rec['feature_dir'].replace(chr(92),'/').rstrip('/')
    need(re.fullmatch(r'specs/[0-9]{3,}-[A-Za-z0-9_-]+',folder),'Use real specs/NNN-name directory')
    spec,plan,tasks=(read(local(folder+'/'+name+'.md')) for name in ['spec','plan','tasks'])
    need(len(spec.strip())>80 and len(plan.strip())>80,'Incomplete Spec Kit artifacts')
    need(re.search('Constitution Check',plan,re.I) and re.search(r'(?im)^\s*(?:[-*] )?MTM-CONSTITUTION:\s*PASS\s*$',plan),'Complete the actual Constitution Check and add MTM-CONSTITUTION: PASS')
    if not historical(rec):
        auto_context(folder,done)
        for other in cards:
            if other!=c['id']:
                need(load(other)['feature_dir']!=folder,'Feature already bound to '+other)
                need(not re.search(r'(?m)^\s*- \[[ xX]\]\s+T\d+\b.*\b'+other+r'\.\d{2}\b',tasks),'Mixed card scope '+other)
        if done:need(not re.search(r'(?m)^\s*- \[ \]',tasks),'Extra tasks remain open')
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
    for p in r['evidence_files']:
        if historical(r) and r['id'] in ('A01','A02','R02') and p in RETIRED:
            local_ci()
            local('eng/check-layout.py')
            local('eng/verify-libraries.ps1')
            print('Historical hosted evidence superseded by local CI:',p)
        else:local(p)
    if c['gate'] in ['windows','hardware']:
        need(real(r.get('device_result','')),'Provide actual Windows/device evidence and environment')
    if c['id']=='H03':need('AC11' in r['verification'] and 'partial' in r['verification'].lower(),'Document AC11 partial coverage')
def shell(cmd):
    print('Running',*cmd,flush=True)
    subprocess.run(cmd,cwd=ROOT,check=True)
def gate(g):
    local_ci()
    family={'shots':'Screenshots','way':'Wayfinding'}.get(g,'Both')
    shell(['pwsh','-NoProfile','-File','eng/verify-ci.ps1','-Library',family])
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
        if not historical(rec) and i!='A01':
            mtm_mcp.check(i,local(rec['feature_dir']+'/mtm-mcp.json'))
        if i!='A01':folders.add(rec['feature_dir'])
    need(not missing,'Still open: '+' '.join(missing))
    for folder in folders:
        tasks=read(local(folder+'/tasks.md'))
        need(not re.search(r'(?m)^\s*- \[ \]',tasks),'Extra unchecked tasks in '+folder)
        report=read(local(folder+'/mtm-verification.md'))
        for label in ['verify-tasks','verify.run','review.run','tdd.verify']:
            need(re.search(r'(?im)^'+re.escape(label)+r': PASS .{12,}$',report),'Gate report missing '+label+' in '+folder)
    gate('both')
    print('Evidence records consistent. AC11 remains PARTIAL. Manual review is still required.')
def main(args):
    cmd=args[0] if args else 'next'
    if cmd=='lint':return lint()
    need((ROOT/'SpecKit_Setup.md').is_file(),'Extract MTM_DeepSeek directly under repository root')
    if cmd=='mcp':
        inventory_card=args[1] if len(args)>1 else None
        need(inventory_card in cards,'Supply a known card ID after mcp')
        mtm_mcp.inventory(ROOT)
        mtm_mcp.guidance(inventory_card)
        return
    if cmd=='status':return status()
    if cmd=='audit':return audit()
    if cmd=='next':
        i=next((key for key in cards if load(key)['status']=='open' and ready(key)),None)
        if i is None:status();return audit()
        if not form(i).exists():
            r=load(i)
            if cards[i]['gate'] in ['windows','hardware']:r['device_result']=''
            write(form(i),r)
        if i!='A01':
            print(route(i,load(i)))
            mtm_mcp.guidance(i)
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
        need(not r['feature_dir'] or r['feature_dir']==args[2],'Already bound to a different folder')
        r['feature_dir']=args[2];feature(c,r);write(form(i),r);return print('Mapped',i)
    if cmd=='finish':
        validate(c,r)
        if i=='B02':shell([sys.executable,'-B',str(KIT/'tools/check-removal.py'),'.'])
        if i=='E01':shell([sys.executable,'-B',str(KIT/'tools/check-vectors.py')])
        if i!='A01':
            folder=r['feature_dir']
            mtm_mcp.check(i,local(folder+'/mtm-mcp.json'))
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
