"""R1 executable cache tests. No hardware commands or external APIs."""
import json, os, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
from analyze import valid_cached_report, VERSION

base = dict(Schema=VERSION, Source='librosa', Device='CPU', Warning='', Duration=12.,
            Beats=[0., .5, 1.], Downbeats=[], Attacks=[.5], Boundaries=[6.], Drops=[])
assert valid_cached_report(base, 12.)
assert not valid_cached_report(base, 12., True)
assert valid_cached_report(dict(base, Source='Beat This!'), 12., True)
invalid = [None, [], 'invalid', {}, dict(base, Schema=-1), dict(base, Source='unknown'),
           dict(base, Duration=13.), dict(base, Duration=10**1000), dict(base, Warning=None),
           dict(base, Beats=[0., 0.]), dict(base, Beats=[2., 1.]), dict(base, Attacks=[-1.]),
           dict(base, Drops=[15.]), dict(base, Beats=[float('nan')]), dict(base, Beats=[True]),
           dict(base, Boundaries='invalid'), dict(base, Beats=[10**1000])]
for item in invalid:
    assert not valid_cached_report(item, 12.), repr(item)[:100]
print(f'PASS {len(invalid)} malformed report cases and 3 valid/compatibility cases')
# Exercise the real CLI/cache hit path and recovery after corruption.
rate=12000;t=np.arange(rate*12)/rate
raw=(32767*(.06*np.sin(2*np.pi*220*t)+.4*((t%0.5)<.055)*np.sin(2*np.pi*95*t))).astype('<i2').tobytes()
with tempfile.TemporaryDirectory() as cache:
    cmd=[sys.executable,str(Path(__file__).with_name('analyze.py')),'--cache',cache]
    def run():return json.loads(subprocess.check_output(cmd,input=raw))
    first=run();path,=Path(cache).glob('*.json')
    assert run()==first
    # A JSON array previously crashed report.get(); an object with a wrong duration was accepted.
    for corruption in ([],dict(first,Duration=999.),dict(first,Beats=[float('nan')])):
        path.write_text(json.dumps(corruption),encoding='utf-8')
        assert run()==first
        assert json.loads(path.read_text(encoding='utf-8'))==first
    print('PASS actual CLI cache hit and 3 corruption recovery paths')
