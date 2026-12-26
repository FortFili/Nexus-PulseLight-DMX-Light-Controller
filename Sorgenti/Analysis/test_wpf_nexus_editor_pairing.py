"""Static check for responsive rotation and safe pre-existing pairing selection."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'PulseLight'
r=(src/'StageRotationDesk.cs').read_text(encoding='utf-8-sig')
s=(src/'NexusSettingsDesk.cs').read_text(encoding='utf-8-sig')
assert 'UniformGrid{Columns=2,Rows=2' in r
assert 'UniformGrid{Columns=4' not in r
for label in ['"−15°"','"+15°"','"−90°"','"+90°"','"Azzera (0°)"','"Applica angolo"']:
    assert label in r,label
assert 'input.KeyDown' in r
assert 'change(NormalizeStageAngle' in r
assert 'FindExistingNexusPairing' in s and 'ValidNexusPairingFile' in s
assert 'Task.Run(FindExistingNexusPairing)' in s
assert 'nexusOptions.PairingFile=found' in s
assert 'nexusOptions.PairingFile=open.FileName' in s
assert 'File.WriteAllText' not in s and 'WriteAllBytes' not in s
assert 'NEXUS-FIRMWARE' in s and 'abbinamento.json' in s
print('PASS: responsive rotation controls; existing secret file only; validation and local lookup')
