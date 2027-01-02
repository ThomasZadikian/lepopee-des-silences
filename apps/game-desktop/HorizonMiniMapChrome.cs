using Godot;

// The regional atlas and painted local maps share a single north-up compass
// and the same golden position marker. Navigation remains owned by each map.
internal static class HorizonMiniMapChrome
{
    static readonly Color Gold=new("caad78"),Text=new("f6e8cc"),Dark=new("121925");
    internal static void DrawPlayer(CanvasItem canvas,Vector2 at)
    {
        canvas.DrawCircle(at,8,Dark,true);
        canvas.DrawArc(at,8,0,Mathf.Tau,32,Gold,1.6f,true);
        canvas.DrawCircle(at,4,new Color("ffe6a3"),true);
    }
    internal static void DrawFrame(CanvasItem canvas,Rect2 r,bool openAtlas)
    {
        var center=r.GetCenter();float radius=r.Size.X*.5f-2;
        canvas.DrawArc(center,radius,0,Mathf.Tau,96,new Color("d0b782"),1.9f,true);
        canvas.DrawArc(center,radius-3,0,Mathf.Tau,96,new Color("625e50bd"),1f,true);
        for(int i=0;i<4;i++)
        {
            var p=Vector2.Up.Rotated(i*Mathf.Pi/2);
            canvas.DrawLine(center+p*(radius-8),center+p*(radius+1),Gold,1.4f,true);
        }
        canvas.DrawString(Veilles.Title,r.Position+new Vector2(r.Size.X*.5f-12,19),"N",HorizontalAlignment.Center,24,20,Text);
        if(openAtlas)canvas.DrawString(ThemeDB.FallbackFont,r.Position+new Vector2(r.Size.X*.5f-38,r.Size.Y-17),"M  ·  Carte",HorizontalAlignment.Center,76,11,Text);
    }
}
