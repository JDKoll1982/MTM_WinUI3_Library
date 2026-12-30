"""Plan or publish one versioned skill update to one explicitly selected Git origin."""
import argparse,subprocess,tempfile,hashlib,json,re,shutil
from pathlib import Path
def git(repo,*args):
    return subprocess.check_output(['git','-C',str(repo),*args],text=True).strip()
def require(ok,msg):
    if not ok: raise SystemExit(msg)
def snapshot(path):
    result={}
    for p in sorted(path.rglob('*')):
        require(not p.is_symlink(),'symlink in skill')
        if p.is_file() and p.name!='.mtm-managed.json':
            result[p.relative_to(path).as_posix()]=hashlib.sha256(p.read_bytes().replace(b'\r\n',b'\n')).hexdigest()
    return result
def publish(repo,origin,base,version,push=False):
    require(re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+',version),'use major.minor.patch')
    require(re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9_./-]*',base),'bad base')
    require(git(repo,'remote','get-url','--all','origin')==origin==git(repo,'remote','get-url','--push','--all','origin'),'origin mismatch')
    sha=git(repo,'rev-parse','--verify','refs/remotes/origin/'+base+'^{commit}')
    branch='mtm/screenshot-skills-v'+version
    print(origin,base,sha,branch)
    with tempfile.TemporaryDirectory() as tmp:
        w=Path(tmp)/'review'
        git(repo,'worktree','add','--detach',str(w),sha)
        try:
            require(any('MTM_WinUI3_Library.Workflow_Screenshots' in p.read_text(errors='ignore') for p in w.rglob('*.csproj') if not p.is_symlink()),'no consumer reference')
            root=w/'.github'
            require(not root.is_symlink(),'linked .github')
            found=[p for p in root.glob('*') if p.name.lower()=='skills']
            require(len(found)<=1,'ambiguous casing')
            target=found[0] if found else root/'skills'
            require(not target.is_symlink(),'linked skill root')
            payload=Path(__file__).resolve().parents[1]/'payload'
            for src in sorted(payload.iterdir()):
                require(src.is_dir() and not src.is_symlink() and re.fullmatch('[a-z0-9-]+',src.name) and (src/'SKILL.md').is_file(),'invalid payload')
                dst=target/src.name
                require(not dst.is_symlink(),'linked destination')
                lock=dst/'.mtm-managed.json'
                files=snapshot(src)
                require(all(Path(f).suffix in ('.md','.py','.json','.ps1') for f in files),'review unsupported files')
                if dst.exists():
                    require(lock.is_file() and not lock.is_symlink(),'unmanaged skill, compare manually')
                    previous=json.loads(lock.read_text())
                    require(snapshot(dst)==previous['files'],'local edits, merge manually')
                    if previous['version']==version and previous['files']==files: continue
                    require(tuple(map(int,version.split('.')))>tuple(map(int,previous['version'].split('.'))),'bump version')
                    for f in previous['files']: (dst/f).unlink()
                for f in files:
                    (dst/f).parent.mkdir(parents=True,exist_ok=True)
                    shutil.copyfile(src/f,dst/f)
                lock.write_text(json.dumps(dict(version=version,files=files),indent=2)+'\n')
                git(w,'add','--',dst.relative_to(w).as_posix())
                require(not git(w,'ls-files','--others','--ignored','--exclude-standard','--',dst.relative_to(w).as_posix()),'ignored payload file')
            diff=git(w,'diff','--cached','--no-ext-diff')
            print(diff or 'Already current')
            if push and diff:
                require(not git(w,'ls-remote','--heads','origin','refs/heads/'+branch),'branch exists')
                git(w,'commit','-m','Update screenshot skills to '+version)
                git(w,'push','origin','HEAD:refs/heads/'+branch)
                print('Pushed',git(w,'rev-parse','HEAD'))
        finally: git(repo,'worktree','remove','--force',str(w))
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    for k in ('repo','origin','base','version'):parser.add_argument(k)
    parser.add_argument('--push',action='store_true')
    publish(**vars(parser.parse_args()))
