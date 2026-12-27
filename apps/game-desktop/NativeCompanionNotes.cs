// Player knowledge, not the author's private character bible. Stable source
// IDs allow new conversations to add notes without storing mutable dialogue.
internal static class NativeCompanionNotes
{
    internal const string HearthSource="temple.atrium.hearth-introduction";
    internal const string EtherSource="noooluth.city.corven",SerpentsSource="noooluth.city.mael",DreamLibrarySource="noooluth.city.nerine";
    internal sealed record Note(string Heading,string Text,string Source);
    sealed record Authored(string Owner, Note Note);
    static readonly Authored[] Facts=
    [
        new("porteur",new("Expérience","Il s’agit de sa quinzième expédition dans des ruines et des temples.",HearthSource)),
        new("porteur",new("Dernière expédition","Il rapporte avoir visité un temple datant d’environ 350 ans avant l’apparition de l’Arbre-Monde, construit en pierres avec du sable dans les jointures.",HearthSource)),
        new("porteur",new("Un temple silencieux","Il n’y a relevé ni magie, ni sceaux, ni dessins. Il a eu l’impression que le lieu avait été vidé avant leur arrivée.",HearthSource)),
        new("mane",new("Prêtrise","Hizumi officie dans un temple dont elle préfère ne pas parler davantage.",HearthSource)),
        new("mane",new("Convictions","Elle dit prier l’Arbre-Monde et lui attribue la magie et les avancées techniques de son époque.",HearthSource)),
        new("thomas",new("Théorie de l’Éther","Satyr en est l’inventeur. Il suppose qu’une substance présente dans l’air canalise l’énergie des Arts. Corven conteste cette hypothèse : certaines ondes se propagent sans milieu matériel.",EtherSource)),
        new("porteur",new("Temple des serpents","Dans une jungle au sud de sa région natale, le Porteur survécut à des serpents grâce à sa lanterne. Il fit ensuite condamner le temple par le Conseil.",SerpentsSource)),
        new("mina",new("Bibliothèque sans fin","Mina rêve régulièrement de lieux impossibles. Elle rapporte avoir visité une bibliothèque contenant toutes les connaissances de l’univers, et y avoir rencontré un clerc étudiant le lituisme.",DreamLibrarySource))
    ];
    internal static bool IsSource(string? key)=>key is HearthSource or EtherSource or SerpentsSource or DreamLibrarySource;
    internal static string SourceLabel(string key)=>key switch{HearthSource=>"conversation au foyer du vestibule",EtherSource=>"conversation avec Corven",SerpentsSource=>"conversation avec Maël",DreamLibrarySource=>"conversation avec Nérine",_=>string.Empty};
    internal static Note[] Read(string owner,NativePrologueInventory inventory)=>Facts
        .Where(f=>f.Owner==owner&&inventory.KnowsConversation(f.Note.Source)).Select(f=>f.Note).ToArray();
}
