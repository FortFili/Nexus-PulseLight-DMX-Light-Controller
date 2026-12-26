using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly CheckBox pulseEnabled=Toggle("Abilita impulsi LED",false);
    readonly Slider pulseStrength=new(){Minimum=0,Maximum=100,Value=50,TickFrequency=5,IsSnapToTickEnabled=true};
    readonly ComboBox pulseTarget=new(){ItemsSource=Enum.GetValues<PulseTarget>(),SelectedItem=PulseTarget.AllLed};
    readonly TextBlock pulseReadout=Ui.T("PULSE TRACK / OFF",12,"#A99AFB",true);
    BeatPulseOptions CurrentPulses()=>new(pulseArmed&&show.Music.PulsePreferred,(int)pulseStrength.Value,pulseTarget.SelectedItem is PulseTarget t?t:PulseTarget.AllLed,selected.ToArray());
    void DisarmPulses(){pulseArmed=false;pulseReadout.Text="PULSE TRACK / OFF";}
    UIElement BuildPulsePanel(){
        var cfg=show.Music;pulseEnabled.IsChecked=cfg.PulsePreferred;pulseStrength.Value=cfg.PulseStrength;pulseTarget.SelectedItem=cfg.PulseTarget;
        pulseEnabled.Checked+=(_,_)=>cfg.PulsePreferred=true;pulseEnabled.Unchecked+=(_,_)=>{cfg.PulsePreferred=false;DisarmPulses();UpdateSessionReadout();};
        pulseTarget.SelectionChanged+=(_,_)=>{if(pulseTarget.SelectedItem is PulseTarget t)cfg.PulseTarget=t;};
        var strength=Ui.T($"Profondità effetto {cfg.PulseStrength}%",12);pulseStrength.ValueChanged+=(_,_)=>{cfg.PulseStrength=(int)pulseStrength.Value;strength.Text=$"Profondità effetto {cfg.PulseStrength}%";};
        return Ui.Card(Ui.Stack(Ui.T("04 / BEAT PULSE",15,"#A99AFB",true),Ui.T("Impulsi dimmer lenti, distribuiti tra i dispositivi durante build-up e drop. Non usa lo strobo hardware. Preferenza salvata; armo per sessione.",11,"#AABBD4"),pulseReadout,pulseEnabled,Ui.T("Destinazione: tutte le luci LED, PAR, teste o selezione",12),pulseTarget,strength,pulseStrength,Ui.Btn("STOP IMPULSI",DisarmPulses,"#922C4B")),"#192336");
    }
    void UpdatePulseReadout(ConcertPlayback? performance,double pos){
        if(performance==null){pulseReadout.Text="PULSE TRACK / in attesa";return;}
        var cue=performance.Pulses.At(pos);
        pulseReadout.Text=$"{performance.Pulses.Cues.Count} cue / {(pulseArmed&&show.Music.PulsePreferred&&auto&&scorePlaying&&!blackout?(cue?.Section.ToString()??"PRONTO"):"OFF")}";
    }
}
