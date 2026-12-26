"""Static regression for startup WPF logical parent bug; smoke-ui is still mandatory on Windows."""
from pathlib import Path
import re
src=Path(__file__).resolve().parents[1]/"PulseLight"/"SessionDesk.cs"
code=src.read_text(encoding="utf-8-sig")
assert re.search(r"readonly\s+TextBlock\s+sessionHeaderReadout\s*=\s*Ui\.T\(", code), "Separate expander header required"
assert re.search(r"readonly\s+TextBlock\s+sessionReadout\s*=\s*Ui\.T\(", code), "Session readout required"
assert "Ui.Stack(sessionReadout,bar)" in code, "Body must retain detailed status"
assert re.search(r"Header\s*=\s*sessionHeaderReadout\s*,\s*Content\s*=\s*card",code), "Expander header cannot share the same TextBlock with its content"
assert "Header=sessionReadout" not in code, "Double parenting would crash the WPF window"
assert "sessionHeaderReadout.Text=sessionReadout.Text;" in code, "Header must reflect updated arming state"
print("PASS: WPF session header and body are distinct, synchronized controls")
