"""Independent checks of source integration and numeric bounds. Not a C# execution."""
from pathlib import Path
import hashlib, re, math, xml.etree.ElementTree as ET
p=Path(__file__).resolve().parents[1]
def src(path):return (p/path).read_text(encoding='utf-8-sig')
checks=0
def check(ok,name):
    global checks
    assert ok,name
    checks+=1;print('PASS',name)
protected=src('Tests/PROTECTED-REGIA-R1-SHA256.txt').splitlines()
check(all(hashlib.sha256((p/name).read_bytes()).hexdigest()==sha for sha,name in (line.split('  ',1) for line in protected)),f'{len(protected)} protected analysis/core files byte-identical to R1')
for f in [*p.rglob('*.csproj'),*p.rglob('*.xaml')]:ET.parse(f)
check(True,'project and XAML XML')
lighting=src('Core/Lighting.cs');effects=src('Core/ShowEffects.cs');model=src('Core/Model.cs');bounds=src('Core/MotionBounds.cs');live=src('PulseLight/LiveLayers.cs');play=src('PulseLight/LivePlayback.cs');deck=src('PulseLight/EffectConsole.cs');keys=src('PulseLight/PerformanceDesk.cs');route=src('PulseLight/RoutingDesk.cs');scene=src('PulseLight/StageController.cs')
check('MotionBounds.Pan(f,f.Pan)' in lighting and 'MotionBounds.Tilt(f,f.Tilt)' in lighting and 'MotionBounds.Validate(f)' in lighting,'final DMX clamps and validates axes')
check('MotionBounds.Pan(f,pan??f.Pan)' in effects and 'MotionBounds.Tilt(f,tilt??f.Tilt)' in effects,'preview uses same range')
check('PanMax {get;set;}=100' in model and 'TiltMax {get;set;}=100' in model,'full default range preserves legacy config')
check('MotionBounds.Restricted(x)' in src('PulseLight/FixtureArt.cs') and 'EditMotionBounds(f)' in keys,'visible calibration sector and editor entry')
check('output!=null||laserOut.IsEnabled' in src('PulseLight/HeadMotionDesk.cs'),'range calibration requires output and laser disarmed')
check(play.index('performances[plan.TrackId].Apply')<play.index('BlendResume();')<play.index('ApplyLiveLayers(plan,pos,previous)'),'live effect after automatic frame, no composer rewrite')
check('ExitAutoForManual' not in live and 'auto=false' not in live and 'StartEffect(chosenPreset' in deck,'preset start does not stop Auto Show')
check('plan.Score.BeatPosition(pos)' in live and 'layer.Sync?phase' in live,'optional player beat phase synchronization')
check('LiveLook.Blend' in live and 'LiveLook.Scene' in live and 'ReleaseLiveOwners' in live,'live scene and release blend')
check('StopPreset();' in src('PulseLight/MusicDesk.cs').split('void StopMusicSafely',1)[1].split('CheckBox?',1)[0] and 'liveSceneStates.Clear()' in src('PulseLight/ShowDesk.cs'),'stop/blackout clears live layers')
check('if(auto){if(!blackout)RecallLiveLook(s);return;}' in keys and 'SceneInUse(s)' in scene,'live scene recall and deletion protection')
check('RequestRebuild(false)' in route and 'StopMusicSafely' not in route,'routing reuses musical rebuild without stopping')
check('PresetSettings' in keys and 'StopIds' in keys and 'LoadShortcutEditor' in keys,'fixed shortcut editor and recall')
check('HeadFxNeedsLaserOff' not in live and 'HeadFxNeedsLaserOff' not in src('PulseLight/LaserDesk.cs') and 'Disarma il laser fisico prima' not in live,'R5: nessun blocco tra FX live delle teste e laser fisico')
check('Role==FixtureRole.Disabled?0' in src('Core/LiveLook.cs') and 'f.Ring=0' in src('Core/LiveLook.cs'),'live look cap and internal ring suppression')
for name in ['ColorSplit','ReverseRibbon','OuterFrame','SideDialogue','TwinArc','CrossTilt','HeadFocus','FrontFill']:
    check(f'case Preset.{name}:' in effects and deck.count(f'Preset.{name}')>=2 and 'Enum.GetValues<Preset>()' in keys,f'new live preset {name} visible and assignable')
check(src('AVVIA-PULSELIGHT.ps1')==src('COMPILA-0293.ps1') and '$TestBloccanti = $true' in src('AVVIA-PULSELIGHT.ps1'),'both build scripts fail on tests')
# Numeric reference for percentage-to-byte and bounds. It is not a run of the C# source.
count=0
for lo in range(0,101,5):
    for hi in range(lo,101,5):
        prev=-1
        for requested in range(101):
            clamped=max(lo,min(hi,requested));byte=clamped*255//100
            assert lo<=clamped<=hi and lo*255//100<=byte<=hi*255//100 and byte>=prev
            prev=byte;count+=1
print(f'PASS {count} independent numeric range cases; {checks} source/XML checks')
