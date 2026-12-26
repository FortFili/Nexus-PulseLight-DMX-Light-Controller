"""Release packaging and R5 preservation checks. No C# execution or hardware output."""
from pathlib import Path
import hashlib, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
# Intentionally changed relative to the uploaded R5; the historical manifest stays immutable.
CHANGED={'AVVIA-PULSELIGHT.ps1','COMPILA-0293.ps1','PulseLight/ConsoleWindow.cs',
         'PulseLight/Program.cs','PulseLight/PulseLight.csproj','PulseLight/Splash.cs',
         'PulseLight/WorkspaceNavigation.cs','Tests/verify_live_control_r3.py','Tests/verify_queue_stage_r3.py',
         'PulseLight/MusicDesk.cs','PulseLight/PlayerConnection.cs','PulseLight/LivePlayback.cs',
         'PulseLight/AutoVisualDesk.cs','PulseLight/ScoreStrip.cs','Tests/Program.cs'}
def text(name): return (root/name).read_text(encoding='utf-8-sig')
def verify_base():
    n=0
    for line in text('SHA256SUMS-R5.txt').splitlines():
        sha,name=line.split('  ',1)
        if name in CHANGED: continue
        assert hashlib.sha256((root/name).read_bytes()).hexdigest()==sha,name
        n+=1
    return n
if __name__=='__main__':
    print(f'PASS {verify_base()} original R5 files unchanged; explicit release exceptions only')
    for p in [*root.rglob('*.csproj'),*root.rglob('*.xaml')]: ET.parse(p)
    project=ET.parse(root/'PulseLight/PulseLight.csproj').getroot()
    assert project.findtext('PropertyGroup/Version')=='1.1.0'
    assert project.findtext('PropertyGroup/Company')=='ChristianMesiano'
    assert project.findtext('PropertyGroup/Authors')=='ChristianMesiano'
    assert project.find('ItemGroup/Content').attrib['CopyToPublishDirectory']=='PreserveNewest'
    assert 'ReleaseInfo.Author' in text('PulseLight/Splash.cs')
    assert 'ReleaseInfo.WindowTitle' in text('PulseLight/ConsoleWindow.cs')
    assert 'ShowAbout' in text('PulseLight/WorkspaceNavigation.cs')
    assert 'ChristianMesiano' in text('PulseLight/ReleaseInfo.cs')
    iss=text('Installer/PulseLight.iss')
    assert 'AppMutex=PulseLight.Studio' in iss and '"PulseLight.Studio"' in text('PulseLight/Program.cs')
    assert 'DefaultDirName={localappdata}\\Programs\\PulseLight Studio' in iss
    assert '[UninstallDelete]' not in iss and '[InstallDelete]' not in iss
    assert 'PrivilegesRequired=lowest' in iss and 'OutputBaseFilename=PulseLight-Setup-1.1.0-x64' in iss
    assert 'ChristianMesiano' in iss and '#define MyAppVersion "1.1.0"' in iss
    script=text('CREA-INSTALLER.ps1')
    assert script.index("@('run','--project'")<script.index("@('publish'")<script.index('Invoke-Checked -Exe $iscc')
    assert "'--self-contained','true'" in script and 'Get-FileHash' in script
    assert all(n in script for n in ('Tests\\Tests.csproj','ChoreoTests\\ChoreoTests.csproj','StudioTests\\StudioTests.csproj'))
    print('PASS project XML, release identity, source-preserving installer layout, blocking build/test wiring')
