"""Tripwire for production C#/XAML and project files. Review dependencies separately."""
from pathlib import Path
import re,sys
pattern=re.compile(r'Windows\s*\.\s*Devices\s*\.\s*WiFi|\bWlan\w*|\bWiFiAdapter\b|\b(?:B?SSID)\b|AzureMaps|BingMaps|OpenStreetMap|TileLayer|HttpClient|WebRequest|https?://(?!schemas\.microsoft\.com/|www\.w3\.org/)',re.I)
def scan(root):
    count=0;hits=[]
    for folder in [root, *root.glob('MTM_WinUI3_Library.Factory_Wayfinding*')]:
        if folder==root and root.name!='templates':continue
        if not folder.is_dir() or folder.name.endswith('.Tests'):continue
        for p in folder.rglob('*'):
            if p.suffix not in ('.cs','.csproj','.xaml','.in','.props','.targets','.appxmanifest') or set(p.relative_to(folder).parts)&{'bin','obj','Tests'}:continue
            count+=1
            for i,line in enumerate(p.read_text(encoding='utf-8-sig').splitlines(),1):
                if pattern.search(line):hits.append(f'{p}:{i}')
    if not count:raise ValueError('No production files scanned')
    return hits
if __name__=='__main__':
    hits=scan(Path(sys.argv[1]).resolve())
    print('\n'.join(hits) or 'Source tripwire passed')
    sys.exit(int(bool(hits)))
