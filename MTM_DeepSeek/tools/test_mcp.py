import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
import mtm_mcp as m

class Evidence(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.path = Path(tmp.name)/'mtm-mcp.json'
        self.rows = {n:dict(status='used',tool='fixture',target='Synthetic test target',
                            result='Fixture observation for '+n) for n in m.SERVERS}
    def check(self, card='C02'):
        self.path.write_text(json.dumps(dict(card=card,servers=self.rows)))
        m.check(card,self.path)
    def test_complete(self):
        self.check()
    def test_missing(self):
        del self.rows['context7']
        with self.assertRaises(ValueError):self.check()
    def test_ui(self):
        self.rows['winapp']=dict(status='out-of-scope',reason='Core only with no live UI')
        self.check()
        for card in ['C08','W07','H05']:
            with self.assertRaises(ValueError):self.check(card)
    def test_unavailable(self):
        row=self.rows['serena']=dict(status='unavailable',reason='No language service available')
        with self.assertRaises(ValueError):self.check()
        row.update(fallback='Searched local symbol references',result='Found two synthetic test callers')
        with patch('builtins.print'):self.check()
    def test_missing_tool(self):
        self.rows['microsoft-learn'].pop('tool')
        with self.assertRaises(ValueError):self.check()
    def test_duplicate(self):
        self.rows['serena']=self.rows['winapp']
        with self.assertRaises(ValueError):self.check()
    def test_no_secrets(self):
        (self.path.parent/'.mcp.json').write_text(json.dumps({'mcpServers':{'serena':{'env':{'key':'private-value'}}}}))
        with patch('builtins.print') as out:
            m.inventory(self.path.parent)
            self.assertNotIn('private-value',str(out.call_args_list))
