"""Isolated tests. Fake gates here are never implementation receipts."""
import tempfile,unittest,contextlib,io
from pathlib import Path
from unittest.mock import patch
import flow as f
class Checks(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory();self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        (self.root/'SpecKit_Setup.md').write_text('fixture')
        self.state=self.root/'kit/.run'
        for name,value in [('STATE',self.state),('ROOT',self.root)]:
            x=patch.object(f,name,value);x.start();self.addCleanup(x.stop)
    def run_cmd(self,*args):
        out=io.StringIO()
        with contextlib.redirect_stdout(out):f.main(args)
        return out.getvalue()
    def fixture(self,i):
        r=f.load(i);c=f.cards[i]
        r['results']={key:'Example observation only '+key for key in c['keys']}
        r['verification']='Simulated fixture for unit tests only'
        r['evidence_files']=['SpecKit_Setup.md']
        if i!='A01':
            r['feature_dir']='specs/001-fixture'
            folder=self.root/r['feature_dir'];folder.mkdir(parents=True,exist_ok=True)
            f.write(folder/'.spec-context.json',dict(unattended=True,status='completed',
                history=[dict(step=s,kind='complete') for s in ('specify','implement')]))
            f.write(folder/'mtm-mcp.json',dict(card=i,servers={
                n:dict(status='used',tool='fixture',target='Synthetic test target',result='Fixture result for '+n)
                for n in f.mtm_mcp.SERVERS}))
            (folder/'spec.md').write_text('example '*20)
            (folder/'plan.md').write_text('Constitution Check\nMTM-CONSTITUTION: PASS\n'+'example '*20)
            (folder/'tasks.md').write_text('\n'.join(f'- [X] T{n:03d} {key} Test' for n,key in enumerate(c['keys'],1)))
        f.write(f.form(i),r)
        return r
    def test_coverage(self):
        self.run_cmd('lint')
        self.assertEqual({v for r in f.cards.values() for v in r['views']},{p.stem for p in (f.KIT/'ui').glob('*.png')})
        self.assertEqual(len({i for r in f.cards.values() for i in r['prior']}),28)
    def test_resume(self):
        self.assertIn('A01',self.run_cmd('next'))
        a=self.fixture('A01');self.run_cmd('next')
        self.assertEqual(a,f.load('A01'))
        with self.assertRaises(ValueError):self.run_cmd('finish','A02')
        with self.assertRaises(ValueError):self.run_cmd('audit')
    def test_gates(self):
        self.run_cmd('next')
        with self.assertRaises(ValueError):self.run_cmd('finish','A01')
        self.fixture('A01')
        with patch.object(f,'gate',side_effect=OSError('unavailable')):
            with self.assertRaises(OSError):self.run_cmd('finish','A01')
        self.assertFalse(f.complete('A01'))
    def test_block(self):
        with patch.object(f,'gate'):
            self.fixture('A01');self.run_cmd('finish','A01')
            self.run_cmd('block','A02','Local fixture blocked temporarily')
            self.assertFalse(f.ready('B01'))
            self.run_cmd('reopen','A02');self.assertIn('A02',self.run_cmd('next'))
            self.fixture('A02')
            with self.assertRaises(ValueError):self.run_cmd('finish','A02')
            (self.root/'specs/001-fixture/mtm-verification.md').write_text('\n'.join(x+': PASS synthetic test only' for x in ['verify-tasks','verify.run','review.run','tdd.verify']))
            self.run_cmd('finish','A02')
            self.assertTrue(f.ready('B01'))
            self.run_cmd('reopen','A01');self.assertFalse(f.complete('A02'))
    def test_ui(self):
        r=self.fixture('C08');c=f.cards['C08']
        with self.assertRaises(ValueError):f.validate(c,r)
        r['views']={n:'Synthetic image review '+n for n in c['views']}
        f.validate(c,r)
        folder=self.root/r['feature_dir']
        (folder/'tasks.md').write_text('- [ ] T001 C08.01 missing')
        with self.assertRaises(ValueError):f.validate(c,r)
    def test_controls(self):
        p=f.KIT/'fixtures'
        ctl=f.get(p/'controls-v2.example.json')['controls']
        events=f.get(p/'activity-v2.example.json')['events']
        for n,e in enumerate(events,1):
            self.assertEqual(e['sequence'],n)
            if 'controlId' in e:self.assertIn(e['controlId'],ctl)
            if e.get('redacted'):self.assertNotIn('value',e)
if __name__=='__main__':unittest.main()
