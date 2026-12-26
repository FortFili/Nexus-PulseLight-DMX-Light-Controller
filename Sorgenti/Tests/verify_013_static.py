from pathlib import Path
r=Path(__file__).resolve().parents[1]
light=(r/"Core/Lighting.cs").read_text()
laser=(r/"Core/LaserPreview.cs").read_text()
prog=(r/"PulseLight/Program.cs").read_text()
desk=(r/"PulseLight/LaserDesk.cs").read_text()
# Il frame base resta a CH10=0; il valore fisico viene scritto solo da LaserChannel.Apply.
assert "data[a+9]=DisabledLaserOutput.Instance.SafeChannelValue" in light
assert "public bool IsEnabled=>false" in laser
assert "public const int Offset=9; // CH10" in laser
assert "public sealed class DmxLaserOutput" in laser and "public bool IsEnabled{get;private set;}" in laser
assert "(byte)Math.Clamp((int)Math.Round(level*255.0),0,255)" in laser
# Abilitazione esplicita, mai attiva di default e spenta al Disarm.
assert 'Toggle("Armo laser fisico (CH10 UKING)",false)' in desk
assert "DISCLAIMER" in desk and "classe 1, 5 mW" in desk
assert "bridgeResume<0" in desk and "performances[p!.TrackId]" in desk
assert "public static class LaserScene" in laser and "public static double Target(" in laser
playback=(r/"Core/ConcertPlayback.cs").read_text()
assert "LaserScene.Target(" in playback and "public double LaserAt(" in playback  # il laser e' un canale della scena compilata
assert "DisarmLaser" not in prog  # armo di sessione, nessun aggancio su Disarm
assert "WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false))" in prog
assert "WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false,cmds))" in prog
assert "WithLaser(DmxUniverse.Frame(show.Fixtures,blackout,false,StrobeCommands()))" in prog
# Il frame di blackout/stop non passa da WithLaser.
assert "d.Stop(DmxUniverse.Frame(show.Fixtures,true,false))" in prog
assert "VisualPreview=laserPreview.Copy()" in prog
assert "RestoreVisualPreview(s.VisualPreview)" in (r/"PulseLight/PerformanceDesk.cs").read_text()
print("PASS: static source checks")
