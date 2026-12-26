"""Read-only saved Wi-Fi list contract: firmware and WPF must agree.
This is source validation, NOT a compiled Windows build or physical ESP test.
"""
from pathlib import Path
R=Path(__file__).resolve().parents[1]
wire=(R/'NEXUS-FIRMWARE/firmware/common/wire.hpp').read_text(encoding='utf-8')
profiles=(R/'NEXUS-FIRMWARE/firmware/common/wifi_profiles.hpp').read_text(encoding='utf-8')
node=(R/'NEXUS-FIRMWARE/firmware/common/node.hpp').read_text(encoding='utf-8')
link=(R/'PulseLight/NexusLink.cs').read_text(encoding='utf-8')
ui=(R/'PulseLight/NexusDeviceSettingsDesk.cs').read_text(encoding='utf-8')
assert 'WIFI_LIST=20' in wire and 'WifiList=20' in link
assert 'if(h.op==WIFI_LIST)' in node and 'if(len!=0)return;' in node
assert 'if(h.session!=session || ip!=owner || port!=ownerPort) return;' in node
assert 'size_t encodeSsidList(' in profiles and 'out[used++]=uint8_t(n);' in profiles
assert 'memcpy(out+used,entries[i].ssid,n)' in profiles
assert 'entries[i].pass' not in profiles.split('size_t encodeSsidList(',1)[1].split('void remember',1)[0]
assert 'uint8_t buf[448]' in node and 'uint8_t names[352]' in node
assert 'ReadSavedNetworksAsync' in link and 'DecodeSavedNetworks' in link
assert 'CryptographicOperations.FixedTimeEquals' in link and 'seq==p.WifiQuery.Sequence' in link
assert 'password mai visibili' in ui and 'ReadSavedNetworksAsync' in ui
assert 'WiFi.mode(WIFI_STA)' in node and 'WiFi.mode(WIFI_AP_STA)' in (R/'NEXUS-FIRMWARE/firmware/common/provision.hpp').read_text(encoding='utf-8')
assert 'prefs.remove("wifilist")' not in node
print('PASS: authenticated read-only SSIDs, protocol guards, private passwords, no NVS erase')
