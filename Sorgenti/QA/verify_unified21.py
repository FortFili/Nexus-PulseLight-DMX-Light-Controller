"""Static source audit only; MUST NOT be described as a Windows WPF build.
Run: py -3.12 QA/verify_unified21.py
"""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
errors=[]
checks=0

def check(test, why):
    global checks
    checks += 1
    if not test: errors.append(why)


def remove_csharp_strings_and_comments(source):
    out=[]
    state='code'; i=0
    while i<len(source):
        c=source[i]; n=source[i+1] if i+1<len(source) else ''
        if state=='code':
            if c=='/' and n=='/': state='line';i+=2;out.extend('  ');continue
            if c=='/' and n=='*': state='block';i+=2;out.extend('  ');continue
            if c=='"': state='string';out.append(' ');i+=1;continue
            if c=="'": state='char';out.append(' ');i+=1;continue
            out.append(c);i+=1;continue
        if state=='line':
            if c=='\n':state='code';out.append('\n')
            else:out.append(' ')
            i+=1;continue
        if state=='block':
            if c=='*' and n=='/':state='code';out.extend('  ');i+=2;continue
            out.append('\n' if c=='\n' else ' ');i+=1;continue
        if state in ('string','char'):
            if c=='\\':out.extend('  ');i+=2;continue
            if (state=='string' and c=='"') or (state=='char' and c=="'"):state='code'
            out.append('\n' if c=='\n' else ' ');i+=1;continue
    return ''.join(out)

for file in sorted([*(ROOT/'PulseLight').glob('*.cs'),*(ROOT/'Core').glob('*.cs'),*(ROOT/'NexusIntegrationTests').glob('*.cs')]):
    text=file.read_text(encoding='utf-8-sig')
    stripped=remove_csharp_strings_and_comments(text)
    for a,b in [('(',')'),('[',']'),('{','}')]:
        stack=[]
        for c in stripped:
            if c==a:stack.append(c)
            elif c==b:
                if not stack:errors.append(f'{file.name}: unexpected {b}');break
                stack.pop()
        check(not stack, f'{file.name}: unclosed {a} count {len(stack)}')

for name in ['Core/Core.csproj','PulseLight/PulseLight.csproj','NexusIntegrationTests/NexusIntegrationTests.csproj']:
    try:ET.parse(ROOT/name);check(True, f'{name} XML')
    except ET.ParseError as ex:check(False, f'{name}: {ex}')

read=lambda path:(ROOT/path).read_text(encoding='utf-8-sig')
model=read('Core/Model.cs')
stage=read('PulseLight/StageController.cs')
nexus=read('PulseLight/NexusIntegratedDesk.cs')
nexusStage=read('PulseLight/NexusStageDesk.cs')
nexusSettings=read('PulseLight/NexusSettingsDesk.cs')
nexusTrack=read('PulseLight/NexusTrackDesk.cs')
settings=read('PulseLight/SystemSettingsDesk.cs')
link=read('PulseLight/NexusLink.cs')
nav=read('PulseLight/WorkspaceNavigation.cs')
ui=read('PulseLight/ConsoleWindow.cs')
script=read('COMPILA-E-INSTALLA-UNIFICATO.ps1')
checks_list=[
 ('NexusStageLayout.Validate(this)' in model,'show layout validation missing'),
 ('NexusStageLayout.Defaults()' in model,'default show geometry missing'),
 ('NexusStageLayout.Filter(show,kitchen,mobile)' in nexus,'per-device scene participation missing'),
 ('if(auto&&scorePlaying' in nexus,'regia participation should not affect manual mode'),
 ('MoveNexusStage(e.GetPosition(stage))' in stage,'unified stage drag handler missing'),
 ('stage.CaptureMouse()' in nexusStage,'drag capture missing'),
 ('if(changed)SaveNow()' in stage,'layout not saved on release'),
 ('ShowNexusInspector' in nexusStage,'NEXUS inspector missing'),
 ('ResetNexusLayout' in nexusStage,'restore layout missing'),
 ('OpenSystemSettings("NEXUS / ESP32")' in nexusStage,'NEXUS settings not accessible'),
 ('dialog.ShowDialog();' in settings,'dedicated configuration window missing'),
 ('pulse.Children.Remove(pulseAddress)' in settings,'Pulse Music widget settings reopening would fail'),
 ('"PulseLight / DMX"' in settings and '"NEXUS / ESP32"' in settings,'separate settings missing'),
 ('0x3f' in link and '(mobile&1)' in link,'relay command masking missing'),
 ('StopFog' in nexus and 'nexusOperatorFogConsent' in nexus,'fog safety consent missing'),
 ('ShowSection("DMX · Patch")' in settings and 'pages["DMX · Patch"]' in settings,'DMX patch category cannot be opened'),
 ('"DISPOSITIVI DMX  /  Panoramica e selezione"' in ui,'fixture strip is not collapsible'),
 ('"⚙  Impostazioni"' in ui,'main settings button missing'),
 ('${name}:' in script,'Windows PowerShell 5.1 variable name regression'),
 ('BUILD-UNIFICATO.log' in script,'build log missing'),
]
for ok,why in checks_list:check(ok,why)

print(f'Static checks performed: {checks}')
if errors:
    for err in errors:print('FAIL:',err)
    raise SystemExit(1)
print('PASS: basic C# delimiter audit, XML projects and source integration invariants.')
print('NOTE: this is NOT a .NET compile or a physical-device/Windows GUI test.')
