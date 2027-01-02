using Godot;

// Painted miniature sheets derived from the static authored scenery. None of
// these mappings grants traversal, reveals quests, or records a discovery.
internal static class PrologueMiniMapArt
{
    internal static string? For(Node owner)
    {
        string? room=owner switch
        {
            Camp=>"camp",
            ClearingIntro=>"clearing",
            TempleScene=>"temple",
            TempleGallery=>"gallery",
            TempleLentilles=>"lentilles",
            TempleFolie=>"folie",
            TempleGrotto=>"grotte",
            TempleFern=>"faille",
            TempleCorridor=>"corridor",
            TempleAnnex annex when TempleAnnexLinks.Find("annexe-"+annex.RoomId)!=null=>"annexe-"+annex.RoomId,
            _=>null
        };
        return room==null?null:$"res://assets/prologue-minimaps/{room}.webp";
    }
}
