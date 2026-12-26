using System.Buffers.Binary;
using System.Text.Json;
using PulseLight.Core;
const int rate=12000;
var bytes=new byte[rate*32*2];
for(int i=0;i<bytes.Length/2;i++){double t=i/(double)rate;double phase=t%.5;double amp=t<8?.10:t<16?.24:t<24?.55:.08;double wave=amp*Math.Sin(t*Math.Tau*100)*Math.Exp(-phase*9)+.025*Math.Sin(t*Math.Tau*420);BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i*2,2),(short)(Math.Clamp(wave,-1,1)*32767));}
var plan=TrackPlan.Analyze("studio-test",bytes,rate);
var groups=StudioComposer.DefaultAssignments(Show.Default().Fixtures);
void Assert(bool yes,string message){if(!yes)throw new Exception(message);}
foreach(var theme in Enum.GetValues<StudioTheme>()){
    var a=StudioComposer.Compose(plan,theme,groups);StudioComposer.Validate(a);
    var b=StudioComposer.Compose(plan,theme,groups);
    Assert(JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b),"Determinismo");
    Assert(a.Cues.Length>1,"Varietà temporale");
    Assert(StudioComposer.IndexAt(a,a.Duration)==-1,"Fine partitura");
    Assert(StudioComposer.IndexAt(a,0)==0,"Inizio partitura");
    Assert(a.Cues.All(c=>c.End>c.Start),"Durate positive");
    if(theme==StudioTheme.Mono)Assert(a.Cues.All(c=>c.ColorA==c.ColorB),"Tema mono");
    StudioComposer.Validate(JsonSerializer.Deserialize<StudioDocument>(JsonSerializer.Serialize(a))!);
    try{StudioComposer.Validate(a with{Cues=[]});throw new Exception("Validazione non riuscita");}catch(InvalidDataException){}
}
foreach(var pattern in Enum.GetValues<StudioPattern>())for(int i=0;i<7;i++)Assert(StudioComposer.PreviewWeight(pattern,i,7) is >=0 and <=1,"Peso bozzetto");
Console.WriteLine("StudioTests PASS");

var identity=plan.Identity;
Assert(identity==MusicalIdentity.Analyze(plan.Score),"Identita musicale deterministica");
Assert(identity.Confidence is >=0 and <=1 && identity.Tempo>0,"Intervalli identita musicale");
var board=plan.ComposeStoryboard();
Assert(board.Cues.Count>0 && board.Cues.All(c=>EffectFavorite.ValidColor(c.Palette.A)&&EffectFavorite.ValidColor(c.Palette.B)),"Palette automatiche valide");
Assert(board.Cues.All(c=>c.End>c.Start),"Durate editoriali");
Console.WriteLine("Musical identity / auto director PASS");
