using System;
using System.Collections.Generic;
using FlightSim.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;
using GodotVec3 = global::Godot.Vector3;

namespace FlightSim.GodotUi;

public enum CameraMode
{
    Cockpit = 0,
    Chase = 1,
    Tower = 2
}

public sealed partial class FlightWorld3D : Node3D
{
    private WorldEnvironment _env = null!;
    private ProceduralSkyMaterial _skyMat = null!;
    private DirectionalLight3D _sun = null!;
    private Camera3D _camera = null!;
    private Node3D _terrainRoot = null!;
    private Node3D _airportsRoot = null!;
    private Node3D _cloudsRoot = null!;
    private Node3D _cityRoot = null!;
    private Node3D _targetsRoot = null!;
    private Node3D _trafficRoot = null!;
    private MeshInstance3D _ocean = null!;

    private BuiltAircraftVisual? _aircraftVisual;
    private AircraftId _currentAircraftId = (AircraftId)(-1);
    private string _currentRegionId = "";
    private readonly List<StandardMaterial3D[]> _papiMatsPerAirport = new();
    private readonly List<StandardMaterial3D> _nightLightMats = new();
    private readonly List<Node3D> _targetNodes = new();
    private readonly List<Node3D> _trafficNodes = new();

    private GodotVec3 _chaseCamPos = new(0, 40, 60);
    private float _orbitYawOffset;
    private float _orbitPitchOffset = 0.22f;
    private float _orbitDistFactor = 1.0f;
    private bool _isOrbitDragging;

    public CameraMode CamMode { get; set; } = CameraMode.Chase;
    public bool ReducedMotion { get; set; }
    public Camera3D ActiveCamera => _camera;

    public override void _Ready()
    {
        _skyMat = new ProceduralSkyMaterial();
        var envRes = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.55f,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            FogDensity = 0.00012f
        };
        _env = new WorldEnvironment { Environment = envRes };
        AddChild(_env);

        _sun = new DirectionalLight3D
        {
            ShadowEnabled = false,
            LightEnergy = 1.25f
        };
        AddChild(_sun);

        _camera = new Camera3D
        {
            Current = true,
            Fov = 68.0f,
            Near = 0.4f,
            Far = 26000.0f
        };
        AddChild(_camera);

        _terrainRoot = new Node3D { Name = "TerrainRoot" };
        _airportsRoot = new Node3D { Name = "AirportsRoot" };
        _cloudsRoot = new Node3D { Name = "CloudsRoot" };
        _cityRoot = new Node3D { Name = "CityRoot" };
        _targetsRoot = new Node3D { Name = "TargetsRoot" };
        _trafficRoot = new Node3D { Name = "TrafficRoot" };
        AddChild(_terrainRoot);
        AddChild(_airportsRoot);
        AddChild(_cloudsRoot);
        AddChild(_cityRoot);
        AddChild(_targetsRoot);
        AddChild(_trafficRoot);

