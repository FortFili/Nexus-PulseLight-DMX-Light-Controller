import json, subprocess, sys, tempfile
from pathlib import Path
import numpy as np

def main():
    sr=12000;t=np.arange(sr*12)/sr
    beat=(t%0.5)<.055
    audio=((.06*np.sin(2*np.pi*220*t)+.55*beat*np.sin(2*np.pi*95*t)) * np.where(t<6,.5,1))
    raw=(audio*32767).astype('<i2').tobytes()
    with tempfile.TemporaryDirectory() as cache:
        command=[sys.executable,str(Path(__file__).with_name('analyze.py')),'--cache',cache]
        a=json.loads(subprocess.check_output(command,input=raw));b=json.loads(subprocess.check_output(command,input=raw))
        assert a==b and a['Source']=='librosa' and a['Duration']==12 and len(a['Beats'])>=12, a
        assert not a['Downbeats'] and all(0<=v<12 for k in ('Beats','Attacks','Boundaries') for v in a[k])
        assert len(list(Path(cache).glob('*.json')))==1
        print('PASS: classical audio, beats, metadata cache, no fabricated downbeats:',len(a['Beats']),'beats',len(a['Attacks']),'attacks')
if __name__=='__main__':main()
