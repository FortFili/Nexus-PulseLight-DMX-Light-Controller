"""Offline music analysis. Input: mono s16le PCM via stdin. Output: notation JSON only."""
import argparse
import contextlib
import json
import os
import sys
import hashlib
import math
from pathlib import Path

VERSION = 2
MAX_PCM = 1200 * 12000 * 2

def find_drops(y, rate, attacks, beats):
    """Estimate sustained bass/percussive arrivals with symmetric context.
    No semantic ground truth: return candidates, not a promise of exact EDM labels.
    """
    import numpy as np
    from scipy.signal import butter, sosfilt
    hop = rate // 50
    count = len(y) // hop
    if count < 250:
        return []
    audio = y[:count * hop].reshape(count, hop)
    bass_signal = sosfilt(butter(3, [35, 180], fs=rate, btype='bandpass', output='sos'), y)
    bass = np.sqrt(np.mean(bass_signal[:count*hop].reshape(count,hop)**2, axis=1))
    energy = np.sqrt(np.mean(audio**2, axis=1))
    bass_ref = max(.002, float(np.quantile(bass, .92)))
    energy_ref = max(.004, float(np.quantile(energy, .92)))
    b = np.minimum(bass/bass_ref, 2.0); e = np.minimum(energy/energy_ref, 2.0)
    # Low-band transient envelope: sustained bass alone must not trigger successive drops.
    flux = np.maximum(0, np.diff(b, prepend=0))
    # Real low-band energy share, distinct from independently normalized envelopes.
    share = np.clip(bass**2 / np.maximum(energy**2, 1e-10), 0, 1)
    bp, ep, fp, sp = [np.r_[0., np.cumsum(x)] for x in (b,e,flux,share)]
    def avg(prefix, i, j):
        i=max(0,min(count-1,int(i))); j=max(i+1,min(count,int(j)))
        return float((prefix[j]-prefix[i])/(j-i))
    # Precompute the exact same 20-frame averages for every legal refinement.
    # This avoids thousands of tiny Python loops on long tracks.
    step_b = (bp[40:] - bp[20:-20])/20 - (bp[20:-20] - bp[:-40])/20
    step_e = (ep[40:] - ep[20:-20])/20 - (ep[20:-20] - ep[:-40])/20
    steps = step_b + .5*step_e
    def refine(i):
        """Move a candidate to the nearest real step of the low band (+ total level).
        The 2 s look-ahead window also credits candidates that precede the arrival by a beat or two."""
        lo, hi = max(20, i-60), min(count-20, i+60)+1
        scores = steps[lo-20:hi-20] - .002*np.abs(np.arange(lo, hi)-i)
        return lo+int(np.argmax(scores))  # first maximum, as in the original loop
    # Examine actual audio attack candidates plus locally measured bass attacks, not future beat guesses.
    raw_candidates = set(int(round(t*50)) for t in attacks)
    center = flux[2:-2]
    local = (center > .13) & (center >= flux[:-4]) & (center >= flux[1:-3]) & (center >= flux[3:-1]) & (center >= flux[4:])
    raw_candidates.update((np.flatnonzero(local)+2).tolist())
    ranked=[]
    for i in sorted(raw_candidates):
        if not 150 <= i < count-100: continue
        pre_b=avg(bp,i-125,i-4); post_b=avg(bp,i,i+100)
        pre_e=avg(ep,i-125,i-4); post_e=avg(ep,i,i+100)
        pre_f=avg(fp,i-125,i-4); post_f=avg(fp,i,i+100)
        immediate_b=float(np.max(b[i:min(i+11,count)]))
        immediate_e=float(np.max(e[i:min(i+11,count)]))
        # A sustained rhythmic low-end return plus an actual attack; reject isolated fills and loud intros.
        gain_b=post_b-pre_b; gain_e=post_e-pre_e; gain_f=post_f-pre_f
        if post_b < .19 or gain_b < max(.10,.30*pre_b): continue
        # Absolute low-band share: a track with almost no bass must not be inflated by quantile normalisation.
        if avg(sp,i,i+100) < .22: continue
        # A bass-heavy drop may replace the melody at nearly constant loudness.
        substitution = (avg(sp,i,i+100) >= .60 and
                        avg(sp,i,i+100)-avg(sp,i-125,i-4) >= .35 and
                        gain_b >= max(.25,.50*pre_b) and post_e >= .35*pre_e)
        if immediate_b < pre_b+.20 or (immediate_e < pre_e+.10 and not substitution): continue
        if post_e < .17 or (gain_e < .035 and gain_f < .009 and not substitution): continue
        if avg(bp,i+50,i+100) < pre_b+.055: continue
        # First attack at the boundary, not the loudest kick several beats later.
        prior_peak=float(np.max(b[max(0,i-12):i]))
        if prior_peak > immediate_b*.84 and avg(bp,i-20,i) > pre_b+.08: continue
        strength=.58*gain_b+.23*gain_e+.19*min(1, gain_f*8)
        ranked.append((refine(i)/50,strength))
    events=[]
    # Keep one arrival for each multi-second neighbourhood. Prefer earliest similarly strong attack.
    while ranked:
        best=max(ranked,key=lambda x:x[1]); near=[x for x in ranked if abs(x[0]-best[0])<3.0]
        chosen=min((x for x in near if x[1]>=best[1]*.70),key=lambda x:x[0])
        events.append(round(chosen[0],4)); ranked=[x for x in ranked if abs(x[0]-chosen[0])>=5.0]
    return sorted(events)

