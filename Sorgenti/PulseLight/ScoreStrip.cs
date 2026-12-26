using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using PulseLight.Core;
namespace PulseLight;
sealed class ScoreStrip : FrameworkElement
{
    public Func<ConcertScore?>? GetScore {get;set;}
    public Func<double>? GetPosition {get;set;}
    public Func<AccentTrack?>? GetAccents {get;set;}
    public Func<BeatPulseTrack?>? GetPulses {get;set;}
    public Func<StrobeTrack?>? GetStrobes {get;set;}
    public Func<PulseSequence?>? GetPulse {get;set;}
    public Func<bool>? ShowChases {get;set;}
    public Func<bool>? ShowRhythm {get;set;}
    public Func<NexusCuePlan?>? GetNexus {get;set;}
    public Func<NexusCuePlan?>? GetNexusMobile {get;set;}
    internal static Brush SectionBrush(MusicSection s)=>Ui.B(s switch{MusicSection.Intro=>"#547BC2",MusicSection.Groove=>"#7562C7",MusicSection.Build=>"#D69A4C",MusicSection.Drop=>"#CD5CA7",MusicSection.Break=>"#459CAB",_=>"#46516B"});
    void Label(DrawingContext dc,string text,double x,double y,double size,string color){var t=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),size,Ui.B(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.DrawText(t,new Point(x,y));}
    readonly record struct LaneKey(ConcertScore Score,AccentTrack? Accents,BeatPulseTrack? Pulses,
        StrobeTrack? Strobes,PulseSequence? Pulse,bool Chases,bool Rhythm,NexusCuePlan? Kitchen,NexusCuePlan? Mobile,double Width,double Dpi);
    LaneKey? painted;
    DrawingGroup? timeline;
    protected override void OnRender(DrawingContext dc){base.OnRender(dc);double w=ActualWidth,h=ActualHeight;if(w<40||h<35)return;dc.DrawRoundedRectangle(Ui.B("#142136"),null,new Rect(0,0,w,h),7,7);var score=GetScore?.Invoke();
        if(score==null||!double.IsFinite(score.Duration)||score.Duration<=0){Label(dc,"CONCERT TIMELINE  /  PREPARA UN BRANO SCARICATO",9,11,11,"#AABBD4");return;}
        double x0=101,width=Math.Max(1,w-x0-12);double raw=GetPosition?.Invoke()??0;double pos=Math.Clamp(double.IsFinite(raw)?raw:0,0,score.Duration);var active=score.CueAt(pos);Label(dc,$"{active.Phrase+1:00}  {active.Look.ToString().ToUpperInvariant()}   ·   {TempoReadout.LocalBpm(score,pos):0} BPM locale",9,5,11,"#DCE5F8");
        var key=new LaneKey(score,GetAccents?.Invoke(),GetPulses?.Invoke(),GetStrobes?.Invoke(),
            GetPulse?.Invoke(),ShowChases?.Invoke()??false,ShowRhythm?.Invoke()??false,GetNexus?.Invoke(),GetNexusMobile?.Invoke(),width,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(timeline==null||painted!=key){
            var drawing=new DrawingGroup();
            using(var context=drawing.Open())DrawLanes(context,key,x0);
            drawing.Freeze();timeline=drawing;painted=key;
        }
        dc.DrawDrawing(timeline);
        double marker=x0+width*pos/score.Duration;dc.DrawLine(new Pen(Brushes.White,2),new Point(marker,21),new Point(marker,41));
    }
    void DrawLanes(DrawingContext dc,LaneKey key,double x0){
        var score=key.Score;double width=key.Width;
        foreach(var c in score.Cues){double x=x0+width*c.Start/score.Duration,cw=width*(c.End-c.Start)/score.Duration;if(cw>0)dc.DrawRectangle(SectionBrush(c.Section),null,new Rect(x,24,Math.Max(.5,cw-.6),13));}
        if(key.Accents is AccentTrack accents)foreach(var a in accents.Cues){double ax=x0+width*a.Time/score.Duration;var brush=Ui.B(a.Kind==AccentKind.Impact?"#FFD79A":a.Kind==AccentKind.PreDrop?"#F8BB6B":"#98E6DD");dc.DrawEllipse(brush,null,new Point(ax,20),2.6,2.6);}
        if(key.Pulses is BeatPulseTrack pulses)foreach(var a in pulses.Cues){double ax=x0+width*a.Time/score.Duration;dc.DrawLine(new Pen(Ui.B("#A99AFB"),1.2),new Point(ax,38),new Point(ax,43));}
        if(key.Strobes is StrobeTrack strobes)foreach(var a in strobes.Cues){double ax=x0+width*a.Start/score.Duration;dc.DrawRectangle(Ui.B("#F8BB6B"),null,new Rect(ax,46,Math.Max(1,width*(a.End-a.Start)/score.Duration),4));}
        if(key.Pulse is PulseSequence sequence){
            Label(dc,"DMX · FX",8,44,9,"#C5ADFF");
            Brush[] colors={Ui.B("#67D9EC"),Ui.B("#B391FF"),Ui.B("#F183BC"),Ui.B("#79D4A8")};
            var amber=Ui.B("#F8BB6B");
            double previous=-1;
            foreach(var step in sequence.Steps){
                double x=x0+width*step.Start/score.Duration;
                if(key.Rhythm&&step.Burst&&key.Strobes?.FreeBetween(step.Start-.16,step.Start+.34)==true)
                    dc.DrawRectangle(amber,null,new Rect(x,46,1.6,4));
                if(!key.Chases||x-previous<1)continue;
                double length=Math.Max(1,width*(step.End-step.Start)/score.Duration);
                dc.DrawRectangle(colors[(int)step.Motif%4],null,new Rect(x,52,length,step.Flash?6:3));
                previous=x;
            }
        }
        if(key.Kitchen is NexusCuePlan lane){
            Label(dc,"NEXUS · CH1–6",8,58,9,"#7CE0C1");
            Label(dc,"MOBILE · CH1",8,77,9,"#7CE0C1");
            Label(dc,"DROP · CH7*",8,96,9,"#D89CD3");
            // Dense 100-ms relay lanes can have thousands of cues. At timeline
            // scale, multiple events inside the same screen pixel are not
            // individually readable. Render at most one per pixel, but retain
            // every drop marker, to keep WPF responsive during live playback.
            var kitchenRegular=Ui.B("#408D9E");
            var kitchenDrop=Ui.B("#59CFA9");
            var mobileBrush=Ui.B("#72BCE4");
            var fogMarker=Ui.B("#D89CD3");
            double previousPixel=-100;
            foreach(var e in lane.Cues){
                double x=x0+width*e.Time/score.Duration;
                if(e.DropEntry)dc.DrawEllipse(fogMarker,null,new Point(x,103),3.2,3.2);
                if(x-previousPixel<.85)continue;
                previousPixel=x;
                double len=Math.Max(1.0,width*(e.End-e.Time)/score.Duration);
                if(e.Kitchen!=0)dc.DrawRectangle(e.Section==MusicSection.Drop?kitchenDrop:kitchenRegular,
                    null,new Rect(x,68,len,6));
            }
            // Mobile is a separate physical relay, often set to a different
            // speed: display its actual independent score, not kitchen timing.
            if(key.Mobile is NexusCuePlan mobileLane){
                double previousMobilePixel=-100;
                foreach(var e in mobileLane.Cues){
                    if(e.Mobile==0)continue;
                    double x=x0+width*e.Time/score.Duration;
                    if(x-previousMobilePixel<.85)continue;
                    previousMobilePixel=x;
                    double len=Math.Max(1.0,width*(e.End-e.Time)/score.Duration);
                    dc.DrawRectangle(mobileBrush,null,new Rect(x,85,len,5));
                }
            }
        }
    }
}
sealed partial class ConsoleWindow
{
    readonly ScoreStrip scoreStrip=new(){Height=111,Margin=new(0,3,0,5)};
    UIElement BuildScoreStrip(){scoreStrip.GetScore=()=>CurrentPlan()?.Score;scoreStrip.GetPosition=MusicPosition;
        scoreStrip.GetPulse=()=>CurrentPlan() is TrackPlan plan?performances[plan.TrackId].Sequence:null;
        scoreStrip.ShowChases=()=>show.Music.PulseChases;
        scoreStrip.ShowRhythm=()=>show.Music.PulseRhythmStrobe;
        scoreStrip.GetAccents=()=>CurrentPlan() is TrackPlan p?performances[p.TrackId].Accents:null;scoreStrip.GetPulses=()=>CurrentPlan() is TrackPlan q?performances[q.TrackId].Pulses:null;scoreStrip.GetNexus=()=>NexusPlan(CurrentPlan());scoreStrip.GetNexusMobile=()=>NexusPlanFor(CurrentPlan(),NexusNode.Mobile);scoreStrip.GetStrobes=()=>CurrentPlan() is TrackPlan r?performances[r.TrackId].StrobesFor(show.Music.StrobeExtendedDrops,show.Music.StrobeDropBursts,show.Music.StrobeTarget):null;var legend=new WrapPanel{Margin=new(0,0,0,4)};foreach(var entry in new[]{(MusicSection.Intro,"Intro"),(MusicSection.Groove,"Groove"),(MusicSection.Build,"Build"),(MusicSection.Drop,"Drop"),(MusicSection.Break,"Break")}){var mark=new Border{Width=9,Height=9,CornerRadius=new CornerRadius(2),Background=ScoreStrip.SectionBrush(entry.Item1),Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center};legend.Children.Add(mark);legend.Children.Add(Ui.T(entry.Item2,10,"#AABBD4"));}
 legend.Children.Add(Ui.T("  DMX · colori = cambi luce, ambra = strobo previsto. CH7* richiede consenso ESP.",10,"#B7A1B3"));
 return Ui.Stack(scoreStrip,legend);}
}
