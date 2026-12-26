"""Static source/firmware contract regression, not a Windows or hardware test."""
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
service=(ROOT/'PulseLight/NexusDeviceService.cs').read_text(encoding='utf-8')
link=(ROOT/'PulseLight/NexusLink.cs').read_text(encoding='utf-8')
settings=(ROOT/'PulseLight/NexusDeviceSettingsDesk.cs').read_text(encoding='utf-8')
nav=(ROOT/'PulseLight/SystemSettingsDesk.cs').read_text(encoding='utf-8')
node=(ROOT/'NEXUS-FIRMWARE/firmware/common/node.hpp').read_text(encoding='utf-8')
prov=(ROOT/'NEXUS-FIRMWARE/firmware/common/provision.hpp').read_text(encoding='utf-8')
for endpoint in ('api/info','api/networks','api/wifi','api/status'):
    assert endpoint in service and '/'+endpoint in prov, endpoint
for name in ('NXP1','setup'):
    assert name in service or (name=='NXP1' and "(byte)'N'" in service),name
for field in ('NEXUS · Wi-Fi','NEXUS · Schede','NEXUS · OTA'):
    assert field in nav,field
for item in ('RequestSetupAsync','RequestCalibrationAsync','RequestOtaWindowAsync','ApplyHardwareLimitsAsync','DisarmAsync'):
    assert item in link,item
for item in ('ScanAsync','ProvisionAsync','UploadOtaAsync','AccessPointName'):
    assert item in service,item
for opcode in ('case RESETCREDS:', 'case OTAWINDOW:', 'case CALIBRATE:', 'case CONFIG:'):
    assert opcode in node,opcode
assert '0x3f' in link and '0x80' in link and 'FogHold' in link
assert 'Never allow a fog configuration to silently flip relay polarity.' in link
assert 'ValidNexusPairingFile' in (ROOT/'PulseLight/NexusSettingsDesk.cs').read_text(encoding='utf-8')
assert 'Firmware compilato con chiavi di un altro abbinamento' in service
assert 'NexusDeviceService.ScanAsync' in settings
assert 'NexusDeviceService.ProvisionAsync' in settings
assert 'nexusLink!.RequestOtaWindowAsync' in settings
assert (ROOT/'PulseLight/UiSmoke.cs').read_text(encoding='utf-8').count('NEXUS · Wi-Fi')==1
print('PASS: NEXUS service contract (source/firmware) and all device settings pages')
