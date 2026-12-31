import unittest, json
from pathlib import Path
from verify_m2 import verify

folder=Path(__file__).resolve().parents[1]/'docs/m2-run'
class Check(unittest.TestCase):
    def setUp(self):
        self.samples=[json.loads(p.read_text()) for p in sorted(folder.glob('*.json'))]
    def test_truncated(self):
        next(x for x in self.samples if x['phase']=='active')['edits'].pop()
        with self.assertRaises(AssertionError): verify(self.samples,100)
    def test_missing_phase(self):
        with self.assertRaises(AssertionError): verify(self.samples[:-1],4)
    def test_changed_marker(self):
        self.samples[-1]['finish']['marker']='changed'
        with self.assertRaises(AssertionError): verify(self.samples,100)
    def test_smoke(self): verify(self.samples,100)
if __name__=='__main__': unittest.main()
