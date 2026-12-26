using System.Windows;
using System.Windows.Controls;
using System.IO;
namespace PulseLight;
sealed partial class ConsoleWindow {
    void ShowAbout(){
        var dialog=new Window{Title="PulseLight • Informazioni",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=510,Height=440,Background=Ui.B("#121827"),Foreground=Ui.B("#F4F4FC"),ResizeMode=ResizeMode.NoResize};
        string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseLight");
        var content=Ui.Stack(Ui.T("PULSE LIGHT",30,"#B7A7FF",true),Ui.T("Studio "+ReleaseInfo.Version,18),Ui.T(ReleaseInfo.Credit,20,"#E9EAF4",true),Ui.T("© 2026 "+ReleaseInfo.Author,13,"#9AAAC4"),Ui.T("Base: "+ReleaseInfo.BaseVersion,13,"#9AAAC4"),Ui.T("Console di regia musicale e illuminazione DMX.\nIntegrazione Pulse Music e analisi audio.",14),Ui.T("Dati utente: "+data,12,"#AABBD4"),Ui.Btn("Apri cartella dati",()=>{try{Directory.CreateDirectory(data);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(data){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"PulseLight");}}),Ui.Btn("Chiudi",()=>dialog.Close(),"#5340A6"));
        content.Margin=new Thickness(24);dialog.Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();
    }
}
