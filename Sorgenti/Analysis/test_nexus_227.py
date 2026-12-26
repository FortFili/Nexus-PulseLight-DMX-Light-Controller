"""Source-contract regression for 2.2.7. Does NOT replace .NET or hardware tests."""
from pathlib import Path
import re
import xml.etree.ElementTree as ET


def package_version_consistent(project_file: Path) -> bool:
    """Check real SDK project metadata, rather than a stale version literal.

    The test remains valid for subsequent releases while requiring that the
    three .NET versions agree and that the 2.2.7 integration has not regressed.
    """
    root = ET.parse(project_file).getroot()
    def one(name: str) -> str:
        matches = root.findall(f"./PropertyGroup/{name}")
        return (matches[0].text or "").strip() if len(matches) == 1 else ""
    package = one("Version")
    match = re.fullmatch(r"(\d+)\.(\d+)\.(\d+)(?:-[A-Za-z0-9][A-Za-z0-9.-]*)?", package)
    if match is None:
        return False
    release = tuple(int(piece) for piece in match.groups())
    binary = ".".join(match.groups()) + ".0"
    return (
        release >= (2, 2, 7)
        and one("AssemblyVersion") == binary
        and one("FileVersion") == binary
        and (not root.findall("./PropertyGroup/PackageVersion") or one("PackageVersion") == package)
    )

r=Path(__file__).resolve().parents[1]
link=(r/'PulseLight/NexusLink.cs').read_text(encoding='utf-8')
regia=(r/'PulseLight/NexusIntegratedDesk.cs').read_text(encoding='utf-8')
settings=(r/'PulseLight/NexusSettingsDesk.cs').read_text(encoding='utf-8')
score=(r/'Core/NexusCuePlan.cs').read_text(encoding='utf-8')
live=(r/'Core/NexusLiveEffects.cs').read_text(encoding='utf-8')
firmware=(r/'NEXUS-FIRMWARE/firmware/common/safety.hpp').read_text(encoding='utf-8')
installer=(r/'COMPILA-E-INSTALLA-UNIFICATO.ps1').read_text(encoding='utf-8')
checks={
    'worker samples score after UI tick': 'timed.Plan.At(timed.Position+elapsed*timed.Rate)' in link and 'changed.WaitOne(12)' in link,
    'latency anchor monotonic': 'double at=Now()' in link and 'now-timed.At' in link,
    'score stale guard': 'elapsed<.65' in link and 'else desired=0' in link,
    'auto preserves live overrides': 'bridge.StopLiveEffects();' not in regia and 'heldOverride' in regia and 'SetTimedScores' in regia,
    'two separate score plans': 'NexusPlanFor(plan,NexusNode.Mobile)' in regia and 'kitchenScore' in regia,
    'per-device hardware limit': 'int hardwareGap=nexusLink!=null?NexusLink.EffectiveGap(nexusLink.Status(role)):NexusLink.KeysRecoveryMs' in regia,
    'per-device options': 'KitchenStepMs' in regia and 'MobileStepMs' in regia,
    'user-configured steps 100-2000': 'ka<100||ka>2000' in settings and 'mb<100||mb>2000' in settings,
    'hardware setting disarmed only': 'a.Armed||b.Armed' in settings and 'ApplyHardwareLimitsAsync' in settings,
    'confirmed readback': 'state?.Online==true' in settings and 'Math.Max(request,NexusLink.EffectiveGap(state))' in settings,
    'live effects independent': 'StartLiveEffect' in link and 'NexusLiveEffects.Kitchen' in link and 'NexusLiveEffects.Mobile' in link,
    'supported physical rate': 'gap >= 100 && gap <= 10000' in firmware,
    'automatic score supports 100ms': 'minimumHold<.10' in score,
    'slow beat fallback': 'Subdivide(anchor,phrase.End,minimumHold)' in score,
    'manual kitchen mask 0x3f': 'return (byte)(mask&0x3f)' in live,
    'mobile no extra': 'NexusPattern.Off=>0' in live and 'NexusPattern.All=>1' in live,
    'CH7 physically reserved': 'if (i==6) continue' in firmware,
    'safety tests still included in installer': 'NexusIntegrationTests\\NexusIntegrationTests.csproj' in installer,
    'saved pairing at startup': 'RestoreNexusConnection()' in (r/'PulseLight/ConsoleWindow.cs').read_text() and 'nexusLink?.Matches' in regia,
    'late state cannot revive a session': 'session!=p.Session' in link and 'seq>p.LastState' in link,
    'UDP errors stay inside receive loop': 'udp.Client.Poll(0,SelectMode.SelectRead)' in link and 'catch(SocketException){}' in link,
    'visible diagnostic is live': 'LiveText(nexusStatus)' in (r/'PulseLight/SystemSettingsDesk.cs').read_text(),
    'repeated drops and explicit flash': 'score.IsDropStart(phrase.Phrase)' in score and 'NexusPattern.FlashDrop,flashStep' in score,
    'a missing ESP may be rediscovered by hostname': 'GetHostAddressesAsync(name' in link and 'Transmit(p,Disc,sequence:seq,destination:p.Resolved)' in link,
    'hold key respects end and ESP gap': 'now<held.End' in link and 'Math.Max(step,EffectiveGap(p.Status))' in link,
    'coherent .NET package, assembly and file versions': package_version_consistent(r/'PulseLight/PulseLight.csproj'),
}
for label,ok in checks.items():
    assert ok,label
print(f'PASS: NEXUS 2.2.7+ integration source contract ({len(checks)} checks)')
print('NOTICE: neither WPF build nor physical relay timings have been measured by this script')
