"""Usage: python verify.py [path to clean library checkout]"""
import sys,re,xml.etree.ElementTree as ET,subprocess,tempfile,shutil
from pathlib import Path
root=Path(__file__).resolve().parents[1]
project='MTM_WinUI3_Library.Workflow_Screenshots'
p=root/'Library'/project
view=next(p.glob('Windows/*.xaml'))
xml=view.read_text(encoding='utf-8-sig')
ET.fromstring(xml)
vm=next(p.glob('ViewModels/*.cs')).read_text()
names=set(re.findall(r'x:Bind ViewModel\.(\w+)',xml))
for name in names:
    assert re.search(r'public (?:partial )?\w+ '+name+r'\b',vm),name
handlers=set(re.findall(r'Click="(\w+)"',xml))
assert len(handlers)==10,handlers
assert xml.count('Text="Workflow name"')==1
assert 'Header="Workflow name"' not in xml
assert 'Mode=TwoWay, UpdateSourceTrigger=PropertyChanged' in xml
assert 'Mode=TwoWay}' in xml
assert 'state.NameValid && state.RepoRootResolved && !state.WorkflowExists' in vm
print('XML,',len(names),'binding names and',len(handlers),'actions checked')
if len(sys.argv)>1:
    src=Path(sys.argv[1]).resolve()
    old=src/view.relative_to(root/'Library')
    assert handlers==set(re.findall(r'Click="(\w+)"',old.read_text(encoding='utf-8-sig')))
    behind=Path(str(old)+'.cs').read_text()
    for handler in handlers:assert 'void '+handler+'(' in behind
    with tempfile.TemporaryDirectory() as d:
        for f in p.rglob('*'):
            if not f.is_file():continue
            rel=f.relative_to(root/'Library')
            out=Path(d)/rel
            out.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(src/rel,out)
        subprocess.run(['git','apply',str(root/'capture-window.patch')],cwd=d,check=True)
        for f in p.rglob('*'):
            if f.is_file():assert f.read_text()==(Path(d)/f.relative_to(root/'Library')).read_text()
    print('Handler parity and patch round trip passed')
