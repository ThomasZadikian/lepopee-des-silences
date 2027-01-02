using Godot;

// Neutral affordance: identify an interactable point, never the action or
// Art needed to solve it. The scene keeps reach, eligibility and mana debit.
internal static class ArtInteractionMarker
{
    internal static Button Create(string owner,Action approach)
    {
        var marker=QuestUi.CreateMarkerButton("✧","Interagir",approach);
        marker.Name="PointArt-"+owner;
        return marker;
    }

    internal static void Place(Button marker,Transform2D transform,Vector2 anchor,
        Vector2 viewport,bool available,string symbol="✧",float offset=12,bool near=false)
    {
        if(marker.Text!=symbol)marker.Text=symbol;
        QuestUi.PlaceMarker(marker,transform,anchor,viewport,available,offset,near);
    }
}