        // Large lightweight ocean plane at y = 0
        var oceanMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("#0C4A6E"),
            Roughness = 0.22f,
            Metallic = 0.35f
        };
        _ocean = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new GodotVec2(24000, 24000), SubdivideWidth = 1, SubdivideDepth = 1 },
            MaterialOverride = oceanMat,
            Position = new GodotVec3(0, 0, 0)
        };
        AddChild(_ocean);

        BuildClouds();
    }

    public void CycleCamera()
    {
        CamMode = (CameraMode)(((int)CamMode + 1) % 3);
    }

    public void HandleOrbitInput(InputEvent @event)
    {
        if (CamMode != CameraMode.Chase) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right)
            {
                _isOrbitDragging = mb.Pressed;
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                _orbitDistFactor = Math.Max(0.55f, _orbitDistFactor - 0.12f);
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                _orbitDistFactor = Math.Min(2.4f, _orbitDistFactor + 0.12f);
            }
        }
        else if (@event is InputEventMouseMotion mm && _isOrbitDragging)
        {
            _orbitYawOffset -= mm.Relative.X * 0.008f;
            _orbitPitchOffset = Math.Clamp(_orbitPitchOffset + mm.Relative.Y * 0.006f, -0.35f, 0.95f);
        }
    }

    public void ResetOrbit()
    {
        _orbitYawOffset = 0.0f;
        _orbitPitchOffset = 0.22f;
        _orbitDistFactor = 1.0f;
    }

    public void SyncWorld(FlightSession sim, double delta)
    {
        if (_currentRegionId != sim.Region.Id)
        {
            _currentRegionId = sim.Region.Id;
            RebuildRegion(sim.Region);
        }

        if (_currentAircraftId != sim.Spec.Id)
        {
            _currentAircraftId = sim.Spec.Id;
            RebuildAircraft(sim.Spec.Id);
        }

        ApplyAtmosphere(sim.Time, sim.Weather, sim.Region.HasOcean);
        UpdateAircraftTransform(sim, delta);
        UpdatePapiLights(sim);
        UpdateTacticalTargets(sim);
        UpdateAmbientTrafficNodes(sim);
        UpdateCamera(sim, delta);
    }

    private void RebuildAircraft(AircraftId id)
    {
        if (_aircraftVisual != null)
        {
            _aircraftVisual.Root.QueueFree();
            _aircraftVisual = null;
        }
        _aircraftVisual = AircraftMeshBuilder.Build(id);
        AddChild(_aircraftVisual.Root);
    }

    private void RebuildRegion(RegionDef region)
    {
        ClearChildren(_terrainRoot);
        ClearChildren(_airportsRoot);
        ClearChildren(_cityRoot);
        _papiMatsPerAirport.Clear();
        _nightLightMats.Clear();

        _ocean.Visible = region.HasOcean;
        BuildTerrainMesh(region);
        BuildAirports(region);
        if (region.HasCitySkyline) BuildCitySkyline(region);
    }

    private void BuildTerrainMesh(RegionDef region)
    {
        const int grid = 84; // lightweight, crisp 16x16 km mesh for gl_compatibility
        const float half = (float)RegionCatalog.HalfWorldSizeM;
        float step = (half * 2.0f) / grid;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var heights = new float[grid + 1, grid + 1];
        for (int iz = 0; iz <= grid; iz++)
        {
            float z = -half + iz * step;
            for (int ix = 0; ix <= grid; ix++)
            {
                float x = -half + ix * step;
                heights[ix, iz] = (float)RegionCatalog.SampleTerrainHeight(region, x, z);
            }
        }

        for (int iz = 0; iz < grid; iz++)
        {
            float z0 = -half + iz * step;
            float z1 = z0 + step;
            for (int ix = 0; ix < grid; ix++)
            {
                float x0 = -half + ix * step;
                float x1 = x0 + step;

                var v00 = new GodotVec3(x0, heights[ix, iz], z0);
                var v10 = new GodotVec3(x1, heights[ix + 1, iz], z0);
                var v01 = new GodotVec3(x0, heights[ix, iz + 1], z1);
                var v11 = new GodotVec3(x1, heights[ix + 1, iz + 1], z1);

                AddTri(st, v00, v10, v11, BiomeColor(region, (v00.Y + v10.Y + v11.Y) / 3.0f));
                AddTri(st, v00, v11, v01, BiomeColor(region, (v00.Y + v11.Y + v01.Y) / 3.0f));
            }
        }

        st.GenerateNormals();
        var mesh = st.Commit();
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.92f,
            Metallic = 0.02f
        };
        _terrainRoot.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
    }

    private static void AddTri(SurfaceTool st, GodotVec3 a, GodotVec3 b, GodotVec3 c, Color col)
    {
        st.SetColor(col); st.AddVertex(a);
        st.SetColor(col); st.AddVertex(b);
        st.SetColor(col); st.AddVertex(c);
    }

    private static Color BiomeColor(RegionDef region, float h)
    {
        return region.BiomeStyle switch
        {
            "alpine" => h > 1020f ? new Color("#E2E8F0")
                : h > 720f ? new Color("#64748B")
                : h > 440f ? new Color("#4D7C5A")
                : new Color("#3A6B4A"),
            "desert" => h > 1340f ? new Color("#C2410C")
                : h > 1060f ? new Color("#B45309")
                : h > 900f ? new Color("#9A3412")
                : new Color("#7C2D12"),
            "tropical" => h < 2f ? new Color("#D6C79C")
                : h < 26f ? new Color("#EAB308").Lerp(new Color("#4D7C0F"), (h - 2f) / 24f)
                : h < 120f ? new Color("#15803D")
                : new Color("#365314"),
            "metro" => h < 2f ? new Color("#475569")
                : h < 45f ? new Color("#334155")
                : new Color("#3F6212"),
            "island" => h < 3f ? new Color("#C4B58D")
                : h < 70f ? new Color("#3F6E44")
                : new Color("#57534E"),
            _ => h < 4f ? new Color("#C8BA8A")
                : h < 55f ? new Color("#3D7A47")
                : h < 145f ? new Color("#4D6E48")
                : new Color("#64748B")
        };
    }

    private void BuildAirports(RegionDef region)
    {
        var asphaltMat = new StandardMaterial3D { AlbedoColor = new Color("#1E293B"), Roughness = 0.88f };
        var apronMat = new StandardMaterial3D { AlbedoColor = new Color("#334155"), Roughness = 0.90f };
        var whitePaint = new StandardMaterial3D { AlbedoColor = new Color("#F8FAFC"), Roughness = 0.65f };
        var hangarMat = new StandardMaterial3D { AlbedoColor = new Color("#94A3B8"), Roughness = 0.72f };
        var roofMat = new StandardMaterial3D { AlbedoColor = new Color("#1D4ED8"), Roughness = 0.55f };
        var towerGlass = new StandardMaterial3D
        {
            AlbedoColor = new Color("#38BDF8"),
            EmissionEnabled = true,
            Emission = new Color("#38BDF8"),
            EmissionEnergyMultiplier = 1.6f
        };
        _nightLightMats.Add(towerGlass);

        foreach (var ap in region.Airports)
        {
            var rwy = ap.Runway;
            var group = new Node3D
            {
                Position = new GodotVec3((float)rwy.CenterX, (float)rwy.ElevationM, (float)rwy.CenterZ),
                RotationDegrees = new GodotVec3(0, -(float)rwy.HeadingDeg, 0)
            };
            _airportsRoot.AddChild(group);

            float len = (float)rwy.LengthM;
            float wid = (float)rwy.WidthM;

            // Runway strip
            AddBox(group, new GodotVec3(wid, 0.35f, len), new GodotVec3(0, 0.14f, 0), asphaltMat);
            // Side apron
            AddBox(group, new GodotVec3(95f, 0.28f, len * 0.45f), new GodotVec3(wid * 0.5f + 62f, 0.09f, 0), apronMat);

            // Centerline dashes
            for (float z = -len * 0.44f; z <= len * 0.44f; z += 75f)
            {
                AddBox(group, new GodotVec3(1.8f, 0.08f, 34f), new GodotVec3(0, 0.34f, z), whitePaint);
            }

            // Threshold zebra bars (start = +Z end in local runway coords because forward = -Z)
            for (float x = -wid * 0.38f; x <= wid * 0.38f; x += 6.2f)
            {
                AddBox(group, new GodotVec3(3.0f, 0.09f, 32f), new GodotVec3(x, 0.34f, len * 0.5f - 28f), whitePaint);
                AddBox(group, new GodotVec3(3.0f, 0.09f, 32f), new GodotVec3(x, 0.34f, -len * 0.5f + 28f), whitePaint);
            }

            // Control tower & hangars
            AddBox(group, new GodotVec3(14f, 36f, 14f), new GodotVec3(wid * 0.5f + 108f, 18f, 18f), hangarMat);
            AddBox(group, new GodotVec3(22f, 8f, 22f), new GodotVec3(wid * 0.5f + 108f, 39f, 18f), towerGlass);
            AddBox(group, new GodotVec3(24f, 3f, 24f), new GodotVec3(wid * 0.5f + 108f, 44.5f, 18f), roofMat);
            AddBox(group, new GodotVec3(42f, 14f, 32f), new GodotVec3(wid * 0.5f + 98f, 7f, -95f), hangarMat);
            AddBox(group, new GodotVec3(44f, 2.5f, 34f), new GodotVec3(wid * 0.5f + 98f, 15f, -95f), roofMat);
            AddBox(group, new GodotVec3(38f, 12f, 28f), new GodotVec3(wid * 0.5f + 96f, 6f, 110f), hangarMat);

            // Runway edge lights + ALS approach light bar
            var edgeMat = new StandardMaterial3D
            {
                AlbedoColor = new Color("#FEF08A"),
                EmissionEnabled = true,
                Emission = new Color("#FACC15"),
                EmissionEnergyMultiplier = 2.4f
            };
            var alsMat = new StandardMaterial3D
            {
                AlbedoColor = new Color("#FFFFFF"),
                EmissionEnabled = true,
                Emission = new Color("#E0F2FE"),
                EmissionEnergyMultiplier = 3.0f
            };
            _nightLightMats.Add(edgeMat);
            _nightLightMats.Add(alsMat);

            for (float z = -len * 0.48f; z <= len * 0.48f; z += 140f)
            {
                AddBox(group, new GodotVec3(1.5f, 1.5f, 1.5f), new GodotVec3(-wid * 0.5f - 3.0f, 1.0f, z), edgeMat);
                AddBox(group, new GodotVec3(1.5f, 1.5f, 1.5f), new GodotVec3(wid * 0.5f + 3.0f, 1.0f, z), edgeMat);
            }
            for (int a = 1; a <= 7; a++)
            {
                float az = len * 0.5f + a * 68f;
                AddBox(group, new GodotVec3(a % 2 == 0 ? 18f : 8f, 1.6f, 2.4f), new GodotVec3(0, 1.6f, az), alsMat);
            }

            // 4 live 3D PAPI light boxes beside touchdown zone (left side)
            float tdzZ = len * 0.5f - (float)Math.Min(300.0, rwy.LengthM * 0.22);
            var papiArr = new StandardMaterial3D[4];
            for (int p = 0; p < 4; p++)
            {
                var pMat = new StandardMaterial3D
                {
                    AlbedoColor = new Color("#FFFFFF"),
                    EmissionEnabled = true,
                    Emission = new Color("#FFFFFF"),
                    EmissionEnergyMultiplier = 5.0f
                };
                papiArr[p] = pMat;
                AddBox(group, new GodotVec3(4.5f, 3.2f, 3.0f), new GodotVec3(-wid * 0.5f - 14f - p * 8.5f, 2.2f, tdzZ), pMat);
            }
            _papiMatsPerAirport.Add(papiArr);
        }
    }

    private void BuildCitySkyline(RegionDef region)
    {
        var rng = new Random(region.Seed + 99);
        var bldMat = new StandardMaterial3D { AlbedoColor = new Color("#1E293B"), Roughness = 0.72f };
        var litMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("#FDE68A"),
            EmissionEnabled = true,
            Emission = new Color("#F59E0B"),
            EmissionEnergyMultiplier = 1.8f
        };
        _nightLightMats.Add(litMat);

        for (int i = 0; i < 65; i++)
        {
            float x = (float)(-2600 + rng.NextDouble() * 5200);
            float z = (float)(-2800 + rng.NextDouble() * 5200);
            // Keep clear of central airport corridor
            if (Math.Abs(x) < 620f && Math.Abs(z) < 2000f) continue;

            float w = 36f + (float)rng.NextDouble() * 58f;
            float d = 36f + (float)rng.NextDouble() * 58f;
            float h = 38f + (float)rng.NextDouble() * 190f;
            float baseY = (float)RegionCatalog.SampleTerrainHeight(region, x, z);
            if (baseY < 1f) continue;

            AddBox(_cityRoot, new GodotVec3(w, h, d), new GodotVec3(x, baseY + h * 0.5f, z), bldMat);
            AddBox(_cityRoot, new GodotVec3(w * 0.78f, h * 0.08f, d * 0.78f), new GodotVec3(x, baseY + h * 0.92f, z), litMat);
        }
    }

    private void BuildClouds()
    {
        var rng = new Random(777);
        var cloudMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.97f, 1.0f, 0.80f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 1.0f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        for (int i = 0; i < 28; i++)
        {
            float x = (float)(-6500 + rng.NextDouble() * 13000);
            float z = (float)(-6500 + rng.NextDouble() * 13000);
            float y = 620f + (float)rng.NextDouble() * 980f;
            float sx = 280f + (float)rng.NextDouble() * 340f;
            float sz = 210f + (float)rng.NextDouble() * 260f;
            float sy = 42f + (float)rng.NextDouble() * 36f;

            var mi = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new GodotVec3(sx, sy, sz) },
                MaterialOverride = cloudMat,
                Position = new GodotVec3(x, y, z)
            };
            _cloudsRoot.AddChild(mi);
        }
    }

    private void ApplyAtmosphere(TimeOfDay time, WeatherKind weather, bool hasOcean)
    {
        Color top;
        Color horizon;
        float sunPitch;
        float sunEnergy;
        Color sunColor;
        float nightBoost;

        switch (time)
        {
            case TimeOfDay.Atardecer:
                top = new Color("#1E3A5F");
                horizon = new Color("#FB923C");
                sunPitch = -11f;
                sunEnergy = 0.95f;
                sunColor = new Color("#FDBA74");
                nightBoost = 1.6f;
                break;
            case TimeOfDay.Noche:
                top = new Color("#020617");
                horizon = new Color("#0F172A");
                sunPitch = -42f;
                sunEnergy = 0.24f;
                sunColor = new Color("#93C5FD");
                nightBoost = 3.2f;
                break;
            default:
                top = new Color("#0369A1");
                horizon = new Color("#BAE6FD");
                sunPitch = -48f;
                sunEnergy = 1.32f;
                sunColor = new Color("#FFFBEB");
                nightBoost = 0.65f;
                break;
        }

        float fogDensity = weather switch
        {
            WeatherKind.Nublado => 0.00024f,
            WeatherKind.NieblaILS => 0.00085f,
            WeatherKind.Tormenta => 0.00052f,
            _ => 0.00009f
        };

        if (weather is WeatherKind.Nublado or WeatherKind.Tormenta)
        {
            top = top.Lerp(new Color("#334155"), 0.55f);
            horizon = horizon.Lerp(new Color("#64748B"), 0.60f);
            sunEnergy *= weather == WeatherKind.Tormenta ? 0.50f : 0.72f;
        }
        else if (weather == WeatherKind.NieblaILS)
        {
            horizon = horizon.Lerp(new Color("#94A3B8"), 0.75f);
        }

        _skyMat.SkyTopColor = top;
        _skyMat.SkyHorizonColor = horizon;
        _skyMat.GroundHorizonColor = horizon.Darkened(0.35f);
        _skyMat.GroundBottomColor = top.Darkened(0.65f);

        _sun.RotationDegrees = new GodotVec3(sunPitch, 32f, 0);
        _sun.LightEnergy = sunEnergy;
        _sun.LightColor = sunColor;

        _env.Environment.FogLightColor = horizon;
        _env.Environment.FogDensity = fogDensity;
        _env.Environment.AmbientLightEnergy = time == TimeOfDay.Noche ? 0.28f : 0.58f;

        _cloudsRoot.Visible = weather != WeatherKind.Despejado || true;
        foreach (var mat in _nightLightMats)
        {
            mat.EmissionEnergyMultiplier = nightBoost * 1.4f;
        }

        if (hasOcean)
        {
            var oMat = (StandardMaterial3D)_ocean.MaterialOverride;
            oMat.AlbedoColor = time == TimeOfDay.Noche ? new Color("#082F49") : new Color("#0369A1");
        }
    }

    private void UpdateAircraftTransform(FlightSession sim, double delta)
    {
        if (_aircraftVisual == null) return;
        var root = _aircraftVisual.Root;
        root.Visible = CamMode != CameraMode.Cockpit;

        var replaySample = sim.IsReplaying ? sim.CurrentReplaySample : null;
        if (replaySample != null)
        {
            var rp = replaySample.Pos;
            var rFrame = AttitudeFrame.FromEuler(replaySample.HeadingDeg, replaySample.PitchDeg, replaySample.RollDeg);
            root.Position = new GodotVec3((float)rp.X, (float)rp.Y, (float)rp.Z);
            var rBasis = new Basis(
                new GodotVec3((float)rFrame.Right.X, (float)rFrame.Right.Y, (float)rFrame.Right.Z),
                new GodotVec3((float)rFrame.Up.X, (float)rFrame.Up.Y, (float)rFrame.Up.Z),
                new GodotVec3((float)(-rFrame.Forward.X), (float)(-rFrame.Forward.Y), (float)(-rFrame.Forward.Z)));
            root.Basis = rBasis.Orthonormalized();
            if (sim.Spec.HasRetractableGear)
            {
                foreach (var g in _aircraftVisual.GearParts)
                {
                    g.Visible = replaySample.GearDown;
                    g.Scale = new GodotVec3(1f, replaySample.GearDown ? 1f : 0.1f, 1f);
                }
            }
            return;
        }

        var p = sim.Position;
        root.Position = new GodotVec3((float)p.X, (float)p.Y, (float)p.Z);

        // Build orthonormal Godot Basis from FlightSim attitude frame (Godot -Z is Forward, +X Right, +Y Up)
        var r = sim.Attitude.Right;
        var u = sim.Attitude.Up;
        var f = sim.Attitude.Forward;
        var basis = new Basis(
            new GodotVec3((float)r.X, (float)r.Y, (float)r.Z),
            new GodotVec3((float)u.X, (float)u.Y, (float)u.Z),
            new GodotVec3((float)(-f.X), (float)(-f.Y), (float)(-f.Z)));
        root.Basis = basis.Orthonormalized();

        // Spin propellers
        float spin = (float)(sim.EngineRpm * 42.0 * delta);
        foreach (var prop in _aircraftVisual.Propellers)
        {
            prop.RotateZ(spin);
        }

        // Retract/extend gear visually
        if (sim.Spec.HasRetractableGear)
        {
            bool showGear = sim.GearPosition > 0.15;
            foreach (var g in _aircraftVisual.GearParts)
            {
                g.Visible = showGear;
                g.Scale = new GodotVec3(1f, (float)Math.Max(0.1, sim.GearPosition), 1f);
            }
        }

        // Fighter afterburner cone
        if (_aircraftVisual.AfterburnerCone != null)
        {
            _aircraftVisual.AfterburnerCone.Visible = sim.AfterburnerActive;
            if (sim.AfterburnerActive)
            {
                float pulse = 0.85f + 0.25f * MathF.Sin((float)(sim.ElapsedTimeSec * 38.0));
                _aircraftVisual.AfterburnerCone.Scale = new GodotVec3(1f, pulse, 1f);
            }
        }
    }

    private void UpdatePapiLights(FlightSession sim)
    {
        int whiteCount = sim.Nav.PapiWhiteCount;
        var whiteCol = new Color("#FFFFFF");
        var redCol = new Color("#EF4444");

        foreach (var papi in _papiMatsPerAirport)
        {
            for (int i = 0; i < 4; i++)
            {
                bool isWhite = i < whiteCount;
                var c = isWhite ? whiteCol : redCol;
                papi[i].AlbedoColor = c;
                papi[i].Emission = c;
                papi[i].EmissionEnergyMultiplier = 5.5f;
            }
        }
    }

    private void UpdateTacticalTargets(FlightSession sim)
    {
        if (!sim.IsTacticalMission)
        {
            if (_targetNodes.Count > 0)
            {
                ClearChildren(_targetsRoot);
                _targetNodes.Clear();
            }
            return;
        }

        while (_targetNodes.Count < sim.TacticalTargets.Count)
        {
            var node = AircraftMeshBuilder.BuildTargetDrone();
            _targetsRoot.AddChild(node);
            _targetNodes.Add(node);
        }

        for (int i = 0; i < sim.TacticalTargets.Count; i++)
        {
            var t = sim.TacticalTargets[i];
            var node = _targetNodes[i];
            node.Visible = !t.Intercepted;
            if (!t.Intercepted)
            {
                node.Position = new GodotVec3((float)t.Position.X, (float)t.Position.Y, (float)t.Position.Z);
                node.RotationDegrees = new GodotVec3(0, -(float)t.HeadingDeg, 0);
            }
        }
    }

    private void UpdateAmbientTrafficNodes(FlightSession sim)
    {
        while (_trafficNodes.Count < sim.AmbientTraffic.Count)
        {
            var node = BuildTrafficMarker();
            _trafficRoot.AddChild(node);
            _trafficNodes.Add(node);
        }

        for (int i = 0; i < _trafficNodes.Count; i++)
        {
            bool active = i < sim.AmbientTraffic.Count;
            _trafficNodes[i].Visible = active;
            if (!active) continue;
            var t = sim.AmbientTraffic[i];
            _trafficNodes[i].Position = new GodotVec3((float)t.Position.X, (float)t.Position.Y, (float)t.Position.Z);
            _trafficNodes[i].RotationDegrees = new GodotVec3(0, -(float)t.HeadingDeg, 0);
        }
    }

    private static Node3D BuildTrafficMarker()
    {
        var root = new Node3D();
        var bodyMat = new StandardMaterial3D { AlbedoColor = new Color("#E2E8F0"), Roughness = 0.5f };
        var redNav = new StandardMaterial3D
        {
            AlbedoColor = new Color("#EF4444"),
            EmissionEnabled = true,
            Emission = new Color("#EF4444"),
            EmissionEnergyMultiplier = 4.2f
        };
        var greenNav = new StandardMaterial3D
        {
            AlbedoColor = new Color("#22C55E"),
            EmissionEnabled = true,
            Emission = new Color("#22C55E"),
            EmissionEnergyMultiplier = 4.2f
        };
        var whiteStrobe = new StandardMaterial3D
        {
            AlbedoColor = new Color("#FFFFFF"),
            EmissionEnabled = true,
            Emission = new Color("#E0F2FE"),
            EmissionEnergyMultiplier = 5.0f
        };

        // Compact recognizable aircraft silhouette + glowing nav lights visible at range
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new GodotVec3(2.8f, 2.2f, 16f) }, MaterialOverride = bodyMat });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new GodotVec3(18f, 0.7f, 3.6f) }, MaterialOverride = bodyMat });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new GodotVec3(6f, 0.6f, 2.2f) }, MaterialOverride = bodyMat, Position = new GodotVec3(0, 0.8f, 6.5f) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new GodotVec3(0.8f, 4.2f, 2.8f) }, MaterialOverride = bodyMat, Position = new GodotVec3(0, 2.2f, 6.5f) });
        root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.6f }, MaterialOverride = redNav, Position = new GodotVec3(-9.5f, 0.4f, 0) });
        root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.6f }, MaterialOverride = greenNav, Position = new GodotVec3(9.5f, 0.4f, 0) });
        root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.5f }, MaterialOverride = whiteStrobe, Position = new GodotVec3(0, 4.2f, 6.8f) });
        return root;
    }

    private void UpdateCamera(FlightSession sim, double delta)
    {
        var replaySample = sim.IsReplaying ? sim.CurrentReplaySample : null;
        var p = replaySample?.Pos ?? sim.Position;
        var pos = new GodotVec3((float)p.X, (float)p.Y, (float)p.Z);
        var att = replaySample != null
            ? AttitudeFrame.FromEuler(replaySample.HeadingDeg, replaySample.PitchDeg, replaySample.RollDeg)
            : sim.Attitude;
        var fwd = new GodotVec3((float)att.Forward.X, (float)att.Forward.Y, (float)att.Forward.Z);
        var up = new GodotVec3((float)att.Up.X, (float)att.Up.Y, (float)att.Up.Z);

        if (CamMode == CameraMode.Cockpit)
        {
            _camera.Position = pos + up * (sim.Spec.Id == AircraftId.CommercialJet ? 1.8f : 1.05f) + fwd * 1.4f;
            _camera.LookAt(_camera.Position + fwd * 250.0f, up);
        }
        else if (CamMode == CameraMode.Tower)
        {
            var rwy = sim.ActiveAirport.Runway;
            var towerPos = new GodotVec3(
                (float)(rwy.CenterX + rwy.Right.X * (rwy.WidthM * 0.5 + 108.0)),
                (float)(rwy.ElevationM + 46.0),
                (float)(rwy.CenterZ + rwy.Right.Z * (rwy.WidthM * 0.5 + 108.0)));
            _camera.Position = towerPos;
            _camera.LookAt(pos, GodotVec3.Up);
        }
        else
        {
            float baseDist = sim.Spec.Id switch
            {
                AircraftId.CommercialJet => 46f,
                AircraftId.TwinTurboprop => 28f,
                AircraftId.TacticalFighter => 24f,
                _ => 18f
            };
            float dist = baseDist * _orbitDistFactor;
            float baseYaw = MathF.Atan2(-(float)fwd.X, -(float)fwd.Z);
            float yaw = baseYaw + _orbitYawOffset;
            var offset = new GodotVec3(
                MathF.Sin(yaw) * MathF.Cos(_orbitPitchOffset) * dist,
                MathF.Sin(_orbitPitchOffset) * dist + 2.5f,
                MathF.Cos(yaw) * MathF.Cos(_orbitPitchOffset) * dist);
            var desired = pos + offset;
            if (ReducedMotion)
            {
                _chaseCamPos = desired;
            }
            else
            {
                float t = (float)Math.Min(1.0, delta * 9.0);
                _chaseCamPos = _chaseCamPos.Lerp(desired, t);
            }
            _camera.Position = _chaseCamPos;
            _camera.LookAt(pos + fwd * 14f, GodotVec3.Up);
        }
    }

    private static void AddBox(Node3D parent, GodotVec3 size, GodotVec3 pos, StandardMaterial3D mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = mat,
            Position = pos
        });
    }

    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
