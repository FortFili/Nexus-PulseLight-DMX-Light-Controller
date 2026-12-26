#!/usr/bin/env python3
"""2.3.4 structural regression checks (not a .NET compilation or hardware test)."""
from pathlib import Path
import xml.etree.ElementTree as ET
import hashlib,re
p=Path(__file__).resolve().parents[1]
read=lambda name:(p/name).read_text(encoding='utf-8-sig')
short=read('Core/ShortcutMap.cs')
keyboard=read('PulseLight/PerformanceDesk.cs')
input_cs=read('PulseLight/StageController.cs')
keys=read('PulseLight/NexusPerformanceKeys.cs')
operator=read('PulseLight/SecondConsoleWindow.cs')
nav=read('PulseLight/WorkspaceNavigation.cs')
effects=read('Core/ShowEffects.cs')
fxui=read('PulseLight/EffectConsole.cs')
beat=read('PulseLight/AutoVisualDesk.cs')
laser=read('PulseLight/LaserDesk.cs')
installer=read('COMPILA-E-INSTALLA-UNIFICATO.ps1')
pr=ET.parse(p/'PulseLight/PulseLight.csproj').getroot()
prop=lambda name:pr.findtext('./PropertyGroup/'+name)
checks={
 'multi-action enum appended without legacy numbering shift': 'Nexus, Scene, Composite' in short,
 'composite JSON action list': 'List<FxShortcut> Actions{get;set;}=[];' in short,
 'bounded 8 actions': 'Count:>=2 and <=8' in short and 'actions.Count>8' in short,
 'reject nested macros': 'IsAtomic(a)' in short,
 'duplicate key rejected': '.Select(a=>(a.Kind,a.Target)).Distinct()' in short,
 'no combined blanket stop': 'a.Target is "STOP" or "DUAL_FLASH"' in short,
 'append updates existing Scene key': 'if(oldScene!=null)oldScene.Key=""' in short,
 'scene-key validation still enforced': 'ValidKey(key)' in short and 'ShortcutMap.Validate(this)' in read('Core/Model.cs'),
 'shortcuts persist with show': 'public List<FxShortcut> Shortcuts' in read('Core/Model.cs'),
 'keyboard add and replace separate': 'Sostituisci tutto' in keyboard and '+ Aggiungi al tasto' in keyboard,
 'keyboard composite dispatch': 'foreach(var action in binding.Actions.OrderBy(ShortcutMap.StartsShutter).ToArray()){' in keyboard and 'DispatchShortcutAction(key,action,fromKeyboard);' in keyboard and 'dmxStrobeSent' in keyboard,
 'duplicate DMX strobe suppressed in compound binding': 'if(dmxStrobe&&dmxStrobeSent)' in keyboard and 'skipDmxFlash:true' in keyboard and 'bool skipDmxFlash=false' in keys,
 'dark manual strobe creates visible DMX data': 'VisibleManualCommands' in read('Core/StrobeTrack.cs') and 'StrobeTrack.VisibleManualCommands' in read('PulseLight/StrobeDesk.cs') and 'manualFrame[darkPar.Address+4]==32' in read('NexusIntegrationTests/Program.cs'),
 'keyboard action removal': 'composite.Actions.Where((_,j)=>j!=index)' in keyboard,
 'keyboard released for nexus': 'ReleaseNexusKey(key)' in input_cs,
 'keyboard released for DMX': 'ReleaseHeldStrobe()' in input_cs,
 'compound relays OR masks': 'previous.Kitchen|mask.Kitchen' in keys and 'previous.Mobile|mask.Mobile' in keys,
 'F8 secondary window access': 'Key.F8' in input_cs and 'OpenOperatorMonitor()' in input_cs,
 'secondary window one engine': 'Window? operatorMonitor' in operator and 'Owner=this' in operator,
 'secondary window status': 'ActiveMusicSource()' in operator and 'nexusLink?.Status' in operator,
 'secondary window forwards shortcuts': 'new KeyEventHandler(KeyPressed)' in operator and 'new KeyEventHandler(KeyReleased)' in operator,
 'secondary window session release': 'ReleaseHeldStrobe();ReleaseNexusKeys()' in operator,
 'sidebar grouped DMX and ESP': 'NEXUS / ESP32' in nav and 'PULSE / DMX' in nav,
 'sidebar second-window control': 'Console 2 / separa regia' in nav,
 'new DMX effect presets': all('Preset.'+x in effects and 'Preset.'+x in fxui for x in ('BassKick','PrismShift','SideCut','HeadWeave')),
 'bounded DMX intensities': 'Math.Clamp(maxIntensity,0,100)' in effects and 'f.Intensity=(int)Math.Round(limit*level)' in effects,
 'new FX respect motion permission': 'if(move &&' in effects,
 'beat diagnostics': 'Score.Beats.Count>0' in beat and 'confidence' in beat.lower(),
 'laser output guard unchanged': 'if(digitalStandaloneMode||ambientActive' in laser,
 'CH7 CH8 not part of added effects': '0xC0' not in keyboard and '0xC0' not in effects,
 'installer respects NXL2 fixed test SHA': (lambda m: m is not None and m.group(1).upper()==hashlib.sha256((p/'NexusIntegrationTests/NexusLinkRecovery.cs').read_bytes()).hexdigest().upper())(re.search(r"\$expectedNxl2='([0-9A-Fa-f]{64})'", installer)),
 'installer invokes new source contract': 'test_nexus_234.py' in installer,
 'release metadata consistent': prop('Version')==read('PulseLight/ReleaseInfo.cs').split('public const string Version="')[1].split('"')[0] and prop('AssemblyVersion')==prop('FileVersion')==prop('Version').split('-')[0]+'.0'
}
for label,ok in checks.items():
 if not ok: raise AssertionError('FAILED: '+label)
print('PASS',len(checks),'NEXUS 2.3.4 structural checks')
print('NOT EXECUTED HERE: Windows .NET 10 build, WPF UI smoke, physical DMX or ESP/laser/fog measurements')
