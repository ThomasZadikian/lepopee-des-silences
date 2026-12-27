using Godot;

// Run by the existing playable-path smoke tests, not by normal gameplay.
internal static class PrologueVisualChecks
{
    static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".webm", ".ogv", ".avi", ".mov", ".mkv", ".m4v", ".wmv", ".mpeg", ".mpg" };

    internal static void VerifyRuntimeAssets()
    {
        void Check(string dir)
        {
            foreach(var file in DirAccess.GetFilesAt(dir))
            {
                var name=file.EndsWith(".import",StringComparison.Ordinal)
                    ?file[..^7]:file.EndsWith(".remap",StringComparison.Ordinal)?file[..^6]:file;
                if(VideoExtensions.Contains(System.IO.Path.GetExtension(name)))
                    throw new InvalidOperationException($"Vidéo précalculée dans les ressources du jeu : {dir}/{file}");
            }
            foreach(var child in DirAccess.GetDirectoriesAt(dir))Check(dir+"/"+child);
        }
        Check("res://assets");
        GD.Print("PROLOGUE_NO_VIDEO_ASSETS_OK");
    }

    internal static void VerifyLive(Node scene,string beat,Sprite2D? hero=null,Node2D? clearing=null)
    {
        // Verify the live nodes actually instantiated by the normal scene path.
        void Check(Node node)
        {
            if(node is VideoStreamPlayer)
                throw new InvalidOperationException($"Lecture vidéo pendant {beat} : {node.Name}");
            foreach(var child in node.GetChildren())Check(child);
        }
        Check(scene);
        if(hero!=null&&(hero.Texture is not AtlasTexture atlas||
            atlas.Atlas.ResourcePath!=ExplorationCharsets.WalkPath("porteur")))
            throw new InvalidOperationException($"Le Porteur de {beat} doit utiliser son atlas d’exploration commun.");
        if(clearing!=null&&clearing.SceneFilePath!="res://ClairiereDecor.tscn")
            throw new InvalidOperationException("La clairière doit utiliser son véritable décor partagé.");
        GD.Print($"PROLOGUE_LIVE_OK {beat}");
    }
}
