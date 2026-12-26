"""Source/firmware regression for AP visibility vs LAN connectivity.

This test only validates the intended wiring, not a physical Wi-Fi link or WPF rendering.
"""
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
service = (ROOT / 'PulseLight/NexusDeviceService.cs').read_text(encoding='utf-8')
settings = (ROOT / 'PulseLight/NexusDeviceSettingsDesk.cs').read_text(encoding='utf-8')
link = (ROOT / 'PulseLight/NexusLink.cs').read_text(encoding='utf-8')
node = (ROOT / 'NEXUS-FIRMWARE/firmware/common/node.hpp').read_text(encoding='utf-8')
provision = (ROOT / 'NEXUS-FIRMWARE/firmware/common/provision.hpp').read_text(encoding='utf-8')

# Normal network operation uses station-only mode. AP is a distinct setup flow.
assert 'WiFi.mode(WIFI_STA)' in node
assert 'WiFi.mode(WIFI_AP_STA)' in provision
assert 'if(haveSaved && !forceSetup)' in node
assert 'if(!profiles.count' in node
# In firmware the remote setup request disarms first and never deletes credentials.
assert 'case RESETCREDS:' in node
assert 'prefs.putBool("wifiSetup",true)' in node
assert 'prefs.remove("wifilist")' not in node
assert 'RequestSetupAsync' in link and 'DisarmAsync' in link
assert 'link.DisarmAsync(target)' in settings
assert 'link.RequestSetupAsync(target)' in settings
assert 'if(auto||scorePlaying)' in settings
assert 'MessageBoxButton.YesNo' in settings
assert 'link.Status(target).Armed' in settings
# UI distinguishes AP provisioning, authenticated LAN status, available SSIDs and saved profiles.
for phrase in ('ONLINE sulla rete locale','if(!state.Online)return DescribePeer(label,state)',
               'Reti già salvate','access point DI CONFIGURAZIONE',
               'Scansiona reti dal NEXUS AP','root.Unloaded+=','refreshTimer.Start()'):
    assert phrase in settings, phrase
assert 'api/networks' in service and 'await Task.Delay(850,cancel)' in service
assert 'return Array.Empty<string>();' in service
assert 'NexusDeviceService.ProvisionAsync' in settings
# Firmware never embedded with user-supplied secrets in this update.
assert 'NX_SETUP_KEY' in provision
print('PASS: LAN vs AP status, safe setup flow, scan wait and firmware interface')
