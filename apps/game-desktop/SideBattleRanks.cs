using Godot;

public partial class SideBattle
{
    // Allied formation reads from left to right, regardless of the order in the DTO.
    private static readonly string[] RankOrder = ["back", "middle", "front"];
    private readonly Dictionary<string, Vector2> rankFeet = [];
    private Button? rankConfirm;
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
        heading = Rank(Active?.Rank) + (rank == Active?.Rank ? "   ·   Rang actuel" : "   →   " + Rank(rank))
            + "     ·     ← → Choisir     Entrée Valider     Échap Retour";
        if (rankConfirm != null) rankConfirm.Disabled = !CanMoveTo(rank);
    }

    private void RankControls()
    {
        dock = TutorialAction==null?HorizonLayout.List(4):new Rect2(436, 722, 800, 82);
        for (int i = 0; i < RankOrder.Length; i++)
        {
            string rank = RankOrder[i];
            var tab = RankTab(i);
            string? reason = CanMoveTo(rank) ? null : rank == Active?.Rank ? "Rang actuel" :
                TutorialAction == "move" ? "Choisis le rang arrière pour cet exercice." : "Indisponible";
            var b = Btn(Rank(rank), () => {if(TutorialAction==null)ConfirmRank(rank);else SelectRank(rank);}, tab.Position.X, tab.Position.Y, tab.Size.X, reason, command:true);
            b.MouseEntered += () => SelectRank(rank);
            b.FocusMode = FocusModeEnum.None;
        }
        if(TutorialAction!=null){rankConfirm = Btn("Confirmer  ·  1 action", () => ConfirmRank(rankCursor), 474, 751, 332, command:true);rankConfirm.FocusMode = FocusModeEnum.None;Btn("‹ Actions", () => Browse(""), 850, 751, 338, command:true);}
        else{var at=HorizonLayout.R(54,984,408,42);Btn("‹ Actions · Échap",()=>Browse(""),at.Position.X,at.Position.Y,at.Size.X,command:true).Size=at.Size;}
        SelectRank(rankCursor);
    }

    private void ConfirmRank(string rank)
    {
        if (panel != "move" || Active is not { } actor || !CanMoveTo(rank)) return;
        SelectRank(rank);
        Submit(new("move", actor.Combatant.Id, Rank: rank));
    }

    private Rect2 RankTab(int i) => TutorialAction == null
        ? HorizonLayout.R(54,817 + i*55,408,46)
        : new(14 + i * 132, 649, 122, 46);

    private bool RankInput(InputEvent e)
    {
        if (panel != "move" || phase != "ready") return false;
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
        if (phase != "ready" || panel != "move" || !rankFeet.TryGetValue(rankCursor, out var foot)) return;
        if(TutorialAction==null){HPanel(dock,new Color("0c1121f4"),new Color("e4bb7880"));LabelAt("FORMATION · 1 action",dock.Position.X+12,dock.Position.Y+24,18,gold,dock.Size.X-24);}
        var at = cameraPose * foot;
        float pulse = reduced ? 0 : Mathf.Sin(visualClock * 4);
        var halo = new Vector2[49];
        for (int i = 0; i < halo.Length; i++)
            halo[i] = at + Vector2.FromAngle(i * Mathf.Tau / 48) * new Vector2(63 + pulse * 3, 15);
        DrawPolyline(halo, new Color("25162599"), 7, true);
        DrawPolyline(halo, gold, 2, true);
        for (int i = 0; i < RankOrder.Length; i++)
        {
            var rank = RankOrder[i];
            var tab = RankTab(i);
            bool selected = rankCursor == rank;
            var color = selected ? gold : CanMoveTo(rank) ? ink : new Color("99929a");
            var center = tab.GetCenter();
            var tip = new Vector2(center.X, tab.Position.Y);
            if (selected)
            {
                DrawLine(tip, at + new Vector2(0, 15), new Color(gold,.72f), 1.5f, true);
                DrawColoredPolygon([tip,tip + new Vector2(-9,-12),tip + new Vector2(9,-12)],gold);
            }
            DrawRect(tab, new Color(selected ? "482e21ed" : "131122de"));
            DrawLine(tab.Position, tab.Position + new Vector2(tab.Size.X,0),color,selected ? 2 : 1);

            if (Active?.Rank == rank) LabelAt("ACTUEL",tab.Position.X,tab.End.Y+18,13,ink,tab.Size.X,true);
        }
    }
}
