"""Regia: explicit connection, live and analyzed score, independent legacy modes."""
import time
import json
from PySide6.QtCore import Qt
from PySide6.QtWidgets import (QCheckBox,QWidget,QVBoxLayout,QHBoxLayout,QLineEdit,QSpinBox,QComboBox,QTableWidget,QTableWidgetItem,QHeaderView,QProgressBar,QAbstractItemView)
from .widgets import panel,row,label,btn
from .director import STYLES, analyze_track, motif, MOTIFS
from .director_queue import candidates,prepare_one
from .director_cache import load_score,save_score

class DirectorPage(QWidget):
    def __init__(self,w):
        super().__init__();self.w=w;self.d=w.d.director;self.client=w.d.audio.pulse_client;self.last_refresh=0;self.analysis_busy=False;self.loaded=None;self.last_queue_refresh=0;self.table_key=None
        v=QVBoxLayout(self);v.setContentsMargins(2,2,4,8);v.setSpacing(12)
        card,c=panel();c.addWidget(label('PULSE MUSIC / API v1','h'))
        self.status=label('Non collegato','badge');self.status.setTextFormat(Qt.PlainText);c.addWidget(self.status)
        self.host=QLineEdit(self.client.host);self.host.setPlaceholderText('127.0.0.1')
        self.port=QSpinBox();self.port.setRange(1,65535);self.port.setValue(self.client.port)
        self.token=QLineEdit();self.token.setEchoMode(QLineEdit.Password);self.token.setPlaceholderText('Token locale di Pulse Music')
        c.addLayout(row(label('Indirizzo IPv4'),self.host,label('Porta'),self.port));c.addWidget(self.token)
        c.addLayout(row(btn('Collega',self.connect,'accent'),btn('Scollega',self.disconnect),None))
        helptext=label('Pulse Music → Impostazioni / Integrazioni: abilita API e condivisione PCM. Incolla il token. Per Timecode abilita anche analisi dei brani scaricati. Usa 127.0.0.1 sullo stesso PC; LAN solo su rete fidata (HTTP non cifrato).','muted');helptext.setWordWrap(True);c.addWidget(helptext)
        self.track=label('Nessun brano','title');self.track.setTextFormat(Qt.PlainText);self.track.setWordWrap(True);c.addWidget(self.track)
        self.time=label('00:00 / 00:00','muted');self.progress=QProgressBar();self.progress.setRange(0,1000);self.progress.setTextVisible(False);c.addLayout(row(self.time,self.progress));v.addWidget(card)
        card,c=panel();c.addWidget(label('REGIA / SCELTA ARTISTICA','h'))
        self.mode=QComboBox();self.mode.addItems(['Live','Timecode','Ibrida']);self.mode.setCurrentText('Ibrida');self.style=QComboBox();self.style.addItems(STYLES);self.style.setCurrentText(self.d.style)
        self.style.currentTextChanged.connect(self.change_style)
        c.addLayout(row(label('Modalità'),self.mode,label('Stile'),self.style))
        self.timing=QComboBox()
        self.timing.addItem('Uscita digitale Windows (WASAPI) + partitura Pulse','Digitale')
        self.timing.addItem('Solo Pulse Music API / Timecode','Pulse')
        self.timing.setCurrentIndex(0 if self.d.timing=='Digitale' else 1)
        self.timing.currentIndexChanged.connect(lambda _:self.set_value('timing',self.timing.currentData()))
        c.addLayout(row(label('Riferimento ritmo'),self.timing))
        self.auto_strobe=QCheckBox('Accenti strobo musicali automatici (con limiti relè)')
        self.auto_strobe.setChecked(self.d.auto_strobe)
        self.auto_strobe.toggled.connect(lambda n:self.set_value('auto_strobe',n))
        c.addWidget(self.auto_strobe)
        self.pulse=QSpinBox();self.pulse.setRange(100,240);self.pulse.setValue(round(self.d.pulse*1000));self.pulse.setSuffix(' ms');self.pulse.valueChanged.connect(lambda n:self.set_value("pulse",n/1000))
        self.offset=QSpinBox();self.offset.setRange(-500,500);self.offset.setValue(round(self.d.offset*1000));self.offset.setSuffix(' ms');self.offset.setSingleStep(10);self.offset.setToolTip('Positivo: le luci scattano PRIMA. Negativo: DOPO. Se vedi le luci in ritardo sulla musica, aumenta di 10 ms alla volta.');self.offset.valueChanged.connect(lambda n:self.set_value("offset",n/1000))
        c.addLayout(row(label('Durata cue (partitura)'),self.pulse,label('Anticipo Timecode'),self.offset))
        from .relay_guard import PROFILES
        self.profile=QComboBox();self.profile.addItems(list(PROFILES));self.profile.setCurrentText(self.d.relay_profile)
        self.profile.currentTextChanged.connect(lambda t:self.set_value('relay_profile',t))
        c.addLayout(row(label('Velocità relè (Prudente / Bilanciato / Veloce)'),self.profile))
        c.addLayout(row(btn('AVVIA REGIA',self.start,'accent'),btn('STOP REGIA',w.stop_show,'off')))
        self.blackout=btn('Blackout regia');self.blackout.setCheckable(True);self.blackout.toggled.connect(lambda n:setattr(self.d,'blackout',n));c.addWidget(self.blackout)
        self.cue=label('In ascolto','badge');c.addWidget(self.cue)
        self.forecast=label('Prossimo cue: —','muted');self.forecast.setWordWrap(True);c.addWidget(self.forecast)
        self.look=label('○   ○   ○   ○   ○   ○','title');c.addWidget(self.look)
        self.relay_health=label('Regia · verifica uscite ESP','muted')
        self.relay_health.setWordWrap(True);c.addWidget(self.relay_health)
        self.fog_drop=QCheckBox('CH7 · eroga fumo automaticamente ai drop confermati')
        self.fog_drop.setChecked(self.w.p.get('fog_music',False))
        self.fog_drop.toggled.connect(self.toggle_fog_drop)
        c.addWidget(self.fog_drop)
        self.fog_status=label('Fumo · attesa','muted');self.fog_status.setWordWrap(True);c.addWidget(self.fog_status)
        text=label('Digitale: usa il segnale riprodotto dagli altoparlanti/cuffie Windows per correggere la fase della partitura preparata da Pulse Music. Non sostituisce la preparazione anticipata dei brani; serve che Windows riproduca realmente l’audio locale. Se il player usa un’uscita diversa da quella predefinita, scegli il relativo ingresso Loopback nella pagina Audio prima di avviare la regia. Strobo: tieni premuto SPAZIO per una raffica momentanea, anche durante la regia; rilascia per tornare alla musica. CH7 fumo e CH8 extra non seguono lo strobo. La durata cue riguarda la regia digitale: i relè fisici hanno un tempo minimo di accensione e recupero per evitare impulsi troppo brevi. Per uno strobo rapido serve hardware elettronico compatibile. Live usa gli eventi del segnale selezionato nella pagina Audio. Timecode segue la partitura. Ibrida usa il PCM di Pulse Music quando manca la partitura e passa a Timecode quando è pronta. Pause, seek e cambio traccia seguono lo stato del player. Timecode prepara la coreografia prima della riproduzione. CH1–6 e il gruppo mobile sono le luci; CH8 e uscita extra mobile sono esclusi. CH7 usa soltanto gli eventi drop, se abilitato in Impostazioni → Profili e fumo.','muted');text.setWordWrap(True);c.addWidget(text)
        v.addWidget(card)
        card,c=panel();c.addWidget(label('LABORATORIO EFFETTI / RUOLI MUSICALI','h'))
        hint=label('Scegli un motivo per ciascuna fase, oppure lascia la scelta automatica. In Live le modifiche sono immediate; per Timecode ricalcola la partitura.','muted');hint.setWordWrap(True);c.addWidget(hint)
        for section in ('Calma','Voce','Ritmo','Crescita','Intenso','Drop'):
            selector=QComboBox();selector.addItems(('Scelta automatica',)+MOTIFS);selector.setCurrentText(self.d.overrides.get(section,'Scelta automatica'))
            def change(value,section=section):
                if value=='Scelta automatica':self.d.overrides.pop(section,None)
                else:self.d.overrides[section]=value
                self.save_settings()
            selector.currentTextChanged.connect(change);c.addLayout(row(label(section),None,selector))
        v.addWidget(card)
        card,c=panel();c.addWidget(label('PARTITURA DEL BRANO','h'))
        self.prepare=btn('Prepara brano corrente / riprova',self.analyze,'accent');c.addWidget(self.prepare)
        self.auto_queue=QCheckBox('Prepara automaticamente i brani della coda');self.auto_queue.setChecked(self.d.auto_queue)
        self.auto_queue.toggled.connect(lambda n:self.set_queue_opt('auto_queue',n));c.addWidget(self.auto_queue)
        self.auto_download=QCheckBox('Richiedi automaticamente a Pulse Music i download mancanti')
        self.auto_download.setChecked(self.d.auto_download)
        self.auto_download.toggled.connect(lambda n:self.set_queue_opt('auto_download',n));c.addWidget(self.auto_download)
        note=label('I download utilizzano spazio sul PC: puoi disattivarli qui. Pulse Music deve autorizzare analisi e preparazione nelle proprie impostazioni. La modalità Ibrida usa intanto il PCM live quando la partitura non è pronta.','muted')
        note.setWordWrap(True);c.addWidget(note)
        self.queue=QTableWidget(0,3);self.queue.setHorizontalHeaderLabels(['Brano','Preparazione','Cue']);self.queue.horizontalHeader().setSectionResizeMode(QHeaderView.Stretch);self.queue.setEditTriggers(QAbstractItemView.NoEditTriggers);self.queue.setMinimumHeight(190);c.addWidget(self.queue)
        self.report=label('Nessuna partitura · analisi locale mediante FFmpeg','muted');self.report.setWordWrap(True);c.addWidget(self.report)
        self.table=QTableWidget(0,5);self.table.setHorizontalHeaderLabels(['Tempo','Durata','Sezione','Effetto','Luci']);self.table.horizontalHeader().setSectionResizeMode(QHeaderView.Stretch);self.table.setEditTriggers(QAbstractItemView.NoEditTriggers);self.table.setMinimumHeight(260);c.addWidget(self.table);v.addWidget(card);v.addStretch()
    def save_settings(self):self.w.setopt("director",self.d.settings())
    def toggle_fog_drop(self,enabled):
        if enabled and not self.w.p.get('fog_remote_confirmed',False):
            self.w.warn('Conferma in Impostazioni che CH7 controlla solo il contatto remoto del fumo, NON la sua alimentazione.')
            self.fog_drop.blockSignals(True)
            self.fog_drop.setChecked(False)
            self.fog_drop.blockSignals(False)
            return
        self.w.setopt('fog_music',bool(enabled))
    def set_value(self,k,value):setattr(self.d,k,value);self.save_settings()
    def set_queue_opt(self,k,value):setattr(self.d,k,bool(value));self.save_settings()
    def change_style(self,s):self.set_value("style",s)
    def connect(self):
        if self.w.d.show.mode=="Regia":self.w.stop_show()
        try:self.client.connect(self.host.text(),self.port.value(),self.token.text())
        except Exception as e:self.w.warn(str(e));return
        self.token.clear()
        if self.d.timing!='Digitale' or not self.w.p['source'].startswith('pc:Loopback'):
            self.w.setopt('source','pc:pulse' if self.d.timing=='Digitale' else 'pulse:api')
        self.w.load_sources()
    def disconnect(self):
        if self.w.d.show.mode=='Regia':self.w.stop_show()
        self.client.close()
    def start(self):
        source=self.mode.currentText()
        if not (self.w.d.control() or self.w.d.link.states['audio'].armed):self.w.warn('Abilita prima le uscite.');return
        if self.d.timing=='Digitale':
            if not self.w.p['source'].startswith('pc:Loopback'):
                self.w.setopt('source','pc:pulse')
            self.w.load_sources()
        elif source in ('Ibrida','Timecode') and self.d.timing=='Pulse':
            self.w.setopt('source','pulse:api');self.w.load_sources()
        if source in ('Timecode','Ibrida') and not self.client.clock.fresh(time.monotonic()):
            self.w.warn('Collega Pulse Music e avvia un brano prima di attivare la regia.');return
        if source=='Timecode' and not self.client.clock.analysis:
            self.w.warn('Abilita analisi brani scaricati nelle impostazioni di Pulse Music.');return
        if source=='Ibrida' and not (self.client.clock.analysis or self.client.clock.audio or self.d.timing=='Digitale'):
            self.w.warn('Abilita condivisione PCM oppure analisi in Pulse Music.');return
        self.w.stop_show();self.d.start(source);self.blackout.setChecked(False)
        self.w.d.show.select('Regia',time.monotonic());self.w.d.tick()
    def cache_signature(self):
        return (self.client.epoch,json.dumps([self.w.p['audio'],self.d.style,self.d.pulse,self.d.overrides],sort_keys=True))
    def analyze(self):
        self.d.reset_cache(self.cache_signature())
        track=self.client.clock.track_id
        if not track or not self.client.clock.analysis:self.w.warn('Collega Pulse Music e abilita analisi.');return
        self.d.queue_retry.pop(track,None);self.d.scores.pop(track,None)
        # Keep Ibrida/Live running while the background analysis is prepared.
        self.schedule(time.monotonic(),manual=True)
    def schedule(self,now,manual=False):
        d=self.d;client=self.client;s=client.clock;key=self.cache_signature();d.reset_cache(key)
        if d.queue_busy or not s.analysis or not s.fresh(now) or s.remote or s.crossfade:return
        if self.w.closing:return
        tracks=candidates(s)
        # Near the end of the current track the imminent next track takes
        # priority; otherwise do not starve the song already playing.
        if not manual and s.duration and s.duration-s.at(now)<18 and len(tracks)>1:
            tracks=[tracks[1],tracks[0]]+tracks[2:]
        for track_id,_ in tracks:
            if track_id not in d.disk_checked and not d.score_for(track_id):
                d.disk_checked.add(track_id)
                cached=load_score(track_id,key[1])
                if cached:d.store_score(cached);d.queue_status[track_id]='Da cache · pronto'
        if not manual and not self.auto_queue.isChecked():return
        ids={tid for tid,_ in tracks}
        for mapping in (d.queue_retry,d.queue_status):
            for old in set(mapping)-ids:mapping.pop(old,None)
        if manual:tracks=tracks[:1]
        track=next((tid for tid,_ in tracks if not d.score_for(tid) and now>=d.queue_retry.get(tid,0)),None)
        if track is None:return
        d.queue_busy=True;d.queue_status[track]='Preparazione…'
        params=dict(self.w.p['audio']);style=d.style;pulse=d.pulse;overrides=dict(d.overrides);download=self.auto_download.isChecked()
        def done(result,error):
            d.queue_busy=False
            if key!=self.cache_signature() or d.cache_key!=key:return
            if error:d.queue_status[track]='Errore: '+str(error);d.queue_retry[track]=time.monotonic()+15;return
            status,score=result;d.queue_status[track]=status
            if score:
                d.store_score(score)
                try:save_score(score,key[1])
                except (OSError,TypeError,ValueError):pass
            else:d.queue_retry[track]=time.monotonic()+(60 if status in ('Non supportato','Bloccato','Download fallito') else 10)
        self.w.background(lambda:prepare_one(client,track,params,style,pulse,overrides,download),done)
    def update_queue(self,s):
        d=self.d;tracks=candidates(s);self.queue.setRowCount(len(tracks))
        for i,(tid,title) in enumerate(tracks):
            score=d.score_for(tid)
            for j,value in enumerate((('▶ ' if i==0 else '')+title, 'Pronto' if score else d.queue_status.get(tid,'In attesa'),str(len(score.cues)) if score else '—')):
                self.queue.setItem(i,j,QTableWidgetItem(value))
        score=d.score_for(s.track_id)
        if score:
            message=f'{len(score.cues)} cue · {len(score.drops)} drop · {score.duration:.1f} s · PARTITURA PRONTA'
        elif not s.track_id:message='Nessun brano Pulse Music selezionato.'
        elif not s.analysis:message='Abilita analisi dei brani scaricati nelle impostazioni di Pulse Music.'
        elif not self.auto_queue.isChecked():message='Preparazione automatica disattivata: usa il pulsante Prepara brano.'
        else:message=d.queue_status.get(s.track_id,'In coda: attesa della preparazione automatica.')
        if not score and message in ('Da scaricare','Download in coda','Download in corso'):
            message+=(' · attendo Pulse Music' if self.auto_download.isChecked()
                      else ' · abilita il download automatico qui sopra')
        self.report.setText(message)
        if self.table_key is score:return
        # Rendering thousands of QTableWidgetItem objects in one GUI tick
        # can stall the entire 60 Hz stage preview. The full score is kept.
        self.table_key=score;cues=score.cues[:600] if score else ();self.table.setRowCount(len(cues))
        for i,cu in enumerate(cues):
            for j,value in enumerate((f'{cu.start:.2f} s',f'{cu.duration*1000:.0f} ms',cu.section,cu.effect,' '.join(str(k+1) for k in range(6) if cu.mask&(1<<k)))):
                self.table.setItem(i,j,QTableWidgetItem(value))
    def refresh(self,now):
        if now-self.last_refresh<.12:return
        self.last_refresh=now;s=self.client.clock;self.schedule(now)
        if self.w.current!=8:return
        caps=self.client.capabilities
        info=(' · Download API abilitati' if caps.get('downloadRequests') else
              ' · Download API non abilitati in Pulse Music' if caps else '')
        self.status.setText(self.client.status + (" · Analisi abilitata" if s.analysis else " · Analisi NON abilitata") +
                            info + " · " + self.client.pcm_status)
        if now-self.last_queue_refresh>=.8:
            self.last_queue_refresh=now;self.update_queue(s)
        if self.fog_drop.isChecked()!=self.w.p.get('fog_music',False):
            self.fog_drop.blockSignals(True)
            self.fog_drop.setChecked(self.w.p.get('fog_music',False))
            self.fog_drop.blockSignals(False)
        self.track.setText(f'{s.title} — {s.artist}' if s.track_id else 'Nessun brano')
        def fmt(t):return f'{int(t)//60:02d}:{int(t)%60:02d}'
        pos=s.at(now) if s.fresh(now) else s.position
        self.time.setText(fmt(pos)+' / '+fmt(s.duration));self.progress.setValue(min(1000,int(1000*pos/max(1,s.duration))))
        score=self.d.score_for(s.track_id) if s.analysis and s.fresh(now) else None
        next_cue=score.next_cue(pos) if score else None;next_drop=score.next_drop(pos) if score else None
        forecast=f'Prossimo cue: {next_cue.effect} / {next_cue.section} tra {max(0,next_cue.start-pos):.1f} s' if next_cue else (
            'Prossimo cue: in preparazione · live temporaneo se il PCM è disponibile' if self.d.queue_busy else
            'Prossimo cue: — (controlla analisi, download e collegamento Pulse Music)')
        if next_drop is not None:forecast+=f' · Drop rilevato tra {next_drop-pos:.1f} s'
        self.forecast.setText(forecast)
        self.cue.setText(self.d.engine+'  ·  '+self.d.section+'  ·  '+self.d.effect if self.w.d.show.mode=='Regia' else 'Regia ferma')
        self.fog_status.setText(self.w.d.music_fog_state)
        # Distinguish the requested look from the last real ESP report.
        guard=self.w.d.stage_guard
        a=self.w.d.link.states['relay'];b=self.w.d.link.states['audio']
        wanted=self.w.d.display_relay_mask & 63
        actual=a.mask & 63
        mobile_wanted=bool(self.w.d.display_mobile_mask & 1)
        mobile_actual=bool(b.mask & 1)
        mismatch=(wanted != actual or (b.armed and mobile_wanted!=mobile_actual))
        if self.w.d.show.mode != 'Regia':
            info='Regia ferma · nessuna uscita musicale attiva'
        elif not a.online or not b.online:
            info='ESP non collegato: verifica rete e abilitazione uscite'
        elif mismatch and now-guard.changed_at>.65:
            info='ATTENZIONE: uscite comandate diverse dallo stato ESP · controlla relè, rete e tempi'
        elif mismatch:
            info='Attesa telemetria ESP · stato comandato diverso da ultimo confermato'
        else:
            info='Comandi e ultimo stato ESP concordi'
        self.relay_health.setText(info + f' · protezione: {guard.MIN_ON*1000:.0f} ms ON / {guard.MIN_OFF*1000:.0f} ms OFF'
                                  f' · CH1–6: {wanted:06b}/{actual:06b} · mobile: {int(mobile_wanted)}/{int(mobile_actual)}')
        mask=self.w.d.last_logical;self.look.setText('   '.join('●' if mask&(1<<i) else '○' for i in range(6))+'   |   MOBILE '+('ON' if self.w.d.display_mobile_mask&1 else 'OFF'))

def director_page(w):
    w.director_panel=DirectorPage(w);return w.director_panel
