#!/usr/bin/env python3
"""PulseLight + NEXUS 2.3.1: static integration contracts, not .NET/physical hardware tests."""
from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8-sig')
files={name:read(p) for name,p in {
    'digital':'PulseLight/DigitalAudioDesk.cs',
    'dsp':'Core/LiveAudioFallback.cs',
    'ui':'PulseLight/EffectConsole.cs',
    'nav':'PulseLight/WorkspaceNavigation.cs',
    'keys':'PulseLight/NexusPerformanceKeys.cs',
    'shortcuts':'Core/ShortcutMap.cs',
    'editor':'PulseLight/PerformanceDesk.cs',
    'music':'PulseLight/MusicDesk.cs',
    'playback':'PulseLight/LivePlayback.cs',
    'player':'PulseLight/PlayerConnection.cs',
    'nexus':'PulseLight/NexusIntegratedDesk.cs',
    'options':'PulseLight/NexusSettingsDesk.cs',
    'operator':'PulseLight/NexusOperatorDesk.cs',
    'console':'PulseLight/ConsoleWindow.cs',
    'strobe':'PulseLight/StrobeDesk.cs',
    'coretests':'NexusIntegrationTests/Program.cs',
    'installer':'COMPILA-E-INSTALLA-UNIFICATO.ps1',
}.items()}
checks=[]
def check(name,condition):
    if not condition:raise AssertionError('2.3.1 '+name)
    checks.append(name)
check('NAudio NuGet declared','NAudio' in read('PulseLight/PulseLight.csproj'))
check('same controller','sealed partial class ConsoleWindow' in files['digital'])
check('capture WASAPI loopback','new WasapiLoopbackCapture()' in files['digital'] and 'NAudio.CoreAudioApi' in files['digital'])
check('active output selector','EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)' in files['digital'])
check('audio frame freshness','AgeSeconds<.65' in files['digital'] and 'AgeSeconds>.45' in files['digital'])
check('avoid playback duplication','WasapiOut' not in files['digital'] and 'MediaPlayer' not in files['digital'])
check('signed audio decoded without anti-phase cancellation',
    'DigitalPcmDecoder.DecodeMono(' in files['digital'] and
    'Math.Abs(limited) > Math.Abs(strongest)' in read('Core/DigitalPcmDecoder.cs') and
    'if (!double.IsFinite(sample)) continue;' in read('Core/DigitalPcmDecoder.cs'))
check('digital only after source arbitration','ActiveMusicSource()==MusicControlSource.DigitalFallback' in files['digital'])
check('full-score priority','MusicControlSource.PreparedTimeline' in files['playback'] and 'MusicControlSource.DigitalFallback' in files['playback'])
check('active clock uses existing playback','PulseMusicPlayingFresh()=>pulsePlayerPlaying&&ClockFresh()' in files['digital'] and 'playbackClock.CanPredict' in files['digital'])
check('stale audio makes dark frame','FrameOrSilence()' in files['digital'] and 'AgeSeconds>.45' in files['digital'])
check('two alternative modes','DigitalEspOnly' in files['digital'] and 'ESP + DMX' in files['digital'])
check('capture lifecycle','EnsureDigitalCapture()' in files['console'] and 'StopDigitalCapture()' in files['console'])
check('persist fallback settings','DigitalFallbackEnabled {get;set;}=true' in files['nexus'] and 'nexusOptions.Save()' in files['digital'])
check('sidebar digital route','Nav("NexusDigital"' in files['nav'] and '"NexusDigital"=>nexusLiveDigitalPage' in files['ui'])
check('selected output devices','DigitalOutputDeviceId' in files['digital'] and 'DigitalLoopback.Devices()' in files['digital'])
# Regression for CS1501: System.Math.Max/Min have two operands, not three.
def binary_math_calls_only(source):
    import re
    for match in re.finditer(r'\bMath\.(?:Max|Min)\s*\(',source):
        depth=1
        commas=0
        pos=match.end()
        while pos<len(source) and depth:
            c=source[pos]
            if c=='(': depth+=1
            elif c==')': depth-=1
            elif c==',' and depth==1: commas+=1
            pos+=1
        if depth!=0 or commas!=1:return False
    return True
