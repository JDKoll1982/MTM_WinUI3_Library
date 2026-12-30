"""Run with Python 3.10+ and Git. Makes changes only in a temporary directory."""
from pathlib import Path
import re,sys,shutil,tempfile,subprocess,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
payload=root/'Library'
def check(ok,detail):
    if not ok: raise RuntimeError(detail)
def read(pattern):
    return next(payload.rglob(pattern)).read_text(encoding='utf-8-sig')
x=read('*Review.xaml')
ET.fromstring(x)
vm=read('ViewModel*cs')
behind=read('Window*.cs')
service=read('Service*Review.cs')
check('ReconcileRawFilesInDirectory(' not in service,'Review must not run cleanup')
check('_showOriginal ? frame.RawPath : frame.RenderedPath' in vm,'Unexpected fallback')
check('AppWindow.Closing +=' in behind and 'args.Cancel = true' in behind,'Missing close guard')
names=set(re.findall(r'x:Bind ViewModel\.(\w+)',x))
for n in names:check(re.search(r'public [^\n]+\b'+n+r'\b',vm),n)
actions=set(re.findall(r'Click="(\w+)"',x))
for action in actions:check('void '+action+'(' in behind,action)
print('Static checks passed for',len(names),'binding names and',len(actions),'click handlers')
if len(sys.argv)==2:
    repo=Path(sys.argv[1]).resolve()
    with tempfile.TemporaryDirectory() as d:
        files=[f.relative_to(payload) for f in payload.rglob('*') if f.is_file()]
        for rel in files:
            dest=Path(d)/rel
            dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(repo/rel,dest)
            if rel.suffix=='.xaml':
                check(actions==set(re.findall(r'Click="(\w+)"',dest.read_text())), 'handler change')
        def apply(*opts):
            subprocess.run(['git','apply','--ignore-space-change',*opts,str(root/'review.patch')],cwd=d,check=True)
        apply('--check')
        apply()
        for rel in files:
            check((Path(d)/rel).read_text()==(payload/rel).read_text(),str(rel))
        apply('--reverse')
        for rel in files:check((Path(d)/rel).read_text()==(repo/rel).read_text(),str(rel))
        print('Temporary forward and reverse checks passed for',len(files),'files')
