using System.Collections.Generic;
using FlightSim.Simulation;
using Godot;
using GodotVec3 = global::Godot.Vector3;

namespace FlightSim.GodotUi;

public sealed class BuiltAircraftVisual
{
    public Node3D Root { get; init; } = null!;
    public List<Node3D> Propellers { get; } = new();
    public List<Node3D> GearParts { get; } = new();
    public Node3D? AfterburnerCone { get; set; }
    public Node3D? NavLightLeft { get; set; }
    public Node3D? NavLightRight { get; set; }
}

public static class AircraftMeshBuilder
{
    private static StandardMaterial3D Mat(Color color, float metallic = 0.25f, float roughness = 0.45f, Color? emission = null, float emissionEnergy = 1.8f)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness
        };
        if (emission.HasValue)
        {
            m.EmissionEnabled = true;
            m.Emission = emission.Value;
            m.EmissionEnergyMultiplier = emissionEnergy;
        }
        return m;
    }

    private static MeshInstance3D Box(Node3D parent, GodotVec3 size, GodotVec3 pos, StandardMaterial3D mat, GodotVec3? rotDeg = null)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = mat,
            Position = pos
        };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        parent.AddChild(mi);
        return mi;
    }

    private static MeshInstance3D Cyl(Node3D parent, float topR, float botR, float height, GodotVec3 pos, StandardMaterial3D mat, GodotVec3? rotDeg = null, int sides = 10)
    {
        var mi = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = topR, BottomRadius = botR, Height = height, RadialSegments = sides },
            MaterialOverride = mat,
            Position = pos
        };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        parent.AddChild(mi);
        return mi;
    }

    private static void AddWheel(BuiltAircraftVisual v, GodotVec3 pos, float strutLen, float wheelR, StandardMaterial3D tireMat, StandardMaterial3D metalMat)
    {
        var pivot = new Node3D { Position = pos };
        v.Root.AddChild(pivot);
        v.GearParts.Add(pivot);

        Cyl(pivot, 0.06f, 0.06f, strutLen, new GodotVec3(0, -strutLen * 0.5f, 0), metalMat, sides: 6);
        Cyl(pivot, wheelR, wheelR, wheelR * 0.55f, new GodotVec3(0, -strutLen, 0), tireMat, new GodotVec3(0, 0, 90), sides: 8);
    }

    private static void AddNavLights(BuiltAircraftVisual v, float spanHalf, float y, float z)
    {
        var redMat = Mat(new Color("#EF4444"), 0.0f, 0.2f, new Color("#EF4444"), 3.0f);
        var greenMat = Mat(new Color("#22C55E"), 0.0f, 0.2f, new Color("#22C55E"), 3.0f);
        var strobeMat = Mat(new Color("#F8FAFC"), 0.0f, 0.2f, new Color("#E0F2FE"), 2.5f);

        v.NavLightLeft = Cyl(v.Root, 0.14f, 0.14f, 0.18f, new GodotVec3(-spanHalf, y, z), redMat, sides: 6);
        v.NavLightRight = Cyl(v.Root, 0.14f, 0.14f, 0.18f, new GodotVec3(spanHalf, y, z), greenMat, sides: 6);
        Cyl(v.Root, 0.12f, 0.12f, 0.16f, new GodotVec3(0, y + 0.4f, 4.2f), strobeMat, sides: 6);
    }

    public static BuiltAircraftVisual Build(AircraftId id)
    {
        return id switch
        {
            AircraftId.Cessna172 => BuildCessna(),
            AircraftId.TwinTurboprop => BuildTwinTurboprop(),
            AircraftId.CommercialJet => BuildCommercialJet(),
            AircraftId.TacticalFighter => BuildFighter(),
            _ => BuildCessna()
        };
    }

    private static BuiltAircraftVisual BuildCessna()
    {
        var v = new BuiltAircraftVisual { Root = new Node3D { Name = "Cessna172" } };
        var bodyWhite = Mat(new Color("#F1F5F9"), 0.15f, 0.40f);
        var stripeBlue = Mat(new Color("#1D4ED8"), 0.2f, 0.38f);
        var glassMat = Mat(new Color("#0EA5E9"), 0.65f, 0.15f);
        var darkMetal = Mat(new Color("#334155"), 0.6f, 0.35f);
        var tireMat = Mat(new Color("#1E293B"), 0.05f, 0.85f);

        // Fuselage (nose points toward -Z)
        Box(v.Root, new GodotVec3(1.25f, 1.30f, 3.6f), new GodotVec3(0, 0.0f, -0.3f), bodyWhite);
        Box(v.Root, new GodotVec3(0.92f, 0.90f, 2.8f), new GodotVec3(0, 0.08f, 2.7f), bodyWhite);
        Box(v.Root, new GodotVec3(1.30f, 0.16f, 6.2f), new GodotVec3(0, -0.18f, 0.9f), stripeBlue);
        // Nose cowling
        Cyl(v.Root, 0.56f, 0.66f, 1.25f, new GodotVec3(0, -0.05f, -2.6f), bodyWhite, new GodotVec3(90, 0, 0), sides: 10);
        // Cabin glass
        Box(v.Root, new GodotVec3(1.18f, 0.56f, 1.8f), new GodotVec3(0, 0.46f, -0.55f), glassMat);
        // High wing & struts
        Box(v.Root, new GodotVec3(11.0f, 0.18f, 1.55f), new GodotVec3(0, 0.86f, -0.25f), bodyWhite);
        Box(v.Root, new GodotVec3(11.02f, 0.08f, 0.42f), new GodotVec3(0, 0.92f, -0.25f), stripeBlue);
        Box(v.Root, new GodotVec3(0.08f, 1.45f, 0.12f), new GodotVec3(-2.15f, 0.18f, -0.25f), darkMetal, new GodotVec3(0, 0, -52));
        Box(v.Root, new GodotVec3(0.08f, 1.45f, 0.12f), new GodotVec3(2.15f, 0.18f, -0.25f), darkMetal, new GodotVec3(0, 0, 52));
        // Tail
        Box(v.Root, new GodotVec3(3.4f, 0.12f, 0.78f), new GodotVec3(0, 0.18f, 3.85f), bodyWhite);
        Box(v.Root, new GodotVec3(0.14f, 1.65f, 1.15f), new GodotVec3(0, 0.95f, 3.7f), stripeBlue);

        // Propeller
        var prop = new Node3D { Position = new GodotVec3(0, -0.05f, -3.32f) };
        Box(prop, new GodotVec3(1.92f, 0.14f, 0.05f), GodotVec3.Zero, darkMetal);
        Cyl(prop, 0.16f, 0.18f, 0.25f, new GodotVec3(0, 0, -0.08f), stripeBlue, new GodotVec3(90, 0, 0), sides: 8);
        v.Root.AddChild(prop);
        v.Propellers.Add(prop);

        // Fixed gear
        AddWheel(v, new GodotVec3(0, -0.52f, -2.0f), 0.78f, 0.22f, tireMat, darkMetal);
        AddWheel(v, new GodotVec3(-1.25f, -0.46f, 0.2f), 0.85f, 0.26f, tireMat, darkMetal);
        AddWheel(v, new GodotVec3(1.25f, -0.46f, 0.2f), 0.85f, 0.26f, tireMat, darkMetal);
        AddNavLights(v, 5.5f, 0.88f, -0.25f);
        return v;
    }

    private static BuiltAircraftVisual BuildTwinTurboprop()
    {
        var v = new BuiltAircraftVisual { Root = new Node3D { Name = "TwinTurboprop" } };
        var bodyMat = Mat(new Color("#E2E8F0"), 0.25f, 0.36f);
        var accentMat = Mat(new Color("#0284C7"), 0.25f, 0.38f);
        var glassMat = Mat(new Color("#0F172A"), 0.8f, 0.12f);
        var metalMat = Mat(new Color("#475569"), 0.65f, 0.32f);
        var tireMat = Mat(new Color("#1E293B"), 0.05f, 0.85f);

        // Fuselage
        Cyl(v.Root, 1.15f, 1.15f, 9.6f, new GodotVec3(0, 0, 0), bodyMat, new GodotVec3(90, 0, 0), sides: 12);
        Cyl(v.Root, 0.45f, 1.15f, 2.2f, new GodotVec3(0, -0.05f, -5.9f), bodyMat, new GodotVec3(90, 0, 0), sides: 10);
        Cyl(v.Root, 1.15f, 0.35f, 3.2f, new GodotVec3(0, 0.22f, 6.4f), bodyMat, new GodotVec3(90, 0, 0), sides: 10);
        Box(v.Root, new GodotVec3(2.34f, 0.28f, 10.5f), new GodotVec3(0, 0.08f, 0.1f), accentMat);
        // Cockpit glass
        Box(v.Root, new GodotVec3(1.45f, 0.52f, 1.2f), new GodotVec3(0, 0.56f, -4.85f), glassMat, new GodotVec3(-24, 0, 0));
        // High wing
        Box(v.Root, new GodotVec3(16.8f, 0.26f, 2.1f), new GodotVec3(0, 1.05f, -0.3f), bodyMat);
        // T-tail
        Box(v.Root, new GodotVec3(0.28f, 3.2f, 2.2f), new GodotVec3(0, 2.1f, 6.4f), accentMat);
        Box(v.Root, new GodotVec3(5.6f, 0.20f, 1.25f), new GodotVec3(0, 3.65f, 6.7f), bodyMat);

        // Twin engine nacelles + spinning props
        foreach (float side in new[] { -3.1f, 3.1f })
        {
            Cyl(v.Root, 0.50f, 0.52f, 3.4f, new GodotVec3(side, 0.72f, -1.2f), metalMat, new GodotVec3(90, 0, 0), sides: 10);
            var prop = new Node3D { Position = new GodotVec3(side, 0.72f, -3.05f) };
            Box(prop, new GodotVec3(2.6f, 0.16f, 0.06f), GodotVec3.Zero, tireMat);
            Box(prop, new GodotVec3(0.16f, 2.6f, 0.06f), GodotVec3.Zero, tireMat);
            v.Root.AddChild(prop);
            v.Propellers.Add(prop);
        }

        // Retractable tricycle gear
        AddWheel(v, new GodotVec3(0, -0.9f, -4.5f), 1.1f, 0.30f, tireMat, metalMat);
        AddWheel(v, new GodotVec3(-1.8f, -0.9f, 0.4f), 1.1f, 0.36f, tireMat, metalMat);
        AddWheel(v, new GodotVec3(1.8f, -0.9f, 0.4f), 1.1f, 0.36f, tireMat, metalMat);
        AddNavLights(v, 8.4f, 1.05f, -0.3f);
        return v;
    }

    private static BuiltAircraftVisual BuildCommercialJet()
    {
        var v = new BuiltAircraftVisual { Root = new Node3D { Name = "A320Jet" } };
        var bodyMat = Mat(new Color("#F8FAFC"), 0.25f, 0.30f);
        var liveryMat = Mat(new Color("#0369A1"), 0.35f, 0.32f);
        var accentMat = Mat(new Color("#38BDF8"), 0.3f, 0.32f);
        var glassMat = Mat(new Color("#0F172A"), 0.85f, 0.12f);
        var metalMat = Mat(new Color("#64748B"), 0.75f, 0.28f);
        var tireMat = Mat(new Color("#1E293B"), 0.05f, 0.85f);

        // Fuselage
        Cyl(v.Root, 1.85f, 1.85f, 16.5f, new GodotVec3(0, 0, 0), bodyMat, new GodotVec3(90, 0, 0), sides: 14);
        Cyl(v.Root, 0.52f, 1.85f, 3.6f, new GodotVec3(0, -0.1f, -10.05f), bodyMat, new GodotVec3(90, 0, 0), sides: 12);
        Cyl(v.Root, 1.85f, 0.45f, 5.2f, new GodotVec3(0, 0.35f, 10.85f), bodyMat, new GodotVec3(90, 0, 0), sides: 12);
        Box(v.Root, new GodotVec3(3.75f, 0.35f, 17.5f), new GodotVec3(0, 0.12f, 0.2f), accentMat);
        // Cockpit windows
        Box(v.Root, new GodotVec3(2.15f, 0.62f, 1.35f), new GodotVec3(0, 0.82f, -8.55f), glassMat, new GodotVec3(-28, 0, 0));

        // Swept wings + winglets
        Box(v.Root, new GodotVec3(12.2f, 0.32f, 3.1f), new GodotVec3(-5.8f, -0.58f, 1.1f), bodyMat, new GodotVec3(0, -24, 3));
        Box(v.Root, new GodotVec3(12.2f, 0.32f, 3.1f), new GodotVec3(5.8f, -0.58f, 1.1f), bodyMat, new GodotVec3(0, 24, -3));
        Box(v.Root, new GodotVec3(0.22f, 1.45f, 0.95f), new GodotVec3(-11.4f, 0.28f, 3.3f), liveryMat, new GodotVec3(0, 0, 14));
        Box(v.Root, new GodotVec3(0.22f, 1.45f, 0.95f), new GodotVec3(11.4f, 0.28f, 3.3f), liveryMat, new GodotVec3(0, 0, -14));

        // Twin underwing turbofans
        foreach (float side in new[] { -4.4f, 4.4f })
        {
            Cyl(v.Root, 0.92f, 0.88f, 3.8f, new GodotVec3(side, -1.48f, -0.6f), metalMat, new GodotVec3(90, 0, 0), sides: 12);
            Cyl(v.Root, 0.82f, 0.82f, 0.3f, new GodotVec3(side, -1.48f, -2.5f), liveryMat, new GodotVec3(90, 0, 0), sides: 10);
        }

        // Tailfin & horizontal stabilizers
        Box(v.Root, new GodotVec3(0.36f, 4.8f, 3.3f), new GodotVec3(0, 2.8f, 10.6f), liveryMat, new GodotVec3(22, 0, 0));
        Box(v.Root, new GodotVec3(9.4f, 0.22f, 1.8f), new GodotVec3(0, 0.62f, 10.8f), bodyMat);

        // Retractable gear
        AddWheel(v, new GodotVec3(0, -1.4f, -7.8f), 1.6f, 0.38f, tireMat, metalMat);
        AddWheel(v, new GodotVec3(-2.6f, -1.4f, 0.6f), 1.6f, 0.48f, tireMat, metalMat);
        AddWheel(v, new GodotVec3(2.6f, -1.4f, 0.6f), 1.6f, 0.48f, tireMat, metalMat);
        AddNavLights(v, 11.4f, 0.6f, 3.3f);
        return v;
    }

    private static BuiltAircraftVisual BuildFighter()
    {
        var v = new BuiltAircraftVisual { Root = new Node3D { Name = "F16Fighter" } };
        var hullDark = Mat(new Color("#475569"), 0.55f, 0.38f);
        var hullLight = Mat(new Color("#64748B"), 0.45f, 0.42f);
        var canopyMat = Mat(new Color("#F59E0B"), 0.78f, 0.14f);
        var exhaustMat = Mat(new Color("#1E293B"), 0.85f, 0.30f);
        var flameMat = Mat(new Color("#FB923C"), 0.0f, 0.1f, new Color("#F97316"), 4.2f);
        var tireMat = Mat(new Color("#0F172A"), 0.05f, 0.85f);

        // Sleek fuselage
        Cyl(v.Root, 0.78f, 0.92f, 10.2f, new GodotVec3(0, 0, 0), hullDark, new GodotVec3(90, 0, 0), sides: 10);
        Cyl(v.Root, 0.08f, 0.78f, 4.4f, new GodotVec3(0, -0.05f, -7.3f), hullLight, new GodotVec3(90, 0, 0), sides: 10);
        // Underbelly intake
        Box(v.Root, new GodotVec3(1.15f, 0.68f, 4.8f), new GodotVec3(0, -0.68f, -1.8f), hullLight);
        // Bubble canopy
        Box(v.Root, new GodotVec3(0.95f, 0.72f, 3.2f), new GodotVec3(0, 0.66f, -2.5f), canopyMat, new GodotVec3(-8, 0, 0));

        // Delta / swept fighter wings
        Box(v.Root, new GodotVec3(4.8f, 0.14f, 3.4f), new GodotVec3(-2.6f, 0.0f, 0.9f), hullLight, new GodotVec3(0, -34, 0));
        Box(v.Root, new GodotVec3(4.8f, 0.14f, 3.4f), new GodotVec3(2.6f, 0.0f, 0.9f), hullLight, new GodotVec3(0, 34, 0));
        // Wingtip missile rails
        Cyl(v.Root, 0.09f, 0.09f, 2.8f, new GodotVec3(-4.7f, 0.0f, 1.9f), exhaustMat, new GodotVec3(90, 0, 0), sides: 6);
        Cyl(v.Root, 0.09f, 0.09f, 2.8f, new GodotVec3(4.7f, 0.0f, 1.9f), exhaustMat, new GodotVec3(90, 0, 0), sides: 6);

        // Twin angled tail fins & elevators
        Box(v.Root, new GodotVec3(0.16f, 2.3f, 2.0f), new GodotVec3(-0.78f, 1.25f, 4.2f), hullDark, new GodotVec3(16, 0, 18));
        Box(v.Root, new GodotVec3(0.16f, 2.3f, 2.0f), new GodotVec3(0.78f, 1.25f, 4.2f), hullDark, new GodotVec3(16, 0, -18));
        Box(v.Root, new GodotVec3(5.6f, 0.14f, 1.4f), new GodotVec3(0, -0.05f, 4.6f), hullLight);

        // Nozzle & dynamic afterburner cone
        Cyl(v.Root, 0.58f, 0.72f, 1.2f, new GodotVec3(0, 0, 5.5f), exhaustMat, new GodotVec3(90, 0, 0), sides: 10);
        var flame = Cyl(v.Root, 0.48f, 0.06f, 4.4f, new GodotVec3(0, 0, 8.1f), flameMat, new GodotVec3(90, 0, 0), sides: 10);
        flame.Visible = false;
        v.AfterburnerCone = flame;

        // Retractable gear
        AddWheel(v, new GodotVec3(0, -0.82f, -3.5f), 1.15f, 0.25f, tireMat, exhaustMat);
        AddWheel(v, new GodotVec3(-1.35f, -0.78f, 0.9f), 1.18f, 0.30f, tireMat, exhaustMat);
        AddWheel(v, new GodotVec3(1.35f, -0.78f, 0.9f), 1.18f, 0.30f, tireMat, exhaustMat);
        AddNavLights(v, 4.7f, 0.08f, 1.9f);
        return v;
    }

    public static Node3D BuildTargetDrone()
    {
        var root = new Node3D { Name = "TargetDrone" };
        var bodyMat = Mat(new Color("#EF4444"), 0.35f, 0.35f, new Color("#DC2626"), 2.2f);
        var wingMat = Mat(new Color("#FACC15"), 0.2f, 0.4f, new Color("#F59E0B"), 1.6f);
        Box(root, new GodotVec3(1.8f, 1.2f, 8.5f), GodotVec3.Zero, bodyMat);
        Box(root, new GodotVec3(12.0f, 0.25f, 2.2f), new GodotVec3(0, 0.2f, 0.5f), wingMat);
        Box(root, new GodotVec3(0.3f, 2.8f, 1.8f), new GodotVec3(0, 1.5f, 3.4f), wingMat);
        return root;
    }
}