def analyse(raw, rate, checkpoint=None):
    import numpy as np
    import librosa
    if rate != 12000 or len(raw) % 2 or not rate * 10 <= len(raw) <= MAX_PCM:
        raise ValueError('Invalid PCM length or rate')
    y = np.frombuffer(raw, dtype='<i2').astype(np.float32) / 32768
    duration = len(y) / rate
    hop = 240
    def clean(values):
        a = np.asarray(values, dtype=float).reshape(-1)
        return sorted(set(round(float(t), 4) for t in a if np.isfinite(t) and 0 <= t < duration))
    source, device, warning = 'librosa', 'CPU', ''
    beats, downbeats = [], []
    # Model file is opt-in and must already exist locally. No remote model fetch.
    if checkpoint:
        try:
            path = Path(checkpoint).resolve(strict=True)
            if not path.is_file():
                raise ValueError('Not a checkpoint file')
            import torch
            from beat_this.inference import Audio2Beats
            for target in (['cuda', 'cpu'] if torch.cuda.is_available() else ['cpu']):
                try:
                    tracker = Audio2Beats(checkpoint_path=str(path), device=target, dbn=False)
                    b, d = tracker(y, rate)
                    beats, downbeats = clean(b), clean(d)
                    if len(beats) < 3:
                        raise ValueError('Too few beats')
                    source, device = 'Beat This!', target.upper()
                    break
                except Exception as exc:
                    warning = f'Neural fallback: {type(exc).__name__}'
        except Exception as exc:
            warning = f'Neural unavailable: {type(exc).__name__}'
    mel = librosa.feature.melspectrogram(y=y, sr=rate, n_fft=1024, hop_length=hop, n_mels=48, fmax=rate/2)
    logmel = librosa.power_to_db(mel, ref=np.max)
    onset = librosa.onset.onset_strength(S=logmel, sr=rate, hop_length=hop)
    if source != 'Beat This!':
        _, frames = librosa.beat.beat_track(onset_envelope=onset, sr=rate, hop_length=hop, trim=False)
        beats = clean(librosa.frames_to_time(frames, sr=rate, hop_length=hop))
        downbeats = []  # never pretend classical beats are inferred downbeats
    onset_frames = librosa.onset.onset_detect(onset_envelope=onset, sr=rate, hop_length=hop)
    attacks = clean(librosa.frames_to_time(onset_frames, sr=rate, hop_length=hop))
    # Local spectral novelty: average log-mel vectors before/after each second.
    # This is structural evidence, not semantic section labels.
    features = np.array(logmel, dtype=np.float64)
    features -= features.mean(axis=1, keepdims=True)
    features /= np.maximum(features.std(axis=1, keepdims=True), .1)
    prefix = np.pad(np.cumsum(features, axis=1), ((0,0),(1,0)))
    radius = 75
    candidates = []
    for i in range(radius, features.shape[1]-radius, 25):
        left = (prefix[:,i]-prefix[:,i-radius])/radius
        right = (prefix[:,i+radius]-prefix[:,i])/radius
        candidates.append((i*hop/rate, float(np.sqrt(np.mean((right-left)**2)))))
    boundaries = []
    if candidates:
        threshold = max(.25, float(np.quantile([v for _,v in candidates], .82)))
        for i,(t,v) in enumerate(candidates):
            if v >= threshold and v >= max(x[1] for x in candidates[max(0,i-3):i+4]):
                if not boundaries or t-boundaries[-1]>=2:
                    boundaries.append(t)
    return dict(Schema=VERSION, Source=source, Device=device, Warning=warning, Duration=duration,
                Beats=beats, Downbeats=downbeats, Attacks=attacks, Boundaries=clean(boundaries),
                Drops=clean(find_drops(y, rate, attacks, beats)))

