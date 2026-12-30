"""Synthetic one-second evaluation ticks. Reference policy for the Windows provider."""
import statistics,unittest
from collections import defaultdict
class Resolver:
    def __init__(self,known):
        self.known=set(known);self.history=defaultdict(list)
        self.current=self.challenger=None;self.streak=0
    def tick(self,now,events):
        for key,rssi in events:
            if key in self.known and -127<=rssi<=0:
                self.history[key]=(self.history[key]+[(now,rssi)])[-7:]
        scores={}
        for key,events in self.history.items():
            recent=[v for t,v in events if 0<=now-t<=8]
            if len(recent)>=3 and (m:=statistics.median(recent))>=-75:scores[key]=m
        top=min(scores,key=lambda key:(-scores[key],key),default=None)
        if self.current not in scores:self.current=top
        if top!=self.current and scores[top]>=scores[self.current]+6:
            self.streak=self.streak+1 if self.challenger==top else 1
            self.challenger=top
            if self.streak>=2:self.current=top;self.streak=0;self.challenger=None
        else:self.challenger=None;self.streak=0
        return self.current
class Replay(unittest.TestCase):
    def test_threshold(self):
        r=Resolver(['A'])
        self.assertIsNone(r.tick(0,[('X',-20)]*6+[('A',-85)]*3))
        self.assertIsNone(r.tick(1,[('A',-20)]))
        self.assertEqual(r.tick(2,[('A',-75)]*4),'A')
        self.assertIsNone(r.tick(11,[]))
    def test_switch(self):
        r=Resolver(['A','B'])
        self.assertEqual(r.tick(0,[('A',-69)]*3),'A')
        self.assertEqual(r.tick(1,[('B',-66)]*3),'A')
        self.assertEqual(r.tick(2,[('B',-55)]*4),'A')
        self.assertEqual(r.tick(3,[('B',-55)]),'B')
        self.assertIsNone(r.tick(12,[]))
if __name__=='__main__':unittest.main()
