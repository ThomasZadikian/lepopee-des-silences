using Godot;

public partial class SideBattle
{
    // Allied formation reads from left to right, regardless of the order in the DTO.
    private static readonly string[] RankOrder = ["back", "middle", "front"];
    private readonly Dictionary<string, Vector2> rankFeet = [];
    private string rankCursor = "";

    private bool CanMoveTo(string rank) =>
        Active?.LegalMoveRanks?.Contains(rank) == true &&
        (TutorialAction != "move" || rank == "back");

    private void OpenRanks()
    {
        if (Active is not { } hero) return;
        rankCursor = hero.Rank;
        rankFeet.Clear();
        for (int i = 0; i < RankOrder.Length; i++)
        {
            var layout = seats.Select(s => s.Id == hero.Combatant.Id ? s with { Rank = 2-i } : s).ToArray();
            rankFeet[RankOrder[i]] = ProjectFormation(layout)[hero.Combatant.Id].Foot;
        }
    }

    private void SelectRank(string rank)
    {
        if (panel != "move" || (rank != Active?.Rank && !CanMoveTo(rank))) return;
        rankCursor = rank;
    }

    private void RankControls()
    {
        // The arena itself is the selector. Only cancellation stays in the UI.
        var back = HorizonLayout.R(25, 1018, 284, 40);
        Btn("‹ Actions · Échap", () => Browse(""), back.Position.X, back.Position.Y, back.Size.X, command:true).Size = back.Size;
        SelectRank(rankCursor);
    }

    private void ConfirmRank(string rank)
    {
        if (panel != "move" || Active is not { } actor || !CanMoveTo(rank)) return;
        SelectRank(rank);
        Submit(new("move", actor.Combatant.Id, Rank: rank));
    }

    private string? RankAt(Vector2 screen)
    {
        var world = cameraPose.AffineInverse() * screen;
        string? closest = null;
        float best = 23f;
        foreach (var lane in HorizonLanes(HorizonLayout.SoloBoss(seats)).Where(l => l.Ally))
        {
            string rank = RankOrder[2-lane.Rank];
            if (new Rect2(lane.Label.X-38, lane.Label.Y-15, 76, 19).HasPoint(world))
                return rank;
            for (int i = 1; i < lane.Center.Length; i++)
            {
                var a = lane.Center[i-1];
                var edge = lane.Center[i]-a;
                float t = Mathf.Clamp((world-a).Dot(edge)/edge.LengthSquared(), 0, 1);
                float distance = world.DistanceTo(a + edge*t);
                if (distance < best) { best = distance; closest = rank; }
            }
        }
        return closest;
    }

    private bool RankInput(InputEvent e)
    {
        if (panel != "move" || phase != "ready") return false;
        if (e is InputEventMouseMotion motion)
        {
            var rank = RankAt(GetGlobalTransformWithCanvas().AffineInverse()*motion.Position);
            if (rank != null) SelectRank(rank);
            return rank != null;
        }
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            var rank = RankAt(GetGlobalTransformWithCanvas().AffineInverse()*click.Position);
            if (rank != null) ConfirmRank(rank);
            // Never open a dossier or attack while choosing a formation rank.
            return true;
        }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return false;
        if (key.Keycode is Key.Enter or Key.KpEnter) ConfirmRank(rankCursor);
        else if (key.Keycode is Key.Left or Key.Right)
        {
            int step = key.Keycode == Key.Left ? -1 : 1;
            for (int i = Array.IndexOf(RankOrder, rankCursor) + step; i >= 0 && i < RankOrder.Length; i += step)
                if (RankOrder[i] == Active?.Rank || CanMoveTo(RankOrder[i])) { SelectRank(RankOrder[i]); break; }
        }
        else return false;
        return true;
    }

    private void DrawRanks()
    {
        if (phase != "ready" || panel != "move") return;
        var prompt = HorizonLayout.R(25, 917, 352, 88);
        HPanel(prompt,HorizonLayout.Glass,HorizonLayout.GlassBorder);
        string title = TutorialAction == "move" ? "APPRENTISSAGE · Les rangs" : "FORMATION · 1 action";
        LabelAt(title,prompt.Position.X+10,prompt.Position.Y+20,17,gold,prompt.Size.X-20);
        LabelAt(TutorialAction == "move" ? "Clique sur le rang arrière · 1 action." : "Clique sur un rang disponible.",
            prompt.Position.X+10,prompt.Position.Y+42,15,ink,prompt.Size.X-20);
        LabelAt("← → Choisir · Entrée Valider",prompt.Position.X+10,prompt.Position.Y+62,13,HorizonLayout.Muted,prompt.Size.X-20);
        if (!CanMoveTo(rankCursor) || !rankFeet.TryGetValue(rankCursor, out var foot)) return;
        var at = cameraPose * foot;
        float pulse = reduced ? 0 : Mathf.Sin(visualClock * 4);
        var halo = new Vector2[49];
        for (int i = 0; i < halo.Length; i++)
            halo[i] = at + Vector2.FromAngle(i * Mathf.Tau / 48) * new Vector2(63 + pulse * 3, 15);
        DrawPolyline(halo, new Color("25162599"), 7, true);
        DrawPolyline(halo, gold, 2, true);
    }
}
