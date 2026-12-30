"""Run after B02. Excludes old docs, legacy test fixtures and user data."""
from pathlib import Path
import re,sys
root=Path(sys.argv[1] if len(sys.argv)>1 else '.')
pattern=re.compile(r'workflow-triggers\.json|WorkflowScreenshotTrigger(?:ConfigStore|Detector|SignalHistory|Kind)|WorkflowTriggerSignal|NotifyWorkflowTrigger|AutoDetectWorkflowsByRepo|IsAutoDetectEnabled|SetAutoDetectForRepo|AutoDetectedWorkflowName|IsAutoWorkflowActive|AutoActiveDot|AutoDetectStatusMessage|auto mode active|use wildcard match|why this name\?|auto-detect workflow',re.I)
sources=[]
for folder in root.glob('MTM_WinUI3_Library.Workflow_Screenshots*'):
    if not folder.is_dir() or folder.name.endswith(('.Tests','.TestHost')):continue
    sources.extend(p for p in folder.rglob('*') if p.suffix in ('.cs','.xaml') and not {'bin','obj'}.intersection(p.parts))
if not sources:sys.exit('No production files detected')
bad=[]
combined=''
for p in sources:
    content=p.read_text(encoding='utf-8-sig')
    combined+=content+'\n'
    for n,line in enumerate(content.splitlines(),1):
        if pattern.search(line):bad.append(str(p)+':'+str(n))
for name in ['NotifyWorkflowStepAsync','CaptureNowAsync','AutoCaptureSettleDelayMs','AutoCaptureMinimumChangePercent','UiChange','SessionStart','WorkflowStep','Manual']:
    if name not in combined:bad.append('Required symbol absent '+name)
if bad:sys.exit('\n'.join(bad))
print('Source scan passed. Verify legacy settings and no configuration I/O in tests.')
