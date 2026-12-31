"""Offline MCP routing and evidence checks. Never launches a server or reads user settings."""
import json
from pathlib import Path

WORKSPACE = ('serena', 'microsoft-learn', 'context7', 'winapp')
SERVERS = WORKSPACE + ('sonarqube',)
UI = set('C07 C08 E02 E03 F03 F04 F05 S06 S08 S09 W03 W07 W10 H01 H02 H03 H04 H05'.split())

def inventory(root):
    servers = json.loads((root / '.mcp.json').read_text(encoding='utf-8-sig'))['mcpServers']
    if not isinstance(servers, dict):
        raise ValueError('Expected mcpServers object')
    for name in WORKSPACE:
        entry = servers.get(name)
        if not isinstance(entry, dict):
            print(name, 'missing from workspace config. Check host or record fallback.')
            continue
        print(name, 'configured only, verify tools in host')
    print('sonarqube user scope only. Check host visibility without reading user settings.')

def guidance(card):
    print('Read MTM_DeepSeek/MCP.md. Use Serena for symbols and Microsoft Learn for platform decisions.')
    print('Use Context7 for relevant dependencies and SonarQube for available local findings.')
    if card in UI:
        print('WinApp: inspect the live test window and verify behavior. Preserve native gates.')
    else:
        print('WinApp: use for observable UI changes. Explain exclusions for Core-only work.')
    print('Record all five dispositions in mtm-mcp.json in the actual feature folder.')

def meaningful(value):
    return (isinstance(value, str) and len(value.strip()) >= 12
            and value.strip().lower().split()[0].strip(':.,') not in
            {'todo','pending','tbd','placeholder','example','skip'})

def check(card, path):
    data = json.loads(path.read_text(encoding='utf-8-sig'))
    if not isinstance(data, dict) or data.get('card') != card:
        raise ValueError('MCP evidence belongs to a different card')
    rows = data.get('servers')
    if not isinstance(rows, dict) or set(rows) != set(SERVERS):
        raise ValueError('Record one MCP disposition for each of '+', '.join(SERVERS))
    seen = set()
    for name, row in rows.items():
        if not isinstance(row, dict):
            raise ValueError('Invalid MCP row for '+name)
        state = row.get('status')
        if state == 'used':
            if not isinstance(row.get('tool'), str) or row['tool'].strip().lower() in ('','todo','tbd','unknown','n/a'):
                raise ValueError('Missing actual tool for '+name)
            fields = ('target','result')
        elif state == 'unavailable':
            fields = ('reason','fallback','result')
        elif state == 'out-of-scope' and name in ('context7','winapp') and not (name == 'winapp' and card in UI):
            fields = ('reason',)
        else:
            raise ValueError('Invalid MCP disposition for '+name+' on '+card)
        if not all(meaningful(row.get(k)) for k in fields):
            raise ValueError('Incomplete MCP evidence for '+name+' requires '+', '.join(fields))
        evidence = row[fields[-1]].strip().casefold()
        if evidence in seen:
            raise ValueError('Repeated MCP observation for '+name)
        seen.add(evidence)
        if state == 'unavailable':
            print('MCP fallback requires review:', name, card)