def valid_cached_report(report, duration, neural_required=False):
    """Reject corrupt or incompatible metadata before returning it to the player."""
    def number(x):
        # Extremely large JSON integers can overflow a conversion to float.
        try:
            return type(x) in (int, float) and math.isfinite(x)
        except OverflowError:
            return False
    if not isinstance(report, dict) or report.get('Schema') != VERSION:
        return False
    if report.get('Source') not in ('librosa', 'Beat This!'):
        return False
    if neural_required and report['Source'] != 'Beat This!':
        return False
    if not all(isinstance(report.get(k), str) for k in ('Device', 'Warning')):
        return False
    d = report.get('Duration')
    if not number(d) or abs(d-duration) > .0001:
        return False
    for key in ('Beats', 'Downbeats', 'Attacks', 'Boundaries', 'Drops'):
        values = report.get(key)
        if not isinstance(values, list) or len(values)>100000:
            return False
        previous = -1.0
        for t in values:
            if not number(t) or not previous < t < duration+.001 or t < 0:
                return False
            previous=t
    return True

def main():
    p=argparse.ArgumentParser();p.add_argument('--rate',type=int,default=12000);p.add_argument('--checkpoint');p.add_argument('--cache');args=p.parse_args()
    raw=sys.stdin.buffer.read(MAX_PCM+1)
    if args.rate != 12000 or len(raw)%2 or not args.rate*10 <= len(raw) <= MAX_PCM:
        raise ValueError('Invalid PCM length or rate')
    # Cache contains only numeric analysis, never audio or title.
    # Incremental hash avoids allocating a second copy of the complete PCM buffer.
    key=hashlib.sha256(raw)
    key.update(f'/v{VERSION}/{args.rate}'.encode())
    key.update(Path(__file__).read_bytes())
    if args.checkpoint:
        path=Path(args.checkpoint)
        if path.is_file():
            with path.open('rb') as f:
                for block in iter(lambda:f.read(1024*1024),b''): key.update(block)
    cache=Path(args.cache)/ (key.hexdigest()+'.json') if args.cache else None
    if cache and cache.is_file() and cache.stat().st_size < 4_000_000:
        try:
            report=json.loads(cache.read_text(encoding='utf-8'))
            if valid_cached_report(report, len(raw)/(2*args.rate), bool(args.checkpoint)):
                print(json.dumps(report,allow_nan=False));return
        except (ValueError,OSError): pass
    with contextlib.redirect_stdout(sys.stderr): report=analyse(raw,args.rate,args.checkpoint)
    data=json.dumps(report,allow_nan=False)
    if cache and (not args.checkpoint or report['Source']=='Beat This!'):
        try:
            cache.parent.mkdir(parents=True,exist_ok=True)
            tmp=cache.with_suffix(f'.{os.getpid()}.tmp');tmp.write_text(data,encoding='utf-8');os.replace(tmp,cache)
        except OSError: pass
    print(data)
if __name__=='__main__': main()
