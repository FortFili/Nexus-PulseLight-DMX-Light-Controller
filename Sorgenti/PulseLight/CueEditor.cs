using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    void EditPreparedCue(){
        var plan=CurrentPlan();int index=cueList.SelectedIndex;
        if(auto||planCancellation!=null){MessageBox.Show("Ferma lo show e attendi la fine della composizione prima di correggere una scena.");return;}
        if(plan==null||index<0||index>=plan.Score.Cues.Count){MessageBox.Show("Seleziona una scena nella timeline pronta.");return;}
        var cue=plan.Score.Cues[index];var dialog=Desk("Correzione scena",530,590);
        var root=Ui.Stack(Ui.T("CUE EDITOR",21,"#B7A7FF",true),Ui.T($"Scena {index+1} · da {cue.Start:0.00} a {cue.End:0.00} s. Inserisci un istante all'interno della scena per dividerla; l'inizio originale sostituisce la scena intera. Le modifiche valgono per la timeline corrente in memoria.",12,"#AABBD4"));
        var time=Ui.Box(cue.Start.ToString("0.000",CultureInfo.InvariantCulture));var section=new ComboBox{ItemsSource=Enum.GetValues<MusicSection>().Where(x=>x!=MusicSection.Listening),SelectedItem=cue.Section};var look=new ComboBox{ItemsSource=Enum.GetValues<ConcertLook>(),SelectedItem=cue.Look};var a=Ui.Box(cue.ColorA);var b=Ui.Box(cue.ColorB);
        foreach(var element in new UIElement[]{Ui.T("Inizio in secondi (es. 32.5)",12),time,Ui.T("Sezione",12),section,Ui.T("Coreografia",12),look,Ui.T("Colori #RRGGBB",12),a,b})root.Children.Add(element);
        root.Children.Add(Ui.Btn("Ricompone da questo marker",()=>{try{if(!double.TryParse(time.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double t))throw new ArgumentException("Secondi non validi");if(currentTrackId!=plan.TrackId||auto||planCancellation!=null)throw new InvalidOperationException("Il brano o lo stato è cambiato");var revised=plan.Score.EditCue(index,t,(MusicSection)section.SelectedItem,(ConcertLook)look.SelectedItem,a.Text.Trim(),b.Text.Trim());var edited=plan.WithScore(revised);dialog.Close();RequestRebuild(false,edited);}catch(Exception e){MessageBox.Show(e.Message,"Cue editor");}},"#5340A6"));
        SetDesk(dialog,root);dialog.ShowDialog();
    }
}
