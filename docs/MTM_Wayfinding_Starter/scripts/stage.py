"""Add new files only. Explicit solution registration is a separate reviewed step."""
import argparse,shutil
from pathlib import Path
kit=Path(__file__).resolve().parents[1]
prefix='MTM_WinUI3_Library.Factory_Wayfinding'
solution='MTM_WinUI3_Library.Workflow_Screenshots.slnx'
def stage(root,apply=False):
    root=root.resolve()
    if not (root/solution).is_file() or not (root/'Directory.Build.props').is_file():
        raise ValueError('Expected MTM repository root. Recheck solution and build props.')
    targets={}
    for part in ['Core','Cli','Tests','WinUI']:
        name=prefix+('.'+part if part!='WinUI' else '')
        for src in (kit/'templates'/part).glob('*.in'):
            dest=name+'.csproj' if src.name=='project.csproj.in' else src.stem
            targets[root/name/dest]=src
    targets[root/(prefix+'.Tests')/'demo.json']=kit/'maps/demo/map.json'
    for src in (kit/'.github/skills').glob('*/SKILL.md'):
        targets[root/src.relative_to(kit)]=src
    for src in [kit/'maps'/name for name in ('schema.json','demo/map.json','demo/floor.svg','demo/import.csv')]:
        targets[root/src.relative_to(kit)]=src
    for dest,src in targets.items():
        if not src.is_file() or not dest.resolve().is_relative_to(root) or dest.exists() or dest.is_symlink():
            raise FileExistsError(f'Conflict or unsafe path: {dest}')
        for parent in dest.parents:
            if parent==root:break
            if parent.is_symlink() or (parent.exists() and not parent.is_dir()):raise ValueError(str(parent))
    for dest,src in targets.items():
        print('ADD' if apply else 'PLAN',dest.relative_to(root))
        if apply:
            dest.parent.mkdir(exist_ok=True,parents=True)
            with src.open('rb') as reader,dest.open('xb') as writer:shutil.copyfileobj(reader,writer)
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('root',type=Path)
    parser.add_argument('--apply',action='store_true')
    args=parser.parse_args()
    stage(args.root,args.apply)
