using Godot;

/// <summary>Local lighting and contact effects, in world coordinates. The map owns timing and Z order.</summary>
public sealed class MapAtmosphere
{
    // A tilted ellipse describes both the pool on the ground and the volume of dust above it.
    public readonly record struct Pool(Vector2 Center, Vector2 Radius, float Angle, Color Tint);
    public readonly record struct Body(Vector2 Foot, float Radius, float Lift);
    public readonly record struct Lamp(Vector2 Source, Vector2 Ground, int Z, Color Tint);
    readonly record struct Grain(Pool Pool, Vector2 Offset, float Phase, float Speed, float Size);

    readonly Texture2D brush = MakeBrush();
    readonly Pool[] pools;
    readonly Grain[] grains;
    readonly Node2D floor, shade, back, front, lamp;
    readonly bool still;
    float time, density, burstAge = 1, radiance=1,naturalLight=1;
    Vector2 burstPoint, burstDirection;
    Body[] bodies = [];
    Lamp? source;
    Pool? accent;

    public MapAtmosphere(CanvasItem parent, Pool[] pools, Pool[] beams, int count,
        int groundZ, int backZ, int frontZ, bool reducedMotion, Pool[]? fixedShadows = null, int seed = 731)
    {
        if (count < 0 || count > 0 && pools.Length == 0) throw new ArgumentOutOfRangeException(nameof(count));
        this.pools = pools;
        still = reducedMotion;
        var random = new Random(seed);
        grains = new Grain[still ? 0 : count];
        for (int i = 0; i < grains.Length; i++)
        {
            var pool = pools[i % pools.Length];
            var offset = new Vector2((random.NextSingle() - .5f) * 1.24f * pool.Radius.X,
                -random.NextSingle() * pool.Radius.Y * 1.75f);
            grains[i] = new(pool, offset, random.NextSingle() * Mathf.Tau,
                .28f + random.NextSingle() * .32f, 1.1f + random.NextSingle() * .9f);
        }

        var add = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        Node2D Pass(string name, int z, bool additive, Action<Node2D> draw)
        {
            var node = new Node2D { Name = name, ZIndex = z };
            if (additive) node.Material = add;
            node.Draw += () => draw(node);
            parent.AddChild(node);
            return node;
        }
        floor = Pass("LightPools", groundZ, true, DrawGround);
        // Godot caches this draw list. Only moving shadows need to be rebuilt each frame.
        if (fixedShadows is { Length: > 0 })
            Pass("SetShadows", groundZ + 1, false, node =>
            {
                foreach (var shadow in fixedShadows) Wash(node, shadow);
            });
        shade = Pass("FootShadows", groundZ + 1, false, DrawShadows);
        back = Pass("BackAir", backZ, true, node =>
        {
            foreach (var beam in beams) Wash(node, beam, naturalLight*radiance*(1 + .07f * Mathf.Sin(time * .53f)));
            DrawAir(node, 0);
        });
        front = Pass("FrontAir", frontZ, true, node => DrawAir(node, 1));
        lamp = Pass("LocalLight", frontZ, true, DrawLamp);
    }

    internal void SetNaturalLight(float level)
    {
        float value=Mathf.Clamp(level,0,1);
        if(Math.Abs(value-naturalLight)<.001f)return;
        naturalLight=value;floor.QueueRedraw();back.QueueRedraw();front.QueueRedraw();
    }

    // Call once at takeoff. The burst stays at the launch point even when the actor moves.
    public void KickUp(Vector2 point, Vector2 travel)
    {
        if (still) return;
        burstPoint = point;
        burstDirection = -travel.Normalized();
        burstAge = 0;
    }

