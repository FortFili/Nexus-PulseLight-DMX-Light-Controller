using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PulseLight.Core;
namespace PulseLight;
sealed partial class ConsoleWindow
{
    ConcertScore? visualScore;
    string visualTrack="";
    AutoVisualDirector? visualDirector;
    EditorialScore? editorialView;
    int visualPhrase=-1;
    readonly TextBlock visualSummary=Ui.T("Prepara un brano nella sezione Musica",14,"#C7BAFF",true);
    readonly TextBlock visualReason=Ui.T("—",12,"#AABBD4");
    readonly TextBlock analysisReport=Ui.T("Analisi: —",12,"#AABBD4");
    readonly TextBlock beatInspector=Ui.T("Battiti · in attesa di una traccia",12,"#7FE7CA");
    readonly TextBlock selectedDrawing=Ui.T("Seleziona un marker per ispezionare la composizione",12,"#AABBD4");
    readonly Border visualA=new(){Height=24,CornerRadius=new(4),Margin=new(0,4,3,4)},visualB=new(){Height=24,CornerRadius=new(4),Margin=new(3,4,0,4)};
    readonly WrapPanel visualRig=new(){Margin=new(0,4,0,8)};
    readonly ListBox visualList=new(){Height=310,Background=Ui.B("#182233"),Foreground=Ui.B("#E9EAF4"),BorderThickness=new(0)};
    AutoVisualDirector VisualDirector(TrackPlan p){
        if(visualDirector==null||!ReferenceEquals(visualScore,p.Score)||visualTrack!=p.TrackId){visualDirector=AutoVisualDirector.Compose(p.Score,p.TrackId);visualScore=p.Score;visualTrack=p.TrackId;}
        return visualDirector;
    }
    void UpdateVisualDirector(TrackPlan? p,double pos){
        var score=p?.Storyboard;
        if(score==null){if(editorialView==null)return;editorialView=null;visualPhrase=-1;visualSummary.Text="Nessuna timeline pronta";analysisReport.Text="Analisi: —";visualReason.Text="Analizza il prossimo brano";visualList.ItemsSource=null;visualRig.Children.Clear();return;}
        if(!ReferenceEquals(editorialView,score)){
            editorialView=score;visualPhrase=-1;
            analysisReport.Text=$"Carattere musicale: {p!.Identity.Label} (stima)\n"+p.AnalysisStatus+"\n"+$"{score.Cues.Count} micro-scene · {score.Cues.Select(x=>x.Motif).Distinct().Count()} motivi · {score.Cues.Count(x=>x.Accent!=AccentDrawing.None)} accenti annotati";
            visualList.ItemsSource=score.Cues.Select(v=>$"{TimeSpan.FromSeconds(v.Start):mm\\:ss\\.ff} · {v.Section} · {v.Motif} / {v.Accent}").ToArray();
            if(score.Cues.Count>0){visualList.SelectedIndex=0;DrawEditorial(0);}
        }
        var cue=score.At(Math.Clamp(double.IsFinite(pos)?pos:0,0,Math.Max(0,score.Duration-.001)));
        if(p!=null&&p.Score.Beats.Count>0){
            double beatPos=p.Score.BeatPosition(Math.Max(0,pos));
            int beatIndex=p.Score.BeatIndex(Math.Max(0,pos));
            beatInspector.Text=$"Battito {Math.Max(0,beatIndex+1)}/{p.Score.Beats.Count} · fase {((beatPos%1+1)%1):P0} · {p.Score.Bpm:0} BPM · confidenza {p.Score.BeatConfidence:P0}"+
                (p.Score.BeatConfidence<.25?" · BASSA: verifica a orecchio":"");
        }
        if(cue==null||cue.Index==visualPhrase)return;visualPhrase=cue.Index;
        visualSummary.Text=$"{cue.Index+1}/{score.Cues.Count} · {cue.Section} / {cue.Motif}";
        visualReason.Text=$"{cue.Reason} · {cue.End-cue.Start:0.00} s · energia {cue.Energy:P0} · attacchi {cue.Onset:P0}";
        // Current marker is text only. The visual board remains a user-selected still image.
    }
    void DrawEditorial(int index){
        if(editorialView==null||index<0||index>=editorialView.Cues.Count)return;
        var v=editorialView.Cues[index];
        selectedDrawing.Text=$"{v.Start:0.00}–{v.End:0.00} s · {v.Palette.Name}\nTeste (bozzetto): {v.Heads} · Accento (notazione): {v.Accent}";
        visualA.Background=Ui.B(v.Palette.A);visualB.Background=Ui.B(v.Palette.B);
        visualRig.Children.Clear();var fixtures=show.Fixtures.OrderBy(f=>f.X).ThenBy(f=>f.Y).ThenBy(f=>f.Id).ToArray();
        int headIndex=0;
        for(int i=0;i<fixtures.Length;i++){
            var f=fixtures[i];bool other=v.Motif switch{EditorialMotif.Wash or EditorialMotif.Breath or EditorialMotif.Ensemble=>false,EditorialMotif.CenterOut or EditorialMotif.OutsideIn=>Math.Abs(i-(fixtures.Length-1)/2.0)>fixtures.Length/4.0,EditorialMotif.Answer or EditorialMotif.Diagonal=>i>=fixtures.Length/2,_=>i%2!=0};
            string mark=f.Moving?HeadGlyph(v.Heads,headIndex++):"●";
            var block=new Border{Width=64,Height=54,Margin=new(3),CornerRadius=new(5),Background=Ui.B(f.Role==FixtureRole.Disabled?"#293249":other?v.Palette.B:v.Palette.A),ToolTip=f.Name};
            block.Child=new TextBlock{Text=$"{mark}\n{f.Id}",TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Ui.B("#101624"),FontWeight=FontWeights.Bold,FontSize=14};visualRig.Children.Add(block);
        }
    }
    static string HeadGlyph(HeadDrawing h,int i)=>h switch{HeadDrawing.Fan=>i%2==0?"↖":"↗",HeadDrawing.Cross=>i%2==0?"↗":"↖",HeadDrawing.Mirror=>i%2==0?"←":"→",HeadDrawing.Orbit=>"◯",HeadDrawing.Sweep=>"↔",HeadDrawing.Diagonal=>"↗",HeadDrawing.Diverge=>i%2==0?"↙":"↘",_=>"↑"};
    readonly ComboBox songDirection=new(){MinHeight=32,ItemsSource=new[]{"Auto · segue la composizione","Solo composizione del brano","Gruppi e coppie","Contrasto alto"}};
    readonly TextBlock songDirectionInfo=Ui.T("",12,"#7FE7CA");
    string? directionTrack;
    void RefreshDirection(){
        var plan=CurrentPlan();
        if(plan?.TrackId==directionTrack&&songDirection.SelectedIndex>=0)return;
        directionTrack=plan?.TrackId;
        songDirection.IsEnabled=plan!=null;
        songDirection.SelectedIndex=(int)show.Music.DirectionFor(directionTrack??"");
        songDirectionInfo.Text=plan==null?"Prepara un brano per salvarne la regia":currentTrackTitle+" · "+plan.Identity.Label;
    }
    void SaveDirection(){
        if(directionTrack==null||CurrentPlan()?.TrackId!=directionTrack||songDirection.SelectedIndex<0){
            RefreshDirection();ShortcutNotice("Seleziona un brano preparato");return;
        }
        var saved=new Dictionary<string,SongDirection>(show.Music.SongDirections);
        if(songDirection.SelectedIndex==0)saved.Remove(directionTrack);
        else saved[directionTrack]=(SongDirection)songDirection.SelectedIndex;
        show.Music.SongDirections=saved;
        pulsePattern.SelectedIndex=0;
        pulseChases.IsChecked=true;
        PersistDirectorPreferences(true);
    }
    readonly ComboBox pulsePattern=new(){MinHeight=32,Margin=new(0,4,0,8)};
    UIElement BuildAutoVisualPage(){
        var available=Enum.GetValues<PulseMotif>();
        string[] labels=["Singolo","Rimbalzo","Specchio","Inseguimento inverso","Pari e dispari",
            "Tunnel","Cometa","Zigzag","Impatto","Respiro","Onda","Apertura progressiva","Marea",
            "Orbita","Duetti","Controrotazione","Scala","Salto","Lama","Frammenti",
            "Ventaglio dal centro","Iride dai bordi","Scia distanziata","Terna in corsa",
            "Pendolo sfumato","Increspatura","Incrocio","Eco a metà velocità"];
        pulsePattern.Items.Add("Auto · tipo di brano e intensità del drop");
        foreach(var motif in available)pulsePattern.Items.Add(labels[(int)motif]+"  /  "+motif);
        pulsePattern.SelectedIndex=show.Music.PulseOverride is PulseMotif chosen?Array.IndexOf(available,chosen)+1:0;
        pulsePattern.SelectionChanged+=(_,_)=>{
            int index=pulsePattern.SelectedIndex-1;
            show.Music.PulseOverride=index>=0?available[index]:null;
            if(index>=0)pulseChases.IsChecked=true;
            scoreStrip.InvalidateVisual();
        };
        var swatches=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};swatches.Children.Add(visualA);swatches.Children.Add(visualB);
        visualList.SelectionChanged+=(_,_)=>DrawEditorial(visualList.SelectedIndex);
        var inspection=new Expander{Header="Ispeziona composizione (facoltativo)",IsExpanded=false,Foreground=Ui.B("#AABBD4"),Content=Ui.Stack(visualList,Ui.Btn("Mostra marker corrente",()=>{if(editorialView!=null&&visualPhrase>=0&&visualPhrase<visualList.Items.Count){visualList.SelectedIndex=visualPhrase;visualList.ScrollIntoView(visualList.Items[visualPhrase]);}}),Ui.Card(Ui.Stack(selectedDrawing,swatches,visualRig),"#142136"))};
        return Scroll(Ui.Stack(Ui.T("REGIA AUTOMATICA / STUDIO",20,"#E7DCFF",true),Ui.Btn("Pulse · show completo",()=>ApplyPulseShow(),"#275C56"),
            Ui.T("PULSE · regia per questo brano",14,"#7FE7CA",true),songDirectionInfo,songDirection,
            Ui.Btn("Salva per questo brano e torna su Auto",SaveDirection,"#28584F"),
            Ui.T("La composizione mantiene i colori e i movimenti scelti per la canzone. I gruppi aggiungono coppie e onde. Lo strobo segue la propria traccia.",11,"#AABBD4"),
            Ui.T("Effetto PAR · Pulse e regia digitale",13,"#B7A7FF",true),pulsePattern,
            Ui.T("Auto varia gli effetti con il brano. Una scelta fissa mantiene il disegno a tempo. Lo strobo segue la propria traccia.",11,"#AABBD4"),
            Ui.Btn("Strobo e routing",()=>{OpenDesk("MusicSettings");if(strobeSettingsExpander!=null){strobeSettingsExpander.IsExpanded=true;strobeSettingsExpander.BringIntoView();}},"#5340A6"),
            Ui.T("Lo show completo attiva inseguimenti, flash e accenti a tempo. Abilita Strobo e Movimento nella barra Sessione per le rispettive uscite.",12),Ui.Card(Ui.Stack(visualSummary,visualReason,beatInspector,analysisReport),"#142136"),Ui.Btn("Apri Musica",()=>OpenDesk("Musica"),"#5340A6"),Ui.Btn("Impostazioni regia",()=>OpenDesk("MusicSettings")),inspection,Ui.Btn("Diagnostica teste · report offline",ShowHeadAudit,"#38516C")));
    }
}