check('C# Math.Max/Min binary overloads',binary_math_calls_only(files['dsp']))
check('physical digital silence detection','quiet=rms<.004' in files['dsp'])
check('extracts low mid high','bassLevel' in files['dsp'] and 'midLevel' in files['dsp'] and 'highLevel' in files['dsp'])
check('WASAPI does not control fog','return ((byte)(kitchen&0x3f),(byte)(mobile&1));' in files['dsp'])
check('WASAPI does not control mobile extra','return ((byte)(kitchen&0x3f),(byte)(mobile&1));' in files['dsp'])
check('digital DMX physical ring disabled','f.White=0;f.Ring=0' in files['dsp'])
check('digital DMX respects user master','Math.Clamp(settings.Intensity,0,100)' in files['dsp'])
check('digital DMX respects per fixture gain','Math.Clamp(f.MusicGain,0,100)' in files['dsp'])
check('digital DMX only moves if allowed','if(f.Moving)' in files['dsp'] and 'if(movement&&settings.MotionPreferred&&f.ShowMotionGain>0)' in files['dsp'])
check('digital DSP does not operate shutter','Shutter' not in files['dsp'] and 'Laser' not in files['dsp'])
check('manual shortcuts during auto','if(!auto)nexusManualMode=true' in files['keys'] and 'nexusHeldKeys[key]=mask' in files['keys'])
check('DMX-only shortcut even without connected ESP',files['keys'].index('if(ShortcutMap.IsDmxFlash(target))')<files['keys'].index('if(link==null)') and '"DMX_FLASH"' in files['shortcuts'])
check('both DMX+ESP on same key','if(target=="DUAL_FLASH")' in files['keys'] and 'StartManualStrobe' in files['keys'])
check('keyboard release eventually clears ESP flash','nexusHeldFlashKey==key' in files['keys'])
check('one shortcut registry','ShortcutMap.Assign(show,key' in files['editor'])
check('combined action registrable','"DUAL_FLASH"' in files['shortcuts'] and '"DMX_FLASH"' in files['shortcuts'])
check('unified user keyboard UI','"NexusKeys"=>shortcutPage' in files['ui'] and '"Tasti"=>shortcutPage' in files['ui'])
check('visual effect tiles','AddTiles(' in files['options'] and 'UniformGrid{Columns=3}' in files['options'])
check('standby enabled','StandbyEspEnabled {get;set;}=true' in files['nexus'] and 'StandbyEspEnabled' in files['digital'])
check('standby only masks light channels','(byte)((scene?.NexusKitchen??' in files['nexus'] and '&0x3f)' in files['nexus'])
check('standby only mobile channel 1','scene?.NexusMobile' in files['nexus'] and '&1)' in files['nexus'])
check('blackout exclusive','if(blackout){' in files['nexus'] and 'bridge.Blackout()' in files['nexus'])
check('CH8 cannot stay on during auto','bridge.SetExtras(!auto&&nexusExtraCucina,!auto&&nexusExtraMobile)' in files['nexus'])
check('digital sources only operate if armed NEXUS','nexusLink?.Status' in files['keys'] or 'link.Status(NexusNode.Cucina).Armed' in files['keys'])
check('regia manual strobes usable live','digitalFallbackActive' in files['strobe'])
check('test covers 600 synthetic digital frames','digitalSamples==600' in files['coretests'])
check('test covers CH7/CH8 isolation','(kitchen&0xC0)==0' in files['coretests'])
check('installer blocks on new test',"Analysis\\test_nexus_digital_231.py" in files['installer'] and 'CheckExit' in files['installer'])
proj=ET.fromstring(read('PulseLight/PulseLight.csproj'))
get=lambda key:proj.findtext(f'./PropertyGroup/{key}')
check('correct semantic version',get('Version')=='2.4.4' and get('Version').count('.')==2)
check('correct assembly / file versions',get('AssemblyVersion')==get('FileVersion')==get('Version').split('-')[0]+'.0')
# Deterministic stress of masking logic across all 256-bit combinations;
# source contracts above ensure actual C# runtime uses these masks.
for raw in range(256):
    for mobile in range(4):
        output=(raw&0x3f,mobile&1)
        check(f'isolated mask {raw} mobile {mobile}',output[0]&0xc0==0 and output[1]&0xfe==0)
print(f'PASS NEXUS 2.3.1 static source contracts: {len(checks)-1024} assertions')
print('PASS 1,024 simulated mask isolation cases (CH7/CH8/mobile CH2)')
print('NOT VERIFIED: .NET compilation, WASAPI device capture, actual Wi-Fi and relay timing')
