"""Validate before pooling raw observations. Never run with python -O."""
import json, math, sys
from pathlib import Path

phases=('disabled','idle','active')
if not __debug__: raise RuntimeError('Assertions must be enabled')

def verify(samples,count):
    assert sorted((x['round'],x['phase']) for x in samples)==sorted((n,k) for n in (1,2) for k in phases)
    assert len({x['binary'] for x in samples})==1
    for key in ('pid','play','scene','marker','unity','pipeline','options','cap','vsync'):
        assert len({x[point][key] for x in samples for point in ('start','finish')})==1,key
    assert len({x['start']['session'] for x in samples if x['phase']!='disabled'})==4
    for x in samples:
        start,end=x['start'],x['finish']
        active=x['phase']=='active'
        connected=x['phase']!='disabled'
        assert start['session']==end['session'] and bool(start['session'])==connected
        for row in (start,end):
            assert row['cap']==60 and row['vsync']==0 and row['armed']==row['connected']==connected
        assert len(end['frames'])==end['ticks']-start['ticks']==end['frame']-start['frame']>0
        assert end['seconds']>start['seconds'] and all(0<ms<math.inf for ms in end['frames'])
        assert len(x['edits'])==end['rows']-start['rows']==(count if active else 0)
        assert bool(end['work'])==connected
        last=start['frame']
        for i,(write,seen,value,ms) in enumerate(x['edits']):
            assert last<=write<seen<=end['frame'] and value==(72 if i%2==0 else 60) and 0<ms<math.inf
            last=seen
        frames={a['frame'] for a in end['work']}
        assert len(frames)==len(end['work'])
        for item in end['work']:
            assert start['frame']<=item['frame']<=end['frame'] and 0<=item['ms']<math.inf
        for write,seen,_,_ in x['edits']:
            assert write in frames and seen in frames

def stats(values):
    v=sorted(values)
    return [len(v)]+[round(v[math.ceil(p*len(v))-1],4) for p in (.5,.95,.99,1)]

def report(samples):
    print('milliseconds: n p50 p95 p99 max')
    for k in phases:
        group=[x for x in samples if x['phase']==k]
        frames=[ms for x in group for ms in x['finish']['frames']]
        print(k,stats(frames),'fps',round(1000*len(frames)/sum(frames),2),'spikes >33.33ms',sum(ms>1000/30 for ms in frames))
        if k=='active':
            times=[ms for x in group for *_,ms in x['edits']]
            print('CLI',stats(times),'at least 100ms',sum(ms>=100 for ms in times))
            for x in group:
                print('round',x['round'],stats([a[-1] for a in x['edits']]),'frames',x['start']['frame'],x['finish']['frame'])
        if k!='disabled':
            work=[w['ms'] for x in group for w in x['finish']['work'] if k=='idle' or w['active']]
            print(k,'pump',stats(work),'at least 1ms',sum(ms>=1 for ms in work))

if __name__=='__main__':
    folder=Path(sys.argv[1])
    assert (folder/'complete.txt').read_text().strip()=='ok'
    assert (folder/'guards.txt').read_text().startswith('PASS:')
    samples=[json.loads(p.read_text()) for p in sorted(folder.glob('*.json'))]
    verify(samples,100)
    report(samples)
