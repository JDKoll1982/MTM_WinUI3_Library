"""Preview or add the payload. Never applies patches, overwrites files or changes Git history."""
import argparse,shutil,subprocess,sys
from pathlib import Path
kit=Path(__file__).resolve().parents[1]
def stage(root,write=False):
    root=root.resolve()
    if not (root/'MTM_WinUI3_Library.Workflow_Screenshots.slnx').is_file():
        raise ValueError('Expected the existing combined MTM solution')
    base=kit/'payload'
    pending=[]
    for src in sorted(base.rglob('*')):
        relative=src.relative_to(base)
        if tuple(x.casefold() for x in relative.parts[:2])==('.github','workflows'):
            continue  # Hosted CI is retired, even in historical payloads.
        if src.is_symlink():raise ValueError(str(src))
        if not src.is_file() or '__pycache__' in src.parts:continue
        dst=root/src.relative_to(base)
        if not dst.resolve().is_relative_to(root):raise ValueError('Outside repository')
        for parent in [dst,*dst.parents]:
            if parent==root:break
            if parent.is_symlink() or getattr(parent,'is_junction',lambda:False)():raise ValueError(str(parent))
            if parent!=dst and parent.exists() and not parent.is_dir():raise ValueError(str(parent))
        if dst.exists():
            if src.read_bytes()!=dst.read_bytes():raise FileExistsError(f'Merge manually: {dst}')
            continue
        pending.append((src,dst))
    for src,dst in pending:
        print('ADD' if write else 'PLAN',dst.relative_to(root))
        if write:
            dst.parent.mkdir(parents=True,exist_ok=True)
            with src.open('rb') as i,dst.open('xb') as o:shutil.copyfileobj(i,o)
    print(len(pending),'new files')
def check(root):
    failures=0
    for path in sorted((kit/'patches').glob('*.patch')):
        def test(*args):
            return subprocess.run(['git','apply','--check',*args,str(path)],cwd=root,capture_output=True,text=True)
        result=test()
        if not result.returncode:print('Ready',path.name)
        elif not test('--reverse').returncode:print('Already matches',path.name)
        else:
            failures+=1
            print('Review drift',path.name,result.stderr)
    return failures
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('repository',type=Path)
    group=p.add_mutually_exclusive_group()
    group.add_argument('--apply',action='store_true')
    group.add_argument('--check-patches',action='store_true')
    a=p.parse_args()
    if a.check_patches:sys.exit(bool(check(a.repository)))
    stage(a.repository,a.apply)
