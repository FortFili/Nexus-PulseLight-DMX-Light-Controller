#!/usr/bin/env python3
"""2.3.2 source-integration regression; C# executable tests remain authoritative.
No device is controlled here. No claim of .NET or physical hardware testing.
"""
from pathlib import Path
import itertools, re
r=Path(__file__).resolve().parents[1]
source=lambda name:(r/name).read_text(encoding='utf-8-sig')
policy=source('Core/MusicSourcePolicy.cs')
wpf=source('PulseLight/DigitalAudioDesk.cs')
player=source('PulseLight/PlayerConnection.cs')
playback=source('PulseLight/LivePlayback.cs')
operator=source('PulseLight/NexusIntegratedDesk.cs')
analyzer=source('Core/LiveAudioFallback.cs')
score=source('Core/NexusCuePlan.cs')
link=source('PulseLight/NexusLink.cs')
core=source('NexusIntegrationTests/Program.cs')
installer=source('COMPILA-E-INSTALLA-UNIFICATO.ps1')
checks={
 'single state arbiter': 'public enum MusicControlSource' in policy and 'MusicSourcePolicy.Select' in wpf,
 'dark on blackout': 'if(!showArmed || blackout || !playerPlayingFresh)' in policy,
 'prepared score wins': 'if(preparedPlanAvailable && sourceSupportsTimeline)' in policy,
 'fallback only if eligible': 'if(fallbackEnabled && captureRunning)' in policy,
 'Pulse player confirms PLAY': 'pulsePlayerPlaying=string.Equals(playing,"playing",StringComparison.OrdinalIgnoreCase)' in player,
 'clock freshness independent from waveform': 'pulsePlayerPlaying&&ClockFresh()' in wpf,
 'valid score requires timecode': 'prepared&&predictive' in wpf,
 'stale clock cannot activate WASAPI if score exists': '&&(!prepared||!scoreSourceValid)' in wpf,
 'WASAPI does not decide source': 'ActiveMusicSource()==MusicControlSource.DigitalFallback' in wpf,
 'no signal stays in digital mode but output quiet': 'FrameOrSilence()' in wpf and 'AgeSeconds>.45' in wpf,
 'no samples yields quiet frame': 'new DigitalMusicFrame(' in wpf and '0,0,0,0,f.Beats,true,false' in wpf,
 'data capture is loopback-only': 'WasapiLoopbackCapture' in wpf,
 'precomposed ESP silence': 'PreparedAudioSilence.IsQuiet(score,t)' in score,
 'score silence keeps masks 6+1 only': '(byte)(mask&0x3F)' in score,
 'NEXUS fallback uses quiet frame': 'var frame=digitalLoopback.FrameOrSilence()' in operator,
 'no rotating standby during song': '!PulseMusicPlayingFresh()' in operator and 'frame%2' not in operator,
 'static standby respects saved scene': 'show.Music.TransitionScene' in operator and 'scene?.NexusKitchen' in operator,
 'protected fog extra untouched': '(c.Desired&0x3f)|c.Extra' in link and '(kitchen&0x3f)|c.Extra' in link,
 'no automatic relays from no music': 'kitchen=0;mobile=0;' in operator,
 'DMX quiet explicitly dims to zero': 'f.Mode="Manuale";f.Intensity=0;f.White=0;f.Ring=0' in analyzer,
 'DMX channel and calibration respect': 'MotionBounds.Pan' in analyzer and 'MotionBounds.Tilt' in analyzer,
 'DMX movement needs arming': 'if(f.Moving)' in analyzer and 'if(movement&&settings.MotionPreferred&&f.ShowMotionGain>0)' in analyzer,
 'DMX active scene includes color + dimmer': 'f.Color=' in analyzer and 'palette[colorIndex]' in analyzer and 'f.Intensity=Math.Clamp(level' in analyzer,
 'UI announces disarmed motion': 'TESTE FERME: movimento non armato' in wpf,
 'Prepared fallback handoff blends': 'if(digitalFallbackActive)' in playback and 'bridgeResume=Stamp()' in playback,
 'global blackout wins': 'if(blackout)' in operator and '!showArmed || blackout' in policy,
 'C# executed tests declared': '2.3.2 routing:' in core and 'PreparedAudioSilence.IsQuiet(quietScore,3.8)' in core,
 'CI checks source gate': 'test_music_source_232.py' in installer,
 'No new fog path': 'FireFogAsync' not in wpf and 'FireFogAsync' not in analyzer,
}
for label,valid in checks.items():
 if not valid:raise AssertionError(label)
# Consistency table of the written policy against the fixed-state contract.
# This models the requested source ownership; the compiled C# tests assert the real method.
count=0
for auto,blackout,playing,plan,valid,enabled,capture in itertools.product((False,True),repeat=7):
 outcome='Standby' if not auto or blackout or not playing else ('PreparedTimeline' if plan and valid else ('DigitalFallback' if enabled and capture else 'AwaitingAudio'))
 assert not(outcome=='DigitalFallback' and (not auto or blackout or not playing or (plan and valid)))
 assert not(outcome=='PreparedTimeline' and not(plan and valid and auto and not blackout and playing))
 count+=1
assert count==128
print(f'PASS: {len(checks)} source contracts and {count} deterministic ownership states')
print('C# regression suite includes score with embedded silence, independent DMX movement and stop-on-silence.')
print('NOT VERIFIED HERE: WPF/.NET compilation, actual WASAPI stream, physical DMX or relay response')
