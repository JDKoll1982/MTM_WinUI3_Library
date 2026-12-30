import json,sys,tempfile,unittest,contextlib,io
from pathlib import Path
from xml.etree import ElementTree as ET
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'scripts'))
import validate as v, stage,guard
folder=root/'maps/demo'
class Checks(unittest.TestCase):
    def setUp(self):
        self.d=json.loads((folder/'map.json').read_text(encoding='utf8'))
        self.f=self.d['floors'][0]
    def bad(self):
        with self.assertRaises((ValueError,v.jsonschema.ValidationError)):v.validate(self.d,folder)
    def test_demo(self):
        v.validate(self.d,folder)
        self.assertEqual(v.route(self.f,'dock','rack'),(100,['dock','bend','mid','rack']))
        self.f['edges'][1]['open']=False
        self.assertEqual(v.route(self.f,'dock','rack')[0],140)
        self.f['edges'][7]['open']=False
        self.assertIsNone(v.route(self.f,'dock','rack'))
    def test_version(self):self.d['schemaVersion']=2;self.bad()
    def test_duplicate(self):self.d['assets']*=2;self.bad()
    def test_bounds(self):self.d['assets'][0]['x']=101;self.bad()
    def test_plan(self):self.f['plan']='../file.svg';self.bad()
    def test_length(self):self.f['edges'][0]['metres']=1;self.bad()
    def test_binding(self):self.d['beacons'][0]['assetId']='d';self.bad()
    def test_missing_node(self):self.d['assets'][0]['node']='x';self.bad()
    def test_stage(self):
        with tempfile.TemporaryDirectory() as temp,contextlib.redirect_stdout(io.StringIO()):
            r=Path(temp)
            (r/stage.solution).write_text('<Solution/>')
            (r/'Directory.Build.props').write_text('<Project/>')
            stage.stage(r);self.assertEqual(len(list(r.iterdir())),2)
            stage.stage(r,True)
            self.assertEqual(len(list(r.glob('*/**/*.csproj'))),4)
            self.assertEqual(len(list(r.glob('.github/skills/*/SKILL.md'))),4)
            for f in r.glob('*/*.csproj'):
                for ref in ET.parse(f).iter('ProjectReference'):
                    self.assertTrue((f.parent/ref.attrib['Include'].replace(chr(92),'/')).is_file())
            with self.assertRaises(FileExistsError):stage.stage(r,True)
            self.assertFalse(guard.scan(r))
            (r/stage.prefix/'Forbidden.cs').write_text('WlanScan();')
            self.assertTrue(guard.scan(r))
if __name__=='__main__':unittest.main()
