namespace Pinball.Simulation;

/// <summary>
/// Catálogo de mesas arcade de Pinball con geometría vectorial validada (600 x 960).
/// </summary>
public static class TableCatalog
{
    public const double PlayfieldWidth = 600.0;
    public const double PlayfieldHeight = 960.0;

    public static IReadOnlyList<TableDefinition> All { get; } = new[]
    {
        BuildNeonArcade(),
        BuildSpaceP31(),
        BuildClassicContrast()
    };

    public static TableDefinition GetById(string id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    private static TableDefinition BuildNeonArcade() => CreateTable(
        id: "neon-arcade",
        name: "Neón Arcade 1985",
        subtitle: "Equilibrada · 3 Bumpers · 2 Slingshots · 4 Targets · Carriles A-I-G",
        gravity: 615.0,
        flipperLength: 74.0,
        flipperRadius: 9.0,
        bumperKick: 545.0,
        slingshotKick: 590.0,
        bumperSpread: 1.0,
        recommendedPalette: "neon",
        plungerMaxSpeed: 1720.0);

    private static TableDefinition BuildSpaceP31() => CreateTable(
        id: "space-p31",
        name: "Estación Espacial P31",
        subtitle: "Alta gravedad y rebote rápido · Bumpers cerrados",
        gravity: 710.0,
        flipperLength: 72.0,
        flipperRadius: 9.0,
        bumperKick: 635.0,
        slingshotKick: 665.0,
        bumperSpread: 0.86,
        recommendedPalette: "p31",
        plungerMaxSpeed: 1840.0);

    private static TableDefinition BuildClassicContrast() => CreateTable(
        id: "classic-contrast",
        name: "Mesa Clásica Alto Contraste",
        subtitle: "Flippers amplios con mayor perdón y geometría despejada",
        gravity: 560.0,
        flipperLength: 80.0,
        flipperRadius: 10.0,
        bumperKick: 500.0,
        slingshotKick: 545.0,
        bumperSpread: 1.08,
        recommendedPalette: "contrast",
        plungerMaxSpeed: 1650.0);

    private static TableDefinition CreateTable(
        string id,
        string name,
        string subtitle,
        double gravity,
        double flipperLength,
        double flipperRadius,
        double bumperKick,
        double slingshotKick,
        double bumperSpread,
        string recommendedPalette,
        double plungerMaxSpeed)
    {
        const double shooterX = 532.0;
        const double archCenterX = 298.0;
        const double archCenterY = 210.0;
        const double archRx = 278.0; // Left: 20, Right: 576
        const double archRy = 186.0; // Top: 24

        var walls = new List<WallSegment>();

        // 1. Arco superior suave (baja restitución para rodar fluidamente desde el carril del émbolo)
        const int archSegments = 26;
        Vec2 prev = ArchPoint(archCenterX, archCenterY, archRx, archRy, Math.PI);
        for (int i = 1; i <= archSegments; i++)
        {
            double angle = Math.PI + (Math.PI * i / archSegments);
            Vec2 next = ArchPoint(archCenterX, archCenterY, archRx, archRy, angle);
            walls.Add(new WallSegment(prev, next, Restitution: 0.28));
            prev = next;
        }

        // 2. Pared derecha del carril del émbolo (shooter lane)
        walls.Add(new WallSegment(new Vec2(576.0, 210.0), new Vec2(576.0, 916.0), Restitution: 0.35));
        // Piso del carril del émbolo
        walls.Add(new WallSegment(new Vec2(532.0, 892.0), new Vec2(576.0, 892.0), Restitution: 0.15));

        // 3. Divisor del carril del émbolo (desde y=196 hasta el piso)
        walls.Add(new WallSegment(new Vec2(shooterX, 196.0), new Vec2(shooterX, 916.0), Restitution: 0.45));

        // 4. Compuerta unidireccional en la salida del carril del émbolo (permite salir a la izquierda, bloquea reentrada)
        double cosGate = (shooterX - archCenterX) / archRx;
        double archYAtShooter = archCenterY - Math.Sqrt(Math.Max(0.0, 1.0 - cosGate * cosGate)) * archRy;
        walls.Add(new WallSegment(
            new Vec2(shooterX, archYAtShooter - 4.0),
            new Vec2(shooterX, 196.0),
            Restitution: 0.50,
            OneWayNormal: new Vec2(-1.0, 0.0),
            IsDecorativeGate: true));

        // 5. Pared exterior izquierda + embudo inferior hacia el drain
        walls.Add(new WallSegment(new Vec2(20.0, 210.0), new Vec2(20.0, 770.0), Restitution: 0.52));
        walls.Add(new WallSegment(new Vec2(20.0, 770.0), new Vec2(190.0, 910.0), Restitution: 0.42));

        // 6. Embudo inferior derecho (del lado del playfield)
        walls.Add(new WallSegment(new Vec2(shooterX, 770.0), new Vec2(362.0, 910.0), Restitution: 0.42));

        // 7. Guías de carriles superiores A-I-G (3 carriles de 60 px entre x=186 y x=366)
        double[] laneDividers = { 186.0, 246.0, 306.0, 366.0 };
        foreach (double lx in laneDividers)
        {
            walls.Add(new WallSegment(new Vec2(lx, 144.0), new Vec2(lx, 206.0), Restitution: 0.45));
        }

        // 8. Respaldo detrás de los 4 Drop Targets izquierdos (mantiene rebote aunque caigan los blancos)
        walls.Add(new WallSegment(new Vec2(42.0, 362.0), new Vec2(85.0, 512.0), Restitution: 0.55));
        // Pequeño tope superior del banco izquierdo
        walls.Add(new WallSegment(new Vec2(20.0, 336.0), new Vec2(42.0, 362.0), Restitution: 0.48));
        walls.Add(new WallSegment(new Vec2(85.0, 512.0), new Vec2(20.0, 558.0), Restitution: 0.48));

        // 9. Deflector lateral derecho (mantiene flujo hacia los bumpers / centro)
        walls.Add(new WallSegment(new Vec2(shooterX, 378.0), new Vec2(486.0, 444.0), Restitution: 0.62));
        walls.Add(new WallSegment(new Vec2(486.0, 444.0), new Vec2(shooterX, 508.0), Restitution: 0.58));

        // 10. Guías de inlane / outlane hacia los flippers (izquierda y derecha)
        walls.Add(new WallSegment(new Vec2(68.0, 622.0), new Vec2(68.0, 735.0), Restitution: 0.48));
        walls.Add(new WallSegment(new Vec2(68.0, 735.0), new Vec2(172.0, 800.0), Restitution: 0.25));

        walls.Add(new WallSegment(new Vec2(484.0, 622.0), new Vec2(484.0, 735.0), Restitution: 0.48));
        walls.Add(new WallSegment(new Vec2(484.0, 735.0), new Vec2(380.0, 800.0), Restitution: 0.25));

        // 11. Deflector sutil de salida izquierda para evitar bolas atrapadas en esquinas planas
        walls.Add(new WallSegment(new Vec2(20.0, 210.0), new Vec2(38.0, 178.0), Restitution: 0.32));

        // 3 Pop Bumpers en triángulo clásico
        const double clusterCx = 276.0;
        const double clusterCy = 345.0;
        double dx = 72.0 * bumperSpread;
        double dyTop = -32.0 * bumperSpread;
        double dyBot = 62.0 * bumperSpread;
        var bumpers = new List<PopBumper>
        {
            new() { Id = "B1", Position = new Vec2(clusterCx - dx, clusterCy + dyTop), Radius = 28.0, KickSpeed = bumperKick, BasePoints = 100 },
            new() { Id = "B2", Position = new Vec2(clusterCx + dx, clusterCy + dyTop), Radius = 28.0, KickSpeed = bumperKick, BasePoints = 100 },
            new() { Id = "B3", Position = new Vec2(clusterCx, clusterCy + dyBot), Radius = 28.0, KickSpeed = bumperKick, BasePoints = 100 }
        };

        // 2 Slingshots triangulares sobre los inlanes
        var leftA = new Vec2(110.0, 616.0);
        var leftB = new Vec2(110.0, 706.0);
        var leftC = new Vec2(168.0, 742.0);
        var leftActiveDir = (leftC - leftA).Normalized();
        var leftNormal = new Vec2(-leftActiveDir.Y, leftActiveDir.X).Normalized();
        if (leftNormal.X < 0) leftNormal = -leftNormal; // Apunta arriba-derecha hacia el centro

        var rightA = new Vec2(442.0, 616.0);
        var rightB = new Vec2(442.0, 706.0);
        var rightC = new Vec2(384.0, 742.0);
        var rightActiveDir = (rightC - rightA).Normalized();
        var rightNormal = new Vec2(-rightActiveDir.Y, rightActiveDir.X).Normalized();
        if (rightNormal.X > 0) rightNormal = -rightNormal; // Apunta arriba-izquierda hacia el centro

        var slingshots = new List<Slingshot>
        {
            new() { Id = "SL", A = leftA, B = leftB, C = leftC, ActiveNormal = leftNormal, KickSpeed = slingshotKick, BasePoints = 150 },
            new() { Id = "SR", A = rightA, B = rightB, C = rightC, ActiveNormal = rightNormal, KickSpeed = slingshotKick, BasePoints = 150 }
        };

        // 4 Drop Targets en el banco lateral izquierdo mirando hacia el flipper derecho
        var dropTargets = new List<DropTarget>();
        Vec2 bankStart = new(57.0, 366.0);
        Vec2 bankEnd = new(96.0, 502.0);
        Vec2 bankDir = (bankEnd - bankStart).Normalized();
        Vec2 bankNormal = new Vec2(-bankDir.Y, bankDir.X).Normalized();
        if (bankNormal.X < 0) bankNormal = -bankNormal;
        double segLen = 28.0;
        double gap = 7.0;
        for (int i = 0; i < 4; i++)
        {
            Vec2 ta = bankStart + bankDir * (i * (segLen + gap));
            Vec2 tb = ta + bankDir * segLen;
            dropTargets.Add(new DropTarget
            {
                Id = $"DT{i + 1}",
                Index = i,
                A = ta,
                B = tb,
                Normal = bankNormal,
                BasePoints = 250
            });
        }

        // 3 Rollover Lanes superiores (A - I - G)
        var rollovers = new List<RolloverLane>
        {
            new() { Id = "R_A", Label = 'A', Position = new Vec2(216.0, 174.0), Radius = 19.0 },
            new() { Id = "R_I", Label = 'I', Position = new Vec2(276.0, 174.0), Radius = 19.0 },
            new() { Id = "R_G", Label = 'G', Position = new Vec2(336.0, 174.0), Radius = 19.0 }
        };

        return new TableDefinition
        {
            Id = id,
            Name = name,
            Subtitle = subtitle,
            Width = PlayfieldWidth,
            Height = PlayfieldHeight,
            Gravity = gravity,
            AirDrag = 0.035,
            MaxBallSpeed = 1950.0,
            BallRadius = 13.0,
            ShooterLaneX = shooterX,
            PlungerSpawn = new Vec2(554.0, 876.0),
            PlungerMinSpeed = 680.0,
            PlungerMaxSpeed = plungerMaxSpeed,
            DrainY = 945.0,
            FlipperLength = flipperLength,
            FlipperRadius = flipperRadius,
            FlipperRestAngleOffset = 0.44,
            FlipperActiveAngleOffset = -0.56,
            LeftFlipperPivot = new Vec2(172.0, 800.0),
            RightFlipperPivot = new Vec2(380.0, 800.0),
            MultiballSpawn = new Vec2(276.0, 232.0),
            RecommendedPalette = recommendedPalette,
            Walls = walls,
            BumperTemplates = bumpers,
            SlingshotTemplates = slingshots,
            DropTargetTemplates = dropTargets,
            RolloverTemplates = rollovers
        };
    }

    private static Vec2 ArchPoint(double cx, double cy, double rx, double ry, double angle) =>
        new(cx + Math.Cos(angle) * rx, cy + Math.Sin(angle) * ry);
}
