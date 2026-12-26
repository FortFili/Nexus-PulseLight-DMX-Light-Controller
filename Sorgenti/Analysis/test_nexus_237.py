#!/usr/bin/env python3
"""2.4.4 integration audit. Static checks do not replace .NET or hardware tests."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
read=lambda path:(r/path).read_text(encoding='utf-8-sig')
core=read('Core/DigitalPcmDecoder.cs')
ui=read('PulseLight/DigitalAudioDesk.cs')
engine=read('Core/LiveAudioFallback.cs')
tests=read('NexusIntegrationTests/Program.cs')
installer=read('COMPILA-E-INSTALLA-UNIFICATO.ps1')
checks={
 'PCM 16/24/32 and float support': all(x in core for x in ('bitsPerSample is 16 or 24 or 32','bitsPerSample == 32','8388608.0','2147483648.0','BitConverter.ToSingle')),
 'stereo antiphase cannot cancel': 'Math.Abs(limited) > Math.Abs(strongest)' in core and 'destination[i] = strongest;' in core,
 'NaN values are ignored': 'if (!double.IsFinite(sample)) continue;' in core,
 'partial packet is ignored': 'data.Length / blockAlign' in core,
 'WASAPI subtype is examined': all(x in ui for x in ('format is WaveFormatExtensible extended','extended.SubFormat==PcmSubtype','extended.SubFormat==FloatSubtype')),
 'WASAPI packet length bounded': 'Math.Min(e.BytesRecorded,e.Buffer.Length)' in ui,
 'PCM decoder is wired': 'DigitalPcmDecoder.DecodeMono(' in ui,
 'device stop not reported as running': 'public bool Running=>capture!=null&&!captureFailed;' in ui,
 'manual stop disconnects event': 'old.RecordingStopped-=RecordingStopped;' in ui,
 'recover device with cooldown': 'digitalRecoveryAt=now+5' in ui and 'RecoverDigitalCapture();' in ui,
 'stale tempo resets after silence': 'if(at-quietSince>1.0)' in engine and 'confidence=0;intervals.Clear();lastBeat=-100;beats=0;' in engine,
 'channel 7 and 8 remain excluded': 'return ((byte)(kitchen&0x3f),(byte)(mobile&1));' in engine,
 'C# PCM executable tests present': all(x in tests for x in ('PCM16 stereo anti-phase','PCM24 sign extension','PCM32 was misread','IEEE float NaN','DigitalPcmDecoder.DecodeMono')),
 'installer invokes new test': 'test_nexus_237.py' in installer and r'NexusIntegrationTests\NexusIntegrationTests.csproj' in installer,
 'WPF compiled before tests': installer.index(r"'PulseLight\PulseLight.csproj') -c Release")<installer.index(r'NexusIntegrationTests\NexusIntegrationTests.csproj'),
}
for name,passed in checks.items():
 if not passed:raise AssertionError(name)
root=ET.parse(r/'PulseLight/PulseLight.csproj').getroot()
props={child.tag:(child.text or '').strip() for group in root.findall('PropertyGroup') for child in group}
assert props['Version']=='2.4.4' and props['AssemblyVersion']==props['FileVersion']=='2.4.4.0'
assert '2.4.4' in read('PulseLight/ReleaseInfo.cs')
print(f'PASS {len(checks)+2} integration + version checks; .NET executable tests still required')
