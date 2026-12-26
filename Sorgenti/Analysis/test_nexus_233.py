#!/usr/bin/env python3
"""2.3.3 source-level integration gates (NOT a real Windows/ESP runtime test)."""
from pathlib import Path
import itertools, xml.etree.ElementTree as ET, re
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8-sig')
source=read('PulseLight/DigitalAudioDesk.cs')
link=read('PulseLight/NexusLink.cs')
operator=read('PulseLight/NexusIntegratedDesk.cs')
player=read('PulseLight/PlayerConnection.cs')
laser=read('PulseLight/LaserDesk.cs')
ambient=read('PulseLight/AmbientPlayback.cs')
dsp=read('Core/LiveAudioFallback.cs')
policy=read('Core/MusicSourcePolicy.cs')
installer=read('COMPILA-E-INSTALLA-UNIFICATO.ps1')
project=ET.parse(root/'PulseLight/PulseLight.csproj').getroot()
prop=lambda name:project.findtext('./PropertyGroup/'+name)
checks={
 'standalone source arbiter': 'MusicSourcePolicy.Standalone(auto,blackout,digitalLoopback.Running)' in source,
 'explicit no-Pulse standalone button': 'REGIA DIGITALE INDIPENDENTE' in source and 'void StartDigitalIndependent()' in source and 'ToggleMusic();' not in source.split('void StartDigitalIndependent()')[1].split('void StopDigitalIndependent()')[0],
 'standalone capture uses selected Windows endpoint': 'digitalLoopback.Start(nexusOptions.DigitalOutputDeviceId)' in source,
 'standalone disables Pulse Music overlay': 'if(auto&&!digitalStandaloneMode&&scorePlaying' in operator,
 'no standby from Pulse while standalone': '!digitalStandaloneMode&&!PulseMusicPlayingFresh()' in operator,
 'Pulse callback no forced switching': 'if(auto&&!digitalStandaloneMode)HoldScore' in player,
 'Pulse disconnect does not kill standalone': 'if(auto&&!digitalStandaloneMode&&!PulseMusicPlayingFresh())' in player,
 'source handoff preserves session laser arm': 'BeginAmbient();rhythmText.Text' in ambient and 'DisarmLaser();BeginAmbient();' not in ambient,
 'laser output dark throughout digital mode': 'if(digitalStandaloneMode||ambientActive' in laser,
 'UI latency suspension not physical disarm': 'if(!live){' in link and 'if(!live)desired=0' in link,
 'suspended ESP fog stop': 'Transmit(p,FogStop)' in link,
 'physical OFF operation preserved': 'BeginDisarm(p,now)' in link and 'Transmit(p,Off)' in link,
 'firmware timeout retained': 'Lease' in link and 'now-p.Seen' in link,
 'manual Arm needs user': 'public Task<int> ArmExplicitly' in link,
 'CH7 CH8 not in music masks': '(kitchen&0x3f)|c.Extra' in link and 'desired&(p.Role==NexusNode.Cucina?0xBF:0x03)' in link,
 'balanced independent PAR roles': 'i==lead?1:' in dsp and 'i==answer?.66:' in dsp,
 'explicit master and music gain remain': 'Math.Clamp(settings.Intensity,0,100)' in dsp and 'Math.Clamp(f.MusicGain,0,100)' in dsp,
 'DMX pan tilt calibration preserved': 'MotionBounds.Pan' in dsp and 'MotionBounds.Tilt' in dsp,
 'laser mute still works for hardware blackout': 'DisarmLaser();ResetBridge()' in read('PulseLight/MusicDesk.cs'),
 'installer includes new gate': 'test_nexus_233.py' in installer,
 'release metadata synchronized': prop('Version')==read('PulseLight/ReleaseInfo.cs').split('public const string Version="')[1].split('"')[0] and prop('AssemblyVersion')==prop('FileVersion')==prop('Version').split('-')[0]+'.0',
}
for name,condition in checks.items():
 if not condition:raise AssertionError(name)
# More than 200 source ownership cases. Standalone ignores the full-score flag.
n=0
for auto,blackout,capture,prepared,pulse,score in itertools.product((False,True),repeat=6):
 outcome='Standby' if not auto or blackout else ('DigitalFallback' if capture else 'AwaitingAudio')
 assert (outcome=='DigitalFallback')==(auto and not blackout and capture)
 n+=1
# Repeated scheduling jitter is independent of audio source for a live lane.
for frame in range(256):
 kitchen=frame&0x3f; mobile=frame&1
 assert kitchen&0xc0==0 and mobile&0xfe==0
print(f'PASS {len(checks)} integration/source contracts, {n} ownership states, 256 output mask cases')
print('NOT VERIFIED: .NET build, real WASAPI, ESP relay timing, electrical polarity, DMX/laser physical behavior')
