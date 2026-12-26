#!/usr/bin/env python3
"""Static source contract for the NXL2 verification/heartbeat regression.
This does not replace the compiled NexusLinkRecovery C# simulation or ESP hardware tests.
"""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
link=(root/'PulseLight/NexusLink.cs').read_text(encoding='utf-8')
recovery=(root/'NexusIntegrationTests/NexusLinkRecovery.cs').read_text(encoding='utf-8')
ui=(root/'PulseLight/NexusIntegratedDesk.cs').read_text(encoding='utf-8')
start=link.index('if(p.Status.Presence==NexusPresence.Verifying)')
end=link.index('if(!p.Status.Online)', start)
section=link[start:end]
checks={
    'verification keeps authenticated PING': 'Transmit(p,Ping)' in section,
    'verification explicitly fails dark': 'p.Desired=p.Extra=0' in section,
    'verification sends KEYS zero': 'Transmit(p,Keys,[0])' in section,
    'verification sends SET zero when KEYS disabled': 'Transmit(p,Set,[0])' in section,
    'verification stops smoke separately': 'Transmit(p,FogStop)' in section,
    'verification does not disarm': 'Transmit(p,Off)' not in section and 'BeginDisarm' not in section,
    'verification still requests status': 'Transmit(p,Open)' in section,
    'unexpected remote disarm cancels authorization': 'p.OutputAuthorized=false;p.Desired=p.Extra=0' in link,
    'unexpected remote disarm has persistent diagnostics': 'disarmato senza richiesta' in link,
    'telemetry timeout has diagnostics': 'Telemetria assente per' in link,
    'UI displays timeout reason': 'CUCINA: TELEMETRIA SCADUTA' in ui,
    'C# test checks heartbeat in verification': 'verifying peer must continue the lease heartbeat' in recovery,
    'C# test checks safe-dark on verification': 'armed VERIFY must PING, fail dark and preserve arm' in recovery,
    'C# test checks unsolicited disarm': 'unexpected remote disarm must cancel old authorization' in recovery,
}
for label,ok in checks.items():
    if not ok: raise AssertionError(label)
print('PASS: %d NXL2 link contracts (static; C# executable tests remain mandatory)'%len(checks))
