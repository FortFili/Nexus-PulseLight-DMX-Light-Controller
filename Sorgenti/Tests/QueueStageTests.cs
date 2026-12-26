using PulseLight.Core;

static class QueueStageTests
{
    public static void Run(Action<bool,string> check,ConcertScore score)
    {
        check(PreparationPolicy.CanAnalyze(true,"DOWNLOADED")&&PreparationPolicy.CanAnalyze(true,"UNKNOWN")&&PreparationPolicy.CanAnalyze(true,null),"R3 available and unknown authorized probe");
        check(new[]{"QUEUED","DOWNLOADING","BLOCKED","FAILED","UNSUPPORTED","NOT_DOWNLOADED"}.All(x=>!PreparationPolicy.CanAnalyze(true,x)),"R3 no duplicate or blocked analysis");
        check(PreparationPolicy.Selector(true,"current")=="queued"&&PreparationPolicy.Selector(true,"next")=="queued"&&PreparationPolicy.Selector(false,"next")=="next","R3 stable ID transfer and legacy fallback");
        check(Enumerable.Range(1,8).Select(PreparationPolicy.RetrySeconds).SequenceEqual(new[]{5,10,20,40,80,120,120,120}),"R3 bounded retry schedule");
        check(PreparationPolicy.DurationMatches(30,0)&&PreparationPolicy.DurationMatches(30,32)&&!PreparationPolicy.DurationMatches(30,60)&&!PreparationPolicy.DurationMatches(0,0)&&!PreparationPolicy.DurationMatches(double.NaN,30),"R3 duration unknown and mismatched");
        check(Math.Abs(PreparationPolicy.ClockCompensation(.02,1)-.01)<1e-8&&PreparationPolicy.ClockCompensation(2,1)==.05&&PreparationPolicy.ClockCompensation(.03,0)==0,"R3 capped clock correction");
        var rig=Show.Default();rig.Music.Theme=ColorTheme.Adaptive;rig.Music.DropColorLayouts=true;rig.Music.StageHarmony=true;rig.Music.SpatialDirector=true;rig.Music.CinematicLayers=true;rig.Music.IndependentHeadPalette=true;
        foreach(var f in rig.Fixtures){f.Role=FixtureRole.Independent;f.Zone=ZonePattern.Auto;f.Intensity=42;f.SetColor("#112233");}
        var pars=rig.Fixtures.Where(f=>!f.Moving).ToArray();var heads=rig.Fixtures.Where(f=>f.Moving).ToArray();
        var cue=score.Cues.First(c=>c.Section==MusicSection.Drop);var theme=new ThemeCue(cue.Phrase,cue.Start,cue.End,ColorTheme.RedWhite);
        var drive=new DriveProfile(cue.Phrase,cue.Start,cue.End,DriveKind.BassDriven,.8,.8,.1,.2);
        check(Enum.GetValues<DriveKind>().SelectMany(k=>Enumerable.Range(0,10).Select(i=>DropColorPlan.Select(k,i,0))).Distinct().Count()==6,"R3 six color arrangements");
        var before=rig.Fixtures.Select(f=>(f.Intensity,f.Pan,f.Tilt,f.Ring,f.MoveSpeed)).ToArray();
        DropColorPlan.Render(cue,theme,drive,pars,heads,rig.Music,1,0);
        check(rig.Fixtures.Select(f=>(f.Intensity,f.Pan,f.Tilt,f.Ring,f.MoveSpeed)).SequenceEqual(before),"R3 new layouts do not change dimmer, motion, ring or speed");
        check(rig.Fixtures.All(f=>f.Color is "#FF0000" or "#FFFFFF" || f.Moving&&f.Color=="#000000"&&f.White==255),"R3 exact shared theme colors");
        pars[0].Role=FixtureRole.Bass;pars[0].SetColor("#123456");rig.Music.DropColorLayouts=true;
        DropColorPlan.Render(cue,theme,drive,pars,heads,rig.Music,2,0);
        check(pars[0].Color=="#123456","R3 explicit fixture role is preserved");
        rig.Music.Theme=ColorTheme.RedWhite;var old=rig.Fixtures.Select(f=>(f.Color,f.White)).ToArray();DropColorPlan.Render(cue,theme,drive,pars,heads,rig.Music,3,0);
        check(rig.Fixtures.Select(f=>(f.Color,f.White)).SequenceEqual(old),"R3 fixed themes are preserved");
        rig.Music.Theme=ColorTheme.Adaptive;rig.Music.DropColorLayouts=false;DropColorPlan.Render(cue,theme,drive,pars,heads,rig.Music,0,0);
        check(rig.Fixtures.Select(f=>(f.Color,f.White)).SequenceEqual(old),"R3 layout toggle off");
        var legacy=ConcertPlayback.Compile(score,rig);rig.Music.DropColorLayouts=true;var revised=ConcertPlayback.Compile(score,rig);
        check(legacy.Strobes.Cues.SequenceEqual(revised.Strobes.Cues)&&legacy.ExtendedStrobes.Cues.SequenceEqual(revised.ExtendedStrobes.Cues)&&legacy.BurstStrobes.Cues.SequenceEqual(revised.BurstStrobes.Cues),"R3 shutter plans unchanged");
        check(Enumerable.Range(0,legacy.FrameCount).All(i=>heads.All(f=>Math.Abs(legacy.LaserAt(i*ConcertPlayback.StepSeconds,f.Id)-revised.LaserAt(i*ConcertPlayback.StepSeconds,f.Id))<1e-9)),"R3 laser plan unchanged");
    }
}
