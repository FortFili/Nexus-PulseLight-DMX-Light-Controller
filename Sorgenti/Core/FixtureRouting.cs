namespace PulseLight.Core;

public enum FixtureRole { Independent, Bass, Melody, Detail, Wash, Accent, Disabled }
public sealed class FixtureGroup
{
    public string Name { get; set; } = "";
    public int[] Ids { get; set; } = [];
    public bool Valid(IReadOnlyCollection<Fixture> fixtures) => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 40 && Ids is { Length: > 0 } && Ids.Distinct().Count() == Ids.Length && Ids.All(id => fixtures.Any(f => f.Id == id));
    public static List<FixtureGroup> Defaults() => [new(){Name="Frontali",Ids=[1,2]},new(){Name="Laterali",Ids=[3,6]},new(){Name="Posteriore",Ids=[7]},new(){Name="PAR dispari",Ids=[1,3,7]},new(){Name="PAR pari",Ids=[2,6]},new(){Name="Teste speculari",Ids=[4,5]}];
}
public static class FixtureRouting
{
    public static void Validate(Show rig)
    {
        if(rig.Groups==null || rig.Groups.Count>40 || rig.Groups.Any(g=>g==null||!g.Valid(rig.Fixtures)) || rig.Groups.Select(g=>g.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=rig.Groups.Count) throw new InvalidDataException("Gruppi personalizzati non validi");
        if(rig.Fixtures.Any(f=>!Enum.IsDefined(f.Zone)||!Enum.IsDefined(f.Role)||f.MusicGain is <0 or >100||f.PhraseSlot is < -1 or >6||f.ColorShift is <0 or >5))throw new InvalidDataException("Routing musicale non valido");
    }
    public static int Slot(Fixture f,int defaultSlot)=>f.PhraseSlot>=0?f.PhraseSlot:defaultSlot;
    // Groups can overlap for selection, but an active FX owns each fixture exclusively.
    public static int[] Without(IEnumerable<int> oldIds,IEnumerable<int> newIds)=>oldIds.Except(newIds).ToArray();
}
