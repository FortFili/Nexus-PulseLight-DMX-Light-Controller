using System;
using System.IO;
using PulseLight.Core;
using System.Windows;
using System.Windows.Threading;

namespace PulseLight;

// Windows-only smoke test. It does not open serial ports, arm DMX, or connect ESP32.
sealed partial class ConsoleWindow {
    // Exercise shortcut dispatch, manual stop, CH5 and pause in an isolated virtual rig.
    // No serial or network driver may exist while these commands are exercised.
    void SmokeDesk(){
        if(Environment.GetEnvironmentVariable("PULSELIGHT_UI_SMOKE")!="1"||output!=null||nexusLink!=null)
            throw new InvalidOperationException("Hardware test refused");
        var original=show;
        bool oldBlackout=blackout;
        try{
            show=PulseLight.Core.Show.Default();blackout=false;
            var cfg=show.Music;
            cfg.StrobePreferred=true;cfg.StrobeSpeed=31;cfg.StrobeHeadSpeed=87;
            void Bind(string value)=>ShortcutMap.Assign(show,"Z",null,new FxShortcut{Kind=ShortcutKind.Nexus,Target=value});
            Bind("DMX_PULSE");
            DispatchShortcut("Z",true);
            if(ManualStrobeActive())throw new InvalidOperationException("Shutter active without consent");
            strobeArmed=true;
            DispatchShortcut("Z",true);
            var par=DesiredFrame();
            if(par[5]!=31||par[125]!=31||par[65]!=0||par[85]!=0)
                throw new InvalidOperationException("PAR shortcut or head consent failed");
            Bind("DMX_RELEASE");DispatchShortcut("Z",true);
            if(DesiredFrame()[5]!=0||!strobeArmed)throw new InvalidOperationException("Manual stop failed");
            cfg.StrobeHeadsConfirmed=true;
            Bind("DMX_HEADS");DispatchShortcut("Z",true);
            var heads=DesiredFrame();
            if(heads[5]!=0||heads[65]!=87||heads[85]!=87||heads[70]!=0||heads[90]!=0)
                throw new InvalidOperationException("Head shortcut or channel isolation failed");
            auto=true;currentTrackId="virtual";pulsePaused=true;
            transport.Observe("paused",currentTrackId,true,ClockSeconds(),1,1);
            HoldScore("verifica pausa");
            if(!bridgeAtmosphere||ManualStrobeActive()||StrobeCommands().Count!=0)
                throw new InvalidOperationException("Pause did not enter Atmosfera");
            pulsePaused=false;BeginResume();
            if(PauseAtmosphereActive()||bridgeActive)throw new InvalidOperationException("Resume failed");
        }finally{
            DisarmStrobe();ResetBridge();auto=false;currentTrackId="";pulsePaused=false;
            transport.Reset();show=original;blackout=oldBlackout;
        }
    }

    internal void ScheduleUiSmoke() {
        Loaded += (_, _) => {
            Dispatcher.BeginInvoke(new Action(() => {
                int exit = 0;
                string message = "OK";
                string dir = AppContext.BaseDirectory;
                string trace = System.IO.Path.Combine(dir, "UI-SMOKE.trace.log");
                void Trace(string what) {
                    try { File.AppendAllText(trace, DateTimeOffset.UtcNow.ToString("O") + " " + what + Environment.NewLine); }
                    catch { }
                }
                try {
                    Trace("Checking unarmed state");
                    if (nexusLink != null || output != null)
                        throw new InvalidOperationException("Smoke mode must not open physical outputs");
                    show.Validate();
                    Trace("Checking virtual DMX key, manual stop, head CH5 and paused transport");
                    SmokeDesk();
                    Trace("Virtual desk passed");
                    Trace("Rendering stage");
                    RenderStage();
                    if (dmxStageItems.Count != 7 || nexusStageItems.Count != 5)
                        throw new InvalidOperationException("Stage incomplete: expected 7 DMX and 5 NEXUS objects. Found " +
                            dmxStageItems.Count + " DMX and " + nexusStageItems.Count + " NEXUS.");
                    foreach (string section in new[] { "NEXUS · Rete", "NEXUS · Wi-Fi", "NEXUS · Schede", "NEXUS · Sicurezza", "NEXUS · OTA",
                             "DMX · Patch", "NEXUS · Fumo",
                             "Musica · Pulse Music", "NEXUS · Rete", "Musica · Regia" }) {
                        Trace("Open settings: " + section);
                        // OpenSystemSettings has a dedicated nonmodal verification path
                        // in smoke mode. No nested dispatcher pumping or queued Close().
                        OpenSystemSettings(section);
                        if (systemSettingsWindow != null)
                            throw new InvalidOperationException("Settings did not close: " + section);
                        Trace("Settings passed: " + section);
                    }
                    RenderStage();
                    if (stage.Children.Count < 12)
                        throw new InvalidOperationException("DMX/NEXUS preview incomplete after reopening settings");
                    Trace("UI smoke OK");
                } catch (Exception ex) {
                    exit = 1; message = ex.ToString();
                    Trace("UI smoke FAILED: " + ex);
                } finally {
                    try { File.WriteAllText(System.IO.Path.Combine(dir,"UI-SMOKE.log"),message); }
                    catch { exit = 1; }
                    try { Close(); } catch (Exception ex) { exit = 1; Trace("Close failed: " + ex); }
                    Application.Current.Shutdown(exit);
                }
            }), DispatcherPriority.ApplicationIdle);
        };
    }
}
