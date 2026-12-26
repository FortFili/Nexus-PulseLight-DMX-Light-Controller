using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    readonly CheckBox accentEnabled=Toggle("Abilita accenti LED isolati (uscita PAR)",false);
    readonly CheckBox accentPre=Toggle("Pre-drop / preparazione",true),accentImpact=Toggle("Drop / impatto",true),accentPhrase=Toggle("Cambio frase / risposta",true),accentRelease=Toggle("Break / rilascio",true);
    readonly Slider accentStrength=new(){Minimum=0,Maximum=100,Value=40,TickFrequency=5,IsSnapToTickEnabled=true};
    readonly ComboBox accentColor=new(){ItemsSource=Enum.GetValues<AccentColor>(),SelectedItem=AccentColor.White};
    readonly ComboBox accentTarget=new(){ItemsSource=Enum.GetValues<AccentTarget>(),SelectedItem=AccentTarget.Spatial};
    readonly TextBlock accentReadout=Ui.T("ACCENT TRACK / OFF",12,"#F8BB6B",true);
    AccentOptions CurrentAccents()=>new(accentArmed&&show.Music.AccentPreferred,(int)accentStrength.Value,accentPre.IsChecked==true,accentImpact.IsChecked==true,accentPhrase.IsChecked==true,accentRelease.IsChecked==true,accentColor.SelectedItem is AccentColor c?c:AccentColor.White,accentTarget.SelectedItem is AccentTarget t?t:AccentTarget.Spatial,selected.ToArray());
    void DisarmAccents(){accentArmed=false;accentReadout.Text="ACCENT TRACK / OFF";}
    UIElement BuildAccentPanel(){
        var cfg=show.Music;accentEnabled.IsChecked=cfg.AccentPreferred;accentStrength.Value=cfg.AccentStrength;accentPre.IsChecked=cfg.AccentPre;accentImpact.IsChecked=cfg.AccentImpact;accentPhrase.IsChecked=cfg.AccentPhrase;accentRelease.IsChecked=cfg.AccentRelease;accentColor.SelectedItem=cfg.AccentColor;accentTarget.SelectedItem=cfg.AccentTarget;
        void Bind(CheckBox b,Action<bool> change){b.Checked+=(_,_)=>change(true);b.Unchecked+=(_,_)=>change(false);}
        Bind(accentEnabled,v=>{cfg.AccentPreferred=v;if(!v){DisarmAccents();UpdateSessionReadout();}});Bind(accentPre,v=>cfg.AccentPre=v);Bind(accentImpact,v=>cfg.AccentImpact=v);Bind(accentPhrase,v=>cfg.AccentPhrase=v);Bind(accentRelease,v=>cfg.AccentRelease=v);
        accentColor.SelectionChanged+=(_,_)=>{if(accentColor.SelectedItem is AccentColor c)cfg.AccentColor=c;};accentTarget.SelectionChanged+=(_,_)=>{if(accentTarget.SelectedItem is AccentTarget t)cfg.AccentTarget=t;};
        var strength=Ui.T($"Forza accento {cfg.AccentStrength}%",12);accentStrength.ValueChanged+=(_,_)=>{cfg.AccentStrength=(int)accentStrength.Value;strength.Text=$"Forza accento {cfg.AccentStrength}%";};
        return Ui.Card(Ui.Stack(Ui.T("03 / IMPACT LAB",15,"#F8BB6B",true),Ui.T("Cue preparati prima della musica. Accenti singoli con ingresso e uscita morbidi; non uno strobo ripetuto. Preferenza salvata; armo per sessione.",11,"#AABBD4"),accentReadout,accentEnabled,accentPre,accentImpact,accentPhrase,accentRelease,Ui.T("Destinazione (Selection = luci selezionate sul palco)",12),accentTarget,Ui.T("Colore accento",12),accentColor,strength,accentStrength,Ui.Btn("STOP ACCENTI",DisarmAccents,"#922C4B")),"#192336");
    }
    void UpdateAccentReadout(ConcertPlayback? performance,double pos){
        if(performance==null){accentReadout.Text="ACCENT TRACK / in attesa";return;}
        var cue=performance.Accents.At(pos);accentReadout.Text=$"{performance.Accents.Cues.Count} cue / {(accentArmed&&show.Music.AccentPreferred?(cue?.Kind.ToString()??"PRONTO"):"OFF")}";
    }
}
