"""Synthetic fixtures only. Run with python -B -m unittest discover -s MTM_DeepSeek/tools."""
import tempfile,unittest
from pathlib import Path
from unittest.mock import patch
import flow as f
import stage

class Auto(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name).resolve()
        for name,value in [('ROOT',self.root),('STATE',self.root/'kit/.run')]:
            m=patch.object(f,name,value)
            m.start()
            self.addCleanup(m.stop)
        (self.root/'eng').mkdir()
        (self.root/'eng/verify-ci.ps1').touch()
        self.folder='specs/006-test'
        self.path=self.root/self.folder/'.spec-context.json'
        self.ctx=dict(unattended=True,status='completed',history=[
            dict(step=s,kind='complete') for s in ('specify','implement')])
    def test_start_resume_verify(self):
        r=f.load('C02')
        self.assertTrue(f.route('C02',r).startswith('/speckit.companion.auto C02'))
        f.write(self.path,dict(self.ctx,status='implementing'))
        (self.path.parent/'tasks.md').write_text('- [ ] T001 C02.01 Test')
        self.assertTrue(f.route('C02',r).startswith('RESUME'))
        f.write(self.path,self.ctx)
        self.assertTrue(f.route('C02',r).startswith('VERIFY'))
        r['feature_dir']='specs/099-other'
        with self.assertRaises(ValueError):f.route('C02',r)
    def test_unattended(self):
        for bad in [dict(unattended=False),dict(history=[]),dict(status='implemented'),
                    dict(history=[self.ctx['history'][0],dict(step='implement',kind='complete',task='T001')])]:
            f.write(self.path,dict(self.ctx,**bad))
            with self.assertRaises(ValueError):f.auto_context(self.folder,True)
        f.write(self.path,self.ctx)
        f.auto_context(self.folder,True)
    def test_local(self):
        with patch.object(f,'shell') as run:
            f.gate('shots')
            run.assert_called_once_with(['pwsh','-NoProfile','-File','eng/verify-ci.ps1','-Library','Screenshots'])
        folder=self.root/'.github/workflows'
        folder.mkdir(parents=True)
        (folder/'bad.yaml').touch()
        with self.assertRaises(ValueError):f.gate('both')
    def test_payload(self):
        (self.root/'MTM_WinUI3_Library.Workflow_Screenshots.slnx').touch()
        with patch('builtins.print'):stage.stage(self.root,True)
        self.assertFalse((self.root/'.github/workflows').exists())
    def test_existing_receipt(self):
        r=dict(id='C01',status='verified',passed_at=f.LEGACY['C01'])
        self.assertTrue(f.historical(r))
        self.assertFalse(f.historical(dict(r,status='open')))
