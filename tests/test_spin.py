"""Replay recorded transform observations; no Editor required."""
import json, unittest
from pathlib import Path
from m4 import verify_window

folder=Path(__file__).resolve().parents[1]/'docs/m4-run'

class Spin(unittest.TestCase):
    def setUp(self):
        self.windows=[json.loads((folder/f'spin-{i}.json').read_text()) for i in range(4)]

    def check(self):
        for i,expected in enumerate((60,180,60,90)):
            sample=self.windows[i]
            verify_window(self.windows[0]['start'],sample['start'],sample['finish'],expected,i)

    def test_motion(self): self.check()

    def test_single_frame_drift(self):
        self.windows[0]['finish']['yaw'][6]+=.1
        with self.assertRaises(AssertionError): self.check()

    def test_duplicate_write(self):
        self.windows[0]['finish']['spinWrites']+=1
        with self.assertRaises(AssertionError): self.check()

    def test_missing_sample(self):
        self.windows[0]['finish']['frames'].pop()
        with self.assertRaises(AssertionError): self.check()

if __name__=='__main__': unittest.main()
