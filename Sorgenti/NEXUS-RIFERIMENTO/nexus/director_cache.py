"""Validated, versioned local cache for prepared relay scores.

No tokens, audio samples, or download paths are stored. The cache exists only
on the user's own machine; it cannot grant access to new Pulse Music downloads.
"""
from __future__ import annotations
import hashlib
import json
import math
import os
from pathlib import Path
import tempfile
from .director import Cue, Score
from .config import HOME

VERSION=6
DIR=HOME/'director-score-cache'
MAX_FILE_SIZE=2*1024*1024


def _key(track_id,signature):
    if not isinstance(track_id,str) or not 1<=len(track_id.encode('utf-8'))<=512:
        raise ValueError('ID brano non valido')
    raw=json.dumps([VERSION,track_id,signature],sort_keys=True,ensure_ascii=False,
                   separators=(',',':'),default=str).encode('utf-8')
    return hashlib.sha256(raw).hexdigest()


def load_score(track_id,signature):
    """Return None on missing, incompatible, incomplete or corrupt entries."""
    try:
        path=DIR/(_key(track_id,signature)+'.json')
        if not path.is_file() or path.stat().st_size>MAX_FILE_SIZE:return None
        data=json.loads(path.read_text(encoding='utf-8'))
        if data.get('v')!=VERSION or data.get('id')!=track_id:return None
        duration=float(data['duration'])
        if not math.isfinite(duration) or not .1<=duration<=1800:return None
        raw_cues=data['cues']
        if not isinstance(raw_cues,list) or len(raw_cues)>16000:return None
        cues=[];last=-1.
        for c in raw_cues:
            if not isinstance(c,list) or len(c)!=6:return None
            at,length,section,effect,mask,mobile=c
            at=float(at);length=float(length)
            if (not math.isfinite(at) or not math.isfinite(length) or
                not 0<=at<=duration or not 0<length<=1 or at<last or at+length>duration+.001 or
                not isinstance(section,str) or len(section)>40 or
                not isinstance(effect,str) or len(effect)>80 or
                type(mask) is not int or not 0<=mask<=63 or type(mobile) is not bool):
                return None
            cues.append(Cue(at,length,section,effect,mask,mobile));last=at
        drops=tuple(float(d) for d in data['drops'])
        if len(drops)>600 or not all(math.isfinite(x) and 0<=x<=duration for x in drops) or list(drops)!=sorted(drops):return None
        return Score(track_id,cues,duration,drops)
    except (OSError,ValueError,TypeError,KeyError,OverflowError):return None


def save_score(score,signature):
    key=_key(score.track_id,signature)
    if len(score.cues)>16000 or not .1<=score.duration<=1800:return False
    data={'v':VERSION,'id':score.track_id,'duration':score.duration,'drops':list(score.drops),
          'cues':[[c.start,c.duration,c.section,c.effect,c.mask,c.mobile] for c in score.cues]}
    raw=json.dumps(data,ensure_ascii=False,separators=(',',':'),allow_nan=False).encode('utf-8')
    if len(raw)>MAX_FILE_SIZE:return False
    DIR.mkdir(parents=True,exist_ok=True)
    fd,tmp=tempfile.mkstemp(prefix='score-',suffix='.tmp',dir=DIR)
    path=DIR/(key+'.json')
    try:
        with os.fdopen(fd,'wb') as stream:
            stream.write(raw);stream.flush();os.fsync(stream.fileno())
        os.replace(tmp,path)
        return True
    finally:
        if os.path.exists(tmp):os.unlink(tmp)
