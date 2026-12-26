namespace PulseLight.Core;

// Colour decisions are deterministic and separate from the existing transport.
public enum ChoreoColorMode { ManualGradient, Solid, Split, Adaptive }
public enum AccentNotation { None, Build, Impact, Answer, Grid, Hold, Release }
public readonly record struct PaletteContext(MusicSection Section, double Energy, int Phrase, string? TrackId, PaletteLook? DirectedLook=null, EditorialMotif? DirectedMotif=null, int DirectedIndex=0);
public readonly record struct PaletteLook(string Name,string A,string B,ChoreoColorMode Mode);
public static class ChoreoPalette
{
    static PaletteLook Mono(string name,string a)=>new(name,a,a,ChoreoColorMode.Solid);
    static PaletteLook Duo(string name,string a,string b)=>new(name,a,b,ChoreoColorMode.Split);
    static PaletteLook Blend(string name,string a,string b)=>new(name,a,b,ChoreoColorMode.ManualGradient);
    static readonly PaletteLook[] Quiet=[Mono("Ambra","#FFAA42"),Mono("Blu profondo","#345DD9"),Mono("Bianco caldo","#FFE0B5"),Mono("Rosa tenue","#D985A6"),Mono("Verde salvia","#6EA98B"),Blend("Crepuscolo","#503B85","#BB7290"),Mono("Viola","#8651BE"),Mono("Turchese","#289C9B")];
    static readonly PaletteLook[] Groove=[Mono("Rosso","#D82B38"),Duo("Blu / ambra","#3769DB","#FFB34B"),Mono("Verde","#31A65F"),Duo("Rosa / blu","#D54F9E","#4169D9"),Mono("Oro","#E5B447"),Duo("Corallo / turchese","#ED7055","#279F9D"),Mono("Ciano","#21B5C9"),Blend("Indaco / lilla","#4945AC","#BD8CE2")];
    static readonly PaletteLook[] Build=[Mono("Ambra","#FFAA42"),Blend("Tramonto","#D84436","#FFAE45"),Mono("Blu elettrico","#345FE2"),Duo("Rosso / viola","#DF364A","#8F49C9"),Mono("Magenta","#D146B9"),Blend("Acqua","#226BB5","#35CBB2"),Mono("Bianco neutro","#EFE7D8"),Duo("Oro / indaco","#E8B94A","#5147BA")];
    static readonly PaletteLook[] Drop=[Mono("Rosso pieno","#E52F38"),Duo("Rosso / blu","#E32D42","#305BE1"),Mono("Blu pieno","#315FE8"),Duo("Arancio / viola","#F47A35","#8744D1"),Mono("Verde pieno","#28B96D"),Duo("Magenta / ciano","#D43DAD","#22BBD2"),Mono("Oro pieno","#EDB939"),Duo("Verde / indaco","#2DBE76","#5146C9"),Mono("Bianco caldo","#FFE0B5"),Duo("Corallo / blu","#F06B58","#305CD7")];
    static uint Seed(string? text){uint h=2166136261;foreach(char c in text??"")h=unchecked((h^(uint)c)*16777619u);return h;}
    public static PaletteLook Resolve(ChoreoStep step,PaletteContext ctx,int stepIndex)
    {
        if(step.ColorMode!=ChoreoColorMode.Adaptive)return new("Personalizzata",step.ColorA,step.ColorB,step.ColorMode);
        if(ctx.DirectedLook is PaletteLook directed)return directed;
        var pool=ctx.Section switch {MusicSection.Intro or MusicSection.Break=>Quiet,MusicSection.Build=>Build,MusicSection.Drop=>ctx.Energy<.35?Groove:Drop,_=>Groove};
        uint key=unchecked(Seed(ctx.TrackId)+(uint)Math.Max(0,ctx.Phrase)*3u+(uint)Math.Max(0,stepIndex)*7u);
        int index=(int)(key%(uint)pool.Length);
        // A sparse look is deliberate: quiet passages, wash and breath do not have to cycle two colours.
        if(ctx.Energy<.25||step.Pattern is ChoreoPattern.Wash or ChoreoPattern.Breath){var p=pool[index];return Mono(p.Name+" / mono",p.A);}
        return pool[index];
    }
}
