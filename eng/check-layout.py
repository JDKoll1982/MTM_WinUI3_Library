"""Read-only repository contract checks. Python 3.10+. Deliberate renames require updating this contract."""
from pathlib import Path
import xml.etree.ElementTree as ET
import sys,json,re
def check(root):
    errs=[]
    def need(ok,reason):
        if not ok:errs.append(reason)
    w='MTM_WinUI3_Library.Factory_Wayfinding'
    s='MTM_WinUI3_Library.Workflow_Screenshots'
    sln=ET.parse(root/(s+'.slnx'))
    listed={p.attrib['Path'].replace(chr(92),'/') for p in sln.iter('Project')}
    for family in (s,w):
        for suffix in ['','.Core','.Cli','.Tests']+(['.TestHost'] if family==w else [])+(['.WinUI.Tests'] if family==s else []):
            name=family+suffix
            relative=f'{name}/{name}.csproj'
            need(relative in listed,'Solution missing '+name)
            path=root/relative
            if not path.exists():errs.append('Missing '+relative);continue
            project=ET.parse(path)
            core=suffix in ('.Core','.Cli','.Tests')
            expected='net10.0' if core else 'net10.0-windows10.0.22621.0'
            need(project.findtext('.//TargetFramework')==expected,'Framework changed '+name)
            if suffix=='':
                need(project.findtext('.//TargetPlatformMinVersion')==('10.0.17763.0' if family==s else '10.0.19041.0'),'Minimum OS changed '+name)
            for ref in project.iter('ProjectReference'):
                rel=ref.attrib['Include'].replace(chr(92),'/')
                need((path.parent/rel).is_file(),'Missing reference '+rel)
                need(Path(rel).name.startswith(family+'.'),'Unexpected reference '+rel)
            if suffix=='.Core':
                for pkg in project.iter('PackageReference'):
                    need(pkg.attrib['Include'] not in ('Microsoft.WindowsAppSDK','Mapsui.WinUI'),'Windows dependency in '+name)
    demo=root/'maps/demo/map.json'
    data=json.loads(demo.read_text(encoding='utf-8-sig'))
    for floor in data['floors']:need((demo.parent/floor['plan']).is_file(),'Missing demo plan')
    duplicate=root/(w+'.Tests')/'demo.json'
    if duplicate.exists():need(data==json.loads(duplicate.read_text(encoding='utf-8-sig')),'Test fixture has diverged')
    for path in (root/'.github/skills').glob('*/SKILL.md'):
        body=path.read_text(encoding='utf-8-sig')
        need(bool(re.search(r'^name: '+re.escape(path.parent.name)+r'\s*$',body,re.M)),f'Skill name mismatch {path.parent.name}')
        for phrase in ['Locate MTM_Wayfinding_Starter at repository root','extension registers search and route only','Core, CLI and DI registration only']:
            need(phrase not in body,'Outdated guidance '+path.parent.name)
    for path in ['eng/wayfinding/guard.py','eng/verify-libraries.ps1','eng/verify-ci.ps1','docs/factory-wayfinding/README.md','docs/workflow-screenshots/README.md']:
        need((root/path).is_file(),'Missing '+path)
    need('eng/wayfinding/guard.py' in (root/'eng/verify-libraries.ps1').read_text(),'Local verification no longer runs the Wayfinding guard')
    need('eng/verify-libraries.ps1' in (root/'eng/verify-ci.ps1').read_text(),'Local CI runner no longer invokes verify-libraries')
    workflows=root/'.github/workflows'
    need(not workflows.exists() or not any(workflows.glob('*.yml')) and not any(workflows.glob('*.yaml')),'Remote workflow files found; CI runs locally through eng/verify-ci.ps1')
    return errs
if __name__=='__main__':
    errors=check(Path(sys.argv[1] if len(sys.argv)>1 else '.'))
    print('\n'.join(errors) or 'Layout checks passed')
    sys.exit(int(bool(errors)))
