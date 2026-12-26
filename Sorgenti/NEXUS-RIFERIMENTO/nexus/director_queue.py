"""One preparation job at a time; no hardware commands from background jobs."""
import base64
import json
from .director import analyze_track
from .pulse_client import PulseHTTPError


def candidates(clock):
    return ([ (clock.track_id,clock.title) ] if clock.track_id else [])+[(t.id,t.title) for t in clock.upcoming]


def prepare_one(client, track, params, style, pulse, overrides, allow_download=False):
    epoch=client.epoch
    credentials=(client.host,client.port,client._token)
    def request(path,**kwargs):
        if client.epoch!=epoch:raise ValueError('Sessione cambiata')
        return client.request(path,credentials=credentials,**kwargs)
    _,_,raw=request('/v1/preparation',limit=128*1024,timeout=2)
    items=json.loads(raw).get('tracks',[])
    status=next((x.get('download','UNKNOWN') for x in items if x.get('id')==track),'NON IN CODA')
    if status=='DOWNLOADED':
        if client.epoch!=epoch:raise ValueError('Sessione cambiata')
        return 'Pronto',analyze_track(client,params,style,pulse,overrides,track_id=track)
    if status=='NOT_DOWNLOADED' and allow_download:
        caps=getattr(client,'capabilities',None)
        if caps and not caps.get('downloadRequests',False):
            return 'Abilita le richieste di download in Pulse Music',None
        selector=base64.urlsafe_b64encode(track.encode()).decode().rstrip('=')
        try:request('/v1/prepare?id='+selector,method='POST',accepted=(200,202),limit=4096,timeout=3)
        except PulseHTTPError as exc:
            if exc.status==405:return 'Pulse Music: richiesta download non disponibile',None
            if exc.status==409:return 'Pulse Music: download rifiutato o non consentito',None
            raise
        status='QUEUED'
    return {'NOT_DOWNLOADED':'Da scaricare','QUEUED':'Download in coda','DOWNLOADING':'Download in corso',
            'FAILED':'Download fallito','UNSUPPORTED':'Formato non supportato','BLOCKED':'Download bloccato',
            'UNKNOWN':'Stato download sconosciuto','NON IN CODA':'Brano non presente nella coda Pulse Music'}.get(status,status),None