    public void Update(float delta, Body[] actors, Lamp? light = null, Pool? highlight = null, float dust = 1,float lightPower=1)
    {
        bodies = actors;
        source = light;
        accent = highlight;
        density = Mathf.Clamp(dust, 0, 2);
        var nextRadiance=Mathf.Clamp(lightPower,1,2.5f);
        if(Math.Abs(nextRadiance-radiance)>.001f){radiance=nextRadiance;back.QueueRedraw();front.QueueRedraw();}
        if (light is Lamp l) lamp.ZIndex = l.Z;
        if (!still)
        {
            time += delta;
            burstAge += delta;
            back.QueueRedraw();
            front.QueueRedraw();
        }
        floor.QueueRedraw();
        shade.QueueRedraw();
        lamp.QueueRedraw();
    }

    static ImageTexture MakeBrush()
    {
        const int n = 64;
        var image = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            var p = new Vector2((x + .5f) * 2 / n - 1, (y + .5f) * 2 / n - 1);
            image.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Max(0, 1 - p.LengthSquared()), 3)));
        }
        return ImageTexture.CreateFromImage(image);
    }

    void Wash(Node2D node, Pool pool, float scale = 1)
    {
        node.DrawSetTransform(pool.Center, pool.Angle);
        node.DrawTextureRect(brush, new Rect2(-pool.Radius, pool.Radius * 2), false,
            new Color(pool.Tint, pool.Tint.A * scale));
        node.DrawSetTransform(Vector2.Zero);
    }

    void DrawGround(Node2D node)
    {
        foreach (var pool in pools) Wash(node, pool, naturalLight*radiance*(1 + .12f * Mathf.Sin(time * .5f)));
        if (source is Lamp l) Wash(node, new(l.Ground, new(88, 30), 0, l.Tint), .68f);
        if (accent is Pool a) Wash(node, a);
    }

    void DrawShadows(Node2D node)
    {
        foreach (var body in bodies)
        {
            if (body.Radius <= 0) continue;
            float lift = Mathf.Clamp(body.Lift / 40, 0, 1);
            var ink = new Color(.055f, .045f, .12f, .62f);
            Wash(node, new(body.Foot + new Vector2(-body.Radius * .31f, 6),
                new(body.Radius * 1.16f, 19 + 7 * lift), -.15f, ink), .82f - .42f * lift);
            Wash(node, new(body.Foot, new(body.Radius * .69f, 10 + 5 * lift), 0, ink), 1 - lift);
        }
    }

    void DrawLamp(Node2D node)
    {
        if (source is not Lamp l) return;
        Wash(node, new(l.Source, new(34, 32), 0, l.Tint), .82f + .06f * Mathf.Sin(time * 4));
        Wash(node, new(l.Source, new(9, 13), 0, l.Tint), 1.35f);
    }

    void DrawAir(Node2D node, int plane)
    {
        for (int i = plane; i < grains.Length; i += 2)
        {
            var m = grains[i];
            float t = time * m.Speed + m.Phase;
            var at = m.Pool.Center + m.Offset.Rotated(m.Pool.Angle) +
                new Vector2(18 * Mathf.Sin(t), 12 * Mathf.Cos(t * .7f));
            float alpha = naturalLight*density * (.15f + .22f * Mathf.Pow(.5f + .5f * Mathf.Sin(t * 1.6f), 2));
            var color = new Color(m.Pool.Tint, alpha);
            Wash(node, new(at, Vector2.One * m.Size * 7, 0, color), .65f);
            Wash(node, new(at, Vector2.One * m.Size * 2.2f, 0, color.Lightened(.32f)), 2.6f);
        }
        if (plane != 1 || burstAge >= .35f) return;
        float u = burstAge / .35f;
        for (int i = 0; i < 8; i++)
        {
            var at = burstPoint + burstDirection * ((30 + i * 10) * u)
                + Vector2.Up * (4 * u * (1 - u) * (8 + 6 * (i % 4)));
            Wash(node, new(at, new(5, 3), -.4f, new Color(.94f, .60f, .32f, .80f * (1 - u))));
        }
    }
}
