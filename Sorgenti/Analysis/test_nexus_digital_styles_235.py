#!/usr/bin/env python3
"""Static source integration for improved digital stage; NOT an executable .NET test."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
read=lambda f:(r/f).read_text(encoding='utf-8-sig')
a=read('Core/LiveAudioFallback.cs');ui=read('PulseLight/DigitalAudioDesk.cs')
op=read('PulseLight/NexusIntegratedDesk.cs');t=read('NexusIntegrationTests/Program.cs')
installer=read('COMPILA-E-INSTALLA-UNIFICATO.ps1')
checks={
 'bass/mid/high flux detection':all(x in a for x in ('kickFlux','snareFlux','hatFlux','bassPower','midPower','highPower')),
 'beat tempo and pulse':all(x in a for x in ('intervals.Enqueue','Tempo=','BeatConfidence=','Pulse=')),
 'real silence turns off DMX': 'f.Mode="Manuale";f.Intensity=0;f.White=0;f.Ring=0' in a,
 'only protected ESP masks': 'return ((byte)(kitchen&0x3f),(byte)(mobile&1));' in a,
 'styles are genuinely distinctive':all(x in a for x in ('case "Techno":','case "Melodico":','case "Minimal":','case "Atmosfera":','case "NEXUS classico":')),
 'motion physical arm gate': 'if(movement&&settings.MotionPreferred&&f.ShowMotionGain>0)' in a,
 'calibration applies': 'MotionBounds.Pan' in a and 'MotionBounds.Tilt' in a,
 'master and per-fixture gain': 'Math.Clamp(settings.Intensity,0,100)' in a and 'Math.Clamp(f.MusicGain,0,100)' in a,
 'persist artistic style': 'DigitalArtStyle {get;set;}=' in op and 'DigitalResponse {get;set;}=' in op,
 'style chosen in UI': 'new ComboBox{ItemsSource=DigitalMusicLooks.Styles' in ui,
 'response slider persisted': 'DigitalResponse=response.Value' in ui,
 'DMX receives style': 'nexusOptions.DigitalArtStyle,nexusOptions.DigitalResponse' in ui,
 'ESP receives style': 'nexusOptions.DigitalArtStyle,nexusOptions.DigitalResponse' in op,
 'single-source arbitration retained': 'ActiveMusicSource()' in ui and 'DigitalFallbackReady()' in ui,
 'WASAPI capture retained': 'WasapiLoopbackCapture' in ui,
 'executable regressions added': 'NEXUS 2.3.5: six digital styles' in t,
 'installer invokes gate': 'test_nexus_digital_styles_235.py' in installer,
}
for name,passed in checks.items():
 if not passed:raise AssertionError(name)
print(f'PASS {len(checks)} static digital stage integration contracts; executable C# tests remain required')
