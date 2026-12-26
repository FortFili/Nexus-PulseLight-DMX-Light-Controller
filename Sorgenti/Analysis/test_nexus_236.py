#!/usr/bin/env python3
"""2.3.6 source/installer contract. Static only; Windows runs executable C# tests."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
a=(r/'Core/LiveAudioFallback.cs').read_text(encoding='utf-8-sig')
w=(r/'PulseLight/SecondConsoleWindow.cs').read_text(encoding='utf-8-sig')
d=(r/'PulseLight/DigitalAudioDesk.cs').read_text(encoding='utf-8-sig')
t=(r/'NexusIntegrationTests/Program.cs').read_text(encoding='utf-8-sig')
checks={
 'second console really has music and digital controllers':all(x in w for x in ('ToggleMusic()', 'StartDigitalIndependent()', 'StopDigitalIndependent()')),
 'second console has blackout action': 'StopMusicSafely("BLACKOUT CONSOLE 2")' in w,
 'second console has real playback meters':all(x in w for x in ('f.Energy','f.Bass','f.Mid','f.High')),
 'second console provides quick scenes': 'RecallScene(chosen)' in w,
 'second console previews compound keys': 'ShortcutKind.Composite' in w and 'key.Actions.Select' in w,
 'second console shows ESP and DMX states': all(x in w for x in ('NexusNode.Cucina','NexusNode.Mobile','output==null')),
 'no second audio/DMX transmitter in operator window': all(x not in w for x in ('new WasapiLoopbackCapture','new NexusLink(','new DmxOutput(')),
 'operator uses shared key registration': 'new KeyEventHandler(KeyPressed)' in w and 'new KeyEventHandler(KeyReleased)' in w,
 'standalone only one implementation': d.count('void StartDigitalIndependent()')==1 and d.count('void StopDigitalIndependent()')==1,
 'digital does not invoke Pulse toggle': 'ToggleMusic();' not in d.split('void StartDigitalIndependent()')[1].split('void StopDigitalIndependent()')[0],
 'new audio profiles': all(x in a for x in ('"Breakbeat"','"Trance"','frame.Snare','frame.Hat')),
 'new looks respect physical arm for head motion': 'if(movement&&settings.MotionPreferred&&f.ShowMotionGain>0)' in a,
 'motion remains calibrated': 'MotionBounds.Pan' in a and 'MotionBounds.Tilt' in a,
 'digital quiet returns off for both banks': 'if(frame.Quiet||frame.Energy<.045)return (0,0);' in a and 'f.Intensity=0;f.White=0;f.Ring=0' in a,
 'no protected ESP mask': 'return ((byte)(kitchen&0x3f),(byte)(mobile&1));' in a,
 'C# executable regressions included': 'NEXUS 2.3.6: Breakbeat/Trance contrast' in t,
 'installer invokes gate': 'test_nexus_236.py' in (r/'COMPILA-E-INSTALLA-UNIFICATO.ps1').read_text(),
}
for label,ok in checks.items():
 if not ok: raise AssertionError(label)
print(f'PASS {len(checks)} source/installer contracts, C# executable tests included (not executed here)')
