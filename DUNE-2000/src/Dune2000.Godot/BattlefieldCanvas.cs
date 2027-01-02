using System;
using System.Collections.Generic;
using System.Linq;
using Dune2000.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;
using SimVec2 = Dune2000.Simulation.SimVec2;

namespace Dune2000.GodotUi;

public sealed partial class BattlefieldCanvas : Control
{
    public const float TileSize = 40.0f;
    public const float MinZoom = 0.50f;
    public const float MaxZoom = 2.40f;
    public const float DefaultZoom = 1.25f;

    public DuneSession? Session { get; set; }
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public bool ReducedMotion { get; set; }
    public bool AllowInput { get; set; } = true;

    public BuildingType? PendingPlacement { get; set; }
    public SuperweaponType? PendingSuperweapon { get; set; }
    public int SelectedBuildingId { get; set; }

    public Action<string>? OnStatusMessage { get; set; }
    public Action<GameEventKind>? OnAudioTrigger { get; set; }
    public Action? OnSelectionChanged { get; set; }
    public Action? OnPlacementCompleted { get; set; }
    public Action? OnSuperweaponCompleted { get; set; }

    public DuneSpriteAtlas Atlas { get; } = new();

    private GodotVec2 _cameraPos = new(14, 52);
    private float _zoom = DefaultZoom;
    private bool _panningMiddle;
    private bool _dragSelecting;
    private bool _mouseInside;
    private GodotVec2 _dragStartScreen;
    private GodotVec2 _dragCurrentScreen;
    private GodotVec2 _lastMouseScreen;
    private double _animTime;
    private double _shakeTimer;
    private double _shakePower;
    private readonly Random _shakeRng = new(77);
    private readonly HashSet<Key> _heldKeys = new();

    // Transient battlefield FX caches (no simulation changes needed)
    private DuneSession? _trackedSession;
    private readonly List<TrackMark> _tracks = new();
    private readonly List<CraterMark> _craters = new();
    private readonly Dictionary<int, UnitVisualState> _unitVisuals = new();
    private int _lastSeenEffectId;
    private double _pruneTimer;

    private struct TrackMark
    {
        public float X;
        public float Y;
        public float Angle;
        public float Spread;
        public float Age;
        public float MaxAge;
    }

    private struct CraterMark
    {
        public float X;
        public float Y;
        public float Radius;
        public float Age;
        public float MaxAge;
    }

    private struct UnitVisualState
    {
        public SimVec2 LastPos;
        public double WalkPhase;
        public double TrackDist;
        public double DustTimer;
    }

    public GodotVec2 CameraWorldPos => _cameraPos;
    public float CameraZoom => _zoom;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () => _mouseInside = true;
        MouseExited += () => _mouseInside = false;
    }

    public void CenterOnWorld(SimVec2 worldPos)
    {
        _cameraPos = new GodotVec2((float)worldPos.X, (float)worldPos.Y);
        ClampCamera();
        QueueRedraw();
    }

    public void CenterOnPlayerBase()
    {
        if (Session == null) return;
        var anchor = Session.Buildings.FirstOrDefault(b => b.Team == TeamId.Player && b.IsAlive && b.Type == BuildingType.ConstructionYard)
                     ?? Session.Buildings.FirstOrDefault(b => b.Team == TeamId.Player && b.IsAlive);
        if (anchor != null)
        {
            CenterOnWorld(anchor.Center);
            return;
        }
        var mcv = Session.Units.FirstOrDefault(u => u.Team == TeamId.Player && u.IsAlive && u.Type == UnitType.Mcv);
        if (mcv != null)
        {
            CenterOnWorld(mcv.Position);
            return;
        }
        CenterOnWorld(new SimVec2(Session.CurrentMap.PlayerSpawnX + 2, Session.CurrentMap.PlayerSpawnY + 2));
    }

    public void TriggerShake(double power, double duration = 0.25)
    {
        if (ReducedMotion) return;
        _shakePower = Math.Max(_shakePower, power);
        _shakeTimer = Math.Max(_shakeTimer, duration);
    }

    public void HandleKeyEvent(InputEventKey keyEvent)
    {
        if (keyEvent.Pressed && !keyEvent.Echo)
        {
            _heldKeys.Add(keyEvent.Keycode);
        }
        else if (!keyEvent.Pressed)
        {
            _heldKeys.Remove(keyEvent.Keycode);
        }
    }

    public void ClearHeldKeys() => _heldKeys.Clear();

    public Rect2 GetVisibleWorldRect()
    {
        if (Session == null) return new Rect2(0, 0, 10, 10);
        float pxPerTile = TileSize * _zoom;
        float wTiles = Size.X / Math.Max(1f, pxPerTile);
        float hTiles = Size.Y / Math.Max(1f, pxPerTile);
        return new Rect2(_cameraPos.X - (wTiles * 0.5f), _cameraPos.Y - (hTiles * 0.5f), wTiles, hTiles);
    }

    public override void _Process(double delta)
    {
        _animTime += delta;
        if (_shakeTimer > 0.0)
        {
            _shakeTimer = Math.Max(0.0, _shakeTimer - delta);
            if (_shakeTimer <= 0.0) _shakePower = 0.0;
        }

        if (Session != _trackedSession)
        {
            _trackedSession = Session;
            _tracks.Clear();
            _craters.Clear();
            _unitVisuals.Clear();
            _lastSeenEffectId = 0;
        }

        if (Session != null)
        {
            UpdateTransientEffects(delta);

            if (AllowInput)
            {
                GodotVec2 pan = GodotVec2.Zero;
                if (_heldKeys.Contains(Key.W) || _heldKeys.Contains(Key.Up)) pan.Y -= 1f;
                if (_heldKeys.Contains(Key.S) || _heldKeys.Contains(Key.Down)) pan.Y += 1f;
                if (_heldKeys.Contains(Key.A) || _heldKeys.Contains(Key.Left)) pan.X -= 1f;
                if (_heldKeys.Contains(Key.D) || _heldKeys.Contains(Key.Right)) pan.X += 1f;
                if (pan.LengthSquared() > 0f)
                {
                    float panSpeed = 24.0f / _zoom;
                    _cameraPos += pan.Normalized() * panSpeed * (float)delta;
                    ClampCamera();
                }
            }
        }

        QueueRedraw();
    }

    private void UpdateTransientEffects(double delta)
    {
        if (Session == null) return;
        float dt = (float)delta;

        // Age & cull tire/tread tracks
        for (int i = _tracks.Count - 1; i >= 0; i--)
        {
            var t = _tracks[i];
            t.Age += dt;
            if (t.Age >= t.MaxAge) _tracks.RemoveAt(i);
            else _tracks[i] = t;
        }

        // Age & cull shell craters
        for (int i = _craters.Count - 1; i >= 0; i--)
        {
            var c = _craters[i];
            c.Age += dt;
            if (c.Age >= c.MaxAge) _craters.RemoveAt(i);
            else _craters[i] = c;
        }

        // Detect new explosions/impacts to leave craters
        foreach (var ef in Session.Effects)
        {
            if (ef.Id <= _lastSeenEffectId) continue;
            _lastSeenEffectId = ef.Id;
            if (ef.Kind is "explosion" or "death_hand" or "worm_burst")
            {
                if (_craters.Count >= 64) _craters.RemoveAt(0);
                _craters.Add(new CraterMark
                {
                    X = (float)ef.Position.X,
                    Y = (float)ef.Position.Y,
                    Radius = (float)Math.Clamp(ef.Radius * (ef.Kind == "death_hand" ? 0.55 : 0.42), 0.25, 1.55),
                    Age = 0f,
                    MaxAge = ef.Kind == "death_hand" ? 26f : 16f
                });
            }
        }

        // Update unit walk cycle phases and vehicle sand tracks
        foreach (var u in Session.Units)
        {
            if (!u.IsAlive || u.IsCarried) continue;
            var def = HouseCatalog.UnitsByType[u.Type];
            if (def.IsAircraft) continue;

            if (!_unitVisuals.TryGetValue(u.Id, out var st))
            {
                st = new UnitVisualState { LastPos = u.Position, WalkPhase = u.Id * 1.13 };
            }

            double moved = u.Position.DistanceTo(st.LastPos);
            if (moved > 0.002 && moved < 2.5)
            {
                if (def.Category == UnitCategory.Infantry)
                {
                    st.WalkPhase += moved * 14.0;
                }
                else
                {
                    st.TrackDist += moved;
                    double step = u.Type is UnitType.Trike or UnitType.StealthRaider ? 0.22 : 0.19;
                    if (st.TrackDist >= step)
                    {
                        st.TrackDist = 0.0;
                        var tile = Session.GetTile((int)u.Position.X, (int)u.Position.Y);
                        if (tile.Terrain is TerrainType.Sand or TerrainType.Dunes or TerrainType.SpiceLight or TerrainType.SpiceRich)
                        {
                            if (_tracks.Count >= 420) _tracks.RemoveAt(0);
                            float spread = u.Type is UnitType.Devastator or UnitType.Harvester or UnitType.Mcv ? 0.25f
                                         : (u.Type is UnitType.Trike or UnitType.StealthRaider ? 0.14f : 0.19f);
                            _tracks.Add(new TrackMark
                            {
                                X = (float)u.Position.X,
                                Y = (float)u.Position.Y,
                                Angle = (float)u.FacingAngle,
                                Spread = spread,
                                Age = 0f,
                                MaxAge = 9.5f
                            });
                        }
                    }
                }
            }
            if (u.Type == UnitType.Harvester && u.HarvesterState == HarvesterState.Harvesting)
            {
                st.DustTimer += delta;
            }
            st.LastPos = u.Position;
            _unitVisuals[u.Id] = st;
        }

        // Periodic pruning of dead unit visual states
        _pruneTimer += delta;
        if (_pruneTimer > 4.0)
        {
            _pruneTimer = 0.0;
            var alive = new HashSet<int>(Session.Units.Where(u => u.IsAlive).Select(u => u.Id));
            var deadKeys = _unitVisuals.Keys.Where(id => !alive.Contains(id)).ToList();
            foreach (var k in deadKeys) _unitVisuals.Remove(k);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (Session == null || !AllowInput) return;

        if (@event is InputEventMouseButton mb)
        {
            _lastMouseScreen = mb.Position;
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                SetZoom(_zoom * 1.12f, mb.Position);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                SetZoom(_zoom / 1.12f, mb.Position);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Middle)
            {
                _panningMiddle = mb.Pressed;
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                if (PendingPlacement.HasValue || PendingSuperweapon.HasValue)
                {
                    PendingPlacement = null;
                    PendingSuperweapon = null;
                    OnStatusMessage?.Invoke("Acción cancelada.");
                    OnPlacementCompleted?.Invoke();
                    AcceptEvent();
                    return;
                }
                var world = ScreenToWorld(mb.Position);
                if (Session.GetSelectedPlayerUnits().Count == 0 && SelectedBuildingId != 0)
                {
                    var selBldg = Session.GetBuilding(SelectedBuildingId);
                    if (selBldg != null && selBldg.Team == TeamId.Player && DuneSession.IsProductionBuilding(selBldg.Type))
                    {
                        var rallyRes = Session.SetBuildingRallyPoint(selBldg.Id, new SimVec2(world.X, world.Y));
                        OnStatusMessage?.Invoke(rallyRes.Message);
                        if (rallyRes.Success)
                        {
                            OnAudioTrigger?.Invoke(GameEventKind.BuildingPlaced);
                        }
                        AcceptEvent();
                        return;
                    }
                }
                Session.IssueSmartRightClick(new SimVec2(world.X, world.Y));
                OnAudioTrigger?.Invoke(GameEventKind.WeaponFire);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    var world = ScreenToWorld(mb.Position);
                    if (PendingPlacement.HasValue)
                    {
                        int tx = (int)Math.Floor(world.X);
                        int ty = (int)Math.Floor(world.Y);
                        var res = Session.PlaceBuilding(TeamId.Player, PendingPlacement.Value, tx, ty);
                        OnStatusMessage?.Invoke(res.Message);
                        if (res.Success)
                        {
                            OnAudioTrigger?.Invoke(GameEventKind.BuildingPlaced);
                            PendingPlacement = null;
                            OnPlacementCompleted?.Invoke();
                        }
                        else
                        {
                            OnAudioTrigger?.Invoke(GameEventKind.ErrorAlert);
                        }
                        AcceptEvent();
                        return;
                    }

                    if (PendingSuperweapon.HasValue)
                    {
                        CommandResult res = PendingSuperweapon.Value == SuperweaponType.OrnithopterAirstrike
                            ? Session.LaunchOrnithopterAirstrike(TeamId.Player, new SimVec2(world.X, world.Y))
                            : Session.LaunchPalaceSuperweapon(TeamId.Player, new SimVec2(world.X, world.Y));
                        OnStatusMessage?.Invoke(res.Message);
                        OnAudioTrigger?.Invoke(res.Success ? GameEventKind.SuperweaponLaunched : GameEventKind.ErrorAlert);
                        PendingSuperweapon = null;
                        OnSuperweaponCompleted?.Invoke();
                        AcceptEvent();
                        return;
                    }

                    _dragSelecting = true;
                    _dragStartScreen = mb.Position;
                    _dragCurrentScreen = mb.Position;
                }
                else if (_dragSelecting)
                {
                    _dragSelecting = false;
                    FinishLeftClickSelection(mb.ShiftPressed);
                }
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_panningMiddle)
            {
                float pxPerTile = TileSize * _zoom;
                _cameraPos -= mm.Relative / Math.Max(1f, pxPerTile);
                ClampCamera();
            }
            _lastMouseScreen = mm.Position;
            _mouseInside = true;
            if (_dragSelecting)
            {
                _dragCurrentScreen = mm.Position;
            }
        }
    }

    private void FinishLeftClickSelection(bool additive)
    {
        if (Session == null) return;
        float dist = _dragStartScreen.DistanceTo(_dragCurrentScreen);
        if (dist < 8f)
        {
            var world = ScreenToWorld(_dragCurrentScreen);
            var simPos = new SimVec2(world.X, world.Y);
            var unit = Session.PickUnitAt(simPos, 0.78);
            if (unit != null && unit.Team == TeamId.Player)
            {
                if (!additive) Session.ClearSelection();
                unit.IsSelected = true;
                SelectedBuildingId = 0;
                OnSelectionChanged?.Invoke();
                return;
            }

            var bldg = Session.PickBuildingAt(simPos);
            if (bldg != null && bldg.Team == TeamId.Player)
            {
                Session.ClearSelection();
                SelectedBuildingId = bldg.Id;
                OnSelectionChanged?.Invoke();
                return;
            }

            if (!additive)
            {
                Session.ClearSelection();
                SelectedBuildingId = 0;
                OnSelectionChanged?.Invoke();
            }
        }
        else
        {
            var a = ScreenToWorld(_dragStartScreen);
            var b = ScreenToWorld(_dragCurrentScreen);
            var min = new SimVec2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
            var max = new SimVec2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            Session.SelectUnitsInRect(min, max, additive);
            SelectedBuildingId = 0;
            OnSelectionChanged?.Invoke();
        }
    }

    private void SetZoom(float newZoom, GodotVec2 screenAnchor)
    {
        var before = ScreenToWorld(screenAnchor);
        _zoom = Math.Clamp(newZoom, MinZoom, MaxZoom);
        var after = ScreenToWorld(screenAnchor);
        _cameraPos += before - after;
        ClampCamera();
    }

    private void ClampCamera()
    {
        if (Session == null) return;
        _cameraPos.X = Math.Clamp(_cameraPos.X, 1.5f, Session.Width - 1.5f);
        _cameraPos.Y = Math.Clamp(_cameraPos.Y, 1.5f, Session.Height - 1.5f);
    }

    private GodotVec2 GetShakeOffset()
    {
        if (_shakeTimer <= 0.0 || ReducedMotion) return GodotVec2.Zero;
        float mag = (float)(_shakePower * (_shakeTimer / 0.25));
        return new GodotVec2((float)((_shakeRng.NextDouble() * 2.0) - 1.0) * mag,
                             (float)((_shakeRng.NextDouble() * 2.0) - 1.0) * mag);
    }

    private GodotVec2 WorldToScreen(double wx, double wy)
    {
        float pxPerTile = TileSize * _zoom;
        return new GodotVec2(
            (Size.X * 0.5f) + (((float)wx - _cameraPos.X) * pxPerTile),
            (Size.Y * 0.5f) + (((float)wy - _cameraPos.Y) * pxPerTile)) + GetShakeOffset();
    }

    private GodotVec2 ScreenToWorld(GodotVec2 sp)
    {
        float pxPerTile = TileSize * _zoom;
        return new GodotVec2(
            _cameraPos.X + ((sp.X - (Size.X * 0.5f)) / pxPerTile),
            _cameraPos.Y + ((sp.Y - (Size.Y * 0.5f)) / pxPerTile));
    }

    private bool IsRockLike(int tx, int ty)
    {
        if (Session == null || !Session.InBounds(tx, ty)) return true;
        var t = Session.Tiles[tx, ty].Terrain;
        return t is TerrainType.Rock or TerrainType.Cliff or TerrainType.Concrete;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), Palette.FogUnexplored);
        if (Session == null) return;

        float pxPerTile = TileSize * _zoom;
        float halfW = Size.X * 0.5f;
        float halfH = Size.Y * 0.5f;
        var shake = GetShakeOffset();

        // STRICT FRUSTUM CULLING for smooth 60 FPS on 80×60..104×76 maps
        int minCol = Math.Clamp((int)Math.Floor(_cameraPos.X - (halfW / pxPerTile)) - 1, 0, Session.Width - 1);
        int maxCol = Math.Clamp((int)Math.Ceiling(_cameraPos.X + (halfW / pxPerTile)) + 1, 0, Session.Width - 1);
        int minRow = Math.Clamp((int)Math.Floor(_cameraPos.Y - (halfH / pxPerTile)) - 1, 0, Session.Height - 1);
        int maxRow = Math.Clamp((int)Math.Ceiling(_cameraPos.Y + (halfH / pxPerTile)) + 1, 0, Session.Height - 1);

        // 1. Organic cached terrain tiles (with Rock autotiling & dynamic Spice crystals)
        for (int y = minRow; y <= maxRow; y++)
        {
            float sy = halfH + ((y - _cameraPos.Y) * pxPerTile) + shake.Y;
            for (int x = minCol; x <= maxCol; x++)
            {
                var cell = Session.Tiles[x, y];
                float sx = halfW + ((x - _cameraPos.X) * pxPerTile) + shake.X;
                var rect = new Rect2(sx, sy, pxPerTile + 0.6f, pxPerTile + 0.6f);

                if (cell.Fog == FogState.Unexplored)
                {
                    DrawRect(rect, Palette.FogUnexplored);
                    continue;
                }

                int variant = (x * 7 + y * 13 + (int)(cell.Variation * 10)) & 3;
                int mask = 0;
                if (cell.Terrain == TerrainType.Rock)
                {
                    if (!IsRockLike(x, y - 1)) mask |= 1; // N exposed
                    if (!IsRockLike(x + 1, y)) mask |= 2; // E exposed
                    if (!IsRockLike(x, y + 1)) mask |= 4; // S exposed
                    if (!IsRockLike(x - 1, y)) mask |= 8; // W exposed
                }

                var tex = Atlas.GetTerrainTile(cell.Terrain, variant, mask, Palette);
                DrawTextureRect(tex, rect, false);

                if (cell.Terrain is TerrainType.SpiceLight or TerrainType.SpiceRich)
                {
                    bool rich = cell.Terrain == TerrainType.SpiceRich;
                    float maxSpice = rich ? 420f : 220f;
                    float scale = Math.Clamp(0.45f + (cell.SpiceAmount / maxSpice) * 0.55f, 0.35f, 1.0f);
                    var spSize = new GodotVec2(pxPerTile * scale, pxPerTile * scale);
                    var spPos = rect.GetCenter() - (spSize * 0.5f);
                    var spiceTex = Atlas.GetSpiceOverlay(rich, Palette);
                    float shimmer = (!ReducedMotion && rich)
                        ? 0.90f + 0.10f * MathF.Sin((float)(_animTime * 2.5 + x * 0.9 + y * 0.7))
                        : 1.0f;
                    DrawTextureRect(spiceTex, new Rect2(spPos, spSize), false, new Color(shimmer, shimmer, shimmer, 1f));
                }

                if (cell.Fog == FogState.Explored)
                {
                    DrawRect(rect, Palette.FogExplored);
                }
            }
        }

        // 1b. Temporary sand track marks
        foreach (var tr in _tracks)
        {
            if (tr.X < minCol - 1 || tr.X > maxCol + 1 || tr.Y < minRow - 1 || tr.Y > maxRow + 1) continue;
            var fog = Session.GetTile((int)tr.X, (int)tr.Y).Fog;
            if (fog == FogState.Unexplored) continue;
            float fade = 1f - (tr.Age / tr.MaxAge);
            var sp = WorldToScreen(tr.X, tr.Y);
            var fwd = new GodotVec2(MathF.Cos(tr.Angle), MathF.Sin(tr.Angle));
            var right = new GodotVec2(-fwd.Y, fwd.X);
            var tc = new Color(0.22f, 0.12f, 0.05f, fade * 0.36f);
            float len = pxPerTile * 0.12f;
            float w = Math.Max(1.6f, pxPerTile * 0.075f);
            var lOff = right * (tr.Spread * pxPerTile);
            DrawLine(sp - lOff - fwd * len, sp - lOff + fwd * len, tc, w);
            DrawLine(sp + lOff - fwd * len, sp + lOff + fwd * len, tc, w);
        }

        // 1c. Temporary blasted craters
        foreach (var cr in _craters)
        {
            if (cr.X < minCol - 2 || cr.X > maxCol + 2 || cr.Y < minRow - 2 || cr.Y > maxRow + 2) continue;
            var fog = Session.GetTile((int)cr.X, (int)cr.Y).Fog;
            if (fog == FogState.Unexplored) continue;
            float fade = 1f - (cr.Age / cr.MaxAge);
            var sp = WorldToScreen(cr.X, cr.Y);
            float r = cr.Radius * pxPerTile;
            DrawCircle(sp, r, new Color(0.18f, 0.10f, 0.05f, fade * 0.45f));
            DrawCircle(sp, r * 0.62f, new Color(0.06f, 0.04f, 0.03f, fade * 0.55f));
            DrawArc(sp, r * 0.92f, 0.4f, 3.3f, 12, new Color(0.75f, 0.55f, 0.35f, fade * 0.35f), 1.5f);
        }

        // 2. Buildings (cached 2.5D sprites + animated overlays + damage smoke/fire)
        foreach (var b in Session.Buildings)
        {
            if (!b.IsAlive) continue;
            if (b.TileX + b.Width < minCol || b.TileX > maxCol || b.TileY + b.Height < minRow || b.TileY > maxRow)
                continue;
            if (b.Team != TeamId.Player && Session.GetTile(b.TileX, b.TileY).Fog == FogState.Unexplored)
                continue;
            DrawBuilding(b, pxPerTile);
        }

        // 2b. Selected production building rally point (dashed line + pennant flag)
        if (SelectedBuildingId != 0)
        {
            var selB = Session.GetBuilding(SelectedBuildingId);
            if (selB != null && selB.Team == TeamId.Player && selB.RallyPoint.HasValue && DuneSession.IsProductionBuilding(selB.Type))
            {
                DrawRallyPoint(selB.Center, selB.RallyPoint.Value, pxPerTile);
            }
        }

        // 3. Sandworms (seismic rings & emerging Shai-Hulud)
        foreach (var w in Session.Worms)
        {
            if (w.Position.X < minCol - 3 || w.Position.X > maxCol + 3 || w.Position.Y < minRow - 3 || w.Position.Y > maxRow + 3)
                continue;
            var fog = Session.GetTile((int)w.Position.X, (int)w.Position.Y).Fog;
            if (fog == FogState.Unexplored && w.State == WormState.Patrolling)
                continue;
            DrawSandworm(w, pxPerTile);
        }

        // 4. Ground Units (detailed infantry squads + 2.5D shaded vehicles)
        foreach (var u in Session.Units)
        {
            if (!u.IsAlive || u.IsCarried) continue;
            if (HouseCatalog.UnitsByType[u.Type].IsAircraft) continue;
            if (u.Position.X < minCol - 1 || u.Position.X > maxCol + 1 || u.Position.Y < minRow - 1 || u.Position.Y > maxRow + 1)
                continue;
            if (!Session.IsUnitVisibleToTeam(u, TeamId.Player)) continue;
            DrawUnit(u, pxPerTile);
        }

        // 5. Projectiles & Effects
        foreach (var p in Session.Projectiles)
        {
            if (p.Position.X < minCol - 2 || p.Position.X > maxCol + 2 || p.Position.Y < minRow - 2 || p.Position.Y > maxRow + 2)
                continue;
            DrawProjectile(p, pxPerTile);
        }

        foreach (var ef in Session.Effects)
        {
            DrawEffect(ef, pxPerTile);
        }

        // 6. Aircraft (Carryall & Ornithopter) with displaced shadows & slung cargo
        foreach (var u in Session.Units)
        {
            if (!u.IsAlive || !HouseCatalog.UnitsByType[u.Type].IsAircraft) continue;
            if (u.Position.X < minCol - 2 || u.Position.X > maxCol + 2 || u.Position.Y < minRow - 2 || u.Position.Y > maxRow + 2)
                continue;
            DrawAircraft(u, pxPerTile);
        }

        // 7. Building placement ghost
        if (PendingPlacement.HasValue)
        {
            DrawPlacementPreview(PendingPlacement.Value, pxPerTile);
        }

        // 8. Superweapon reticle
        if (PendingSuperweapon.HasValue)
        {
            var mPos = ScreenToWorld(_lastMouseScreen);
            var sp = WorldToScreen(mPos.X, mPos.Y);
            float r = (PendingSuperweapon.Value == SuperweaponType.DeathHandMissile ? 3.5f : 2.2f) * pxPerTile;
            DrawArc(sp, r, 0, Mathf.Tau, 36, Palette.Danger, 2.5f);
            DrawLine(sp + new GodotVec2(-r, 0), sp + new GodotVec2(r, 0), Palette.Warning, 1.8f);
            DrawLine(sp + new GodotVec2(0, -r), sp + new GodotVec2(0, r), Palette.Warning, 1.8f);
        }

        // 9. Drag selection box
        if (_dragSelecting)
        {
            var min = new GodotVec2(Math.Min(_dragStartScreen.X, _dragCurrentScreen.X), Math.Min(_dragStartScreen.Y, _dragCurrentScreen.Y));
            var sz = new GodotVec2(Math.Abs(_dragCurrentScreen.X - _dragStartScreen.X), Math.Abs(_dragCurrentScreen.Y - _dragStartScreen.Y));
            var box = new Rect2(min, sz);
            DrawRect(box, new Color(Palette.Accent.R, Palette.Accent.G, Palette.Accent.B, 0.14f));
            DrawRect(box, Palette.Accent, false, 2.0f);
        }

        // 10. High-contrast hover tooltip
        if (_mouseInside && AllowInput && !_dragSelecting && !_panningMiddle && !PendingPlacement.HasValue && !PendingSuperweapon.HasValue)
        {
            DrawHoverTooltip();
        }
    }

    private void DrawBuilding(Building b, float pxPerTile)
    {
        var pos = WorldToScreen(b.TileX, b.TileY);
        var size = new GodotVec2(b.Width * pxPerTile, b.Height * pxPerTile);
        var rect = new Rect2(pos, size);
        var def = HouseCatalog.BuildingsByType[b.Type];
        var faction = Session!.GetFaction(b.Team);
        var houseColor = GameTheme.GetHouseColor(b.House);
        var accent = GameTheme.GetHouseAccent(b.House);
        float s = pxPerTile / 64f; // sprite coords -> screen pixels

        // Base cached 2.5D architectural texture
        var tex = Atlas.GetBuildingTexture(b.Type, b.House, Palette);
        Color mod = b.FlashTimer > 0.0 ? new Color(1.6f, 1.5f, 1.3f, 1f) : Colors.White;
        DrawTextureRect(tex, rect, false, mod);

        // Selection ring highlight
        if (b.Id == SelectedBuildingId)
        {
            DrawRect(rect.Grow(-1f), Palette.Accent, false, 3.2f);
        }

        // Dynamic animated overlays per building type
        switch (b.Type)
        {
            case BuildingType.WindTrap:
            {
                float speed = faction.HasLowPower ? 1.3f : 4.2f;
                if (ReducedMotion) speed *= 0.25f;
                for (int i = 0; i < 2; i++)
                {
                    var center = pos + new GodotVec2((i == 0 ? 38f : 86f) * s, 62f * s);
                    float r = 17f * s;
                    float baseAng = (float)(_animTime * speed * (i == 0 ? 1f : -1f));
                    for (int k = 0; k < 4; k++)
                    {
                        float a = baseAng + k * (Mathf.Pi * 0.5f);
                        var tip = center + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * r;
                        var perp = new GodotVec2(-MathF.Sin(a), MathF.Cos(a)) * (3.2f * s);
                        DrawColoredPolygon(new[] { center + perp * 0.4f, center - perp * 0.4f, tip - perp * 0.7f, tip + perp * 0.7f },
                            new Color("#CBD5E1"));
                    }
                    DrawCircle(center, 4.2f * s, houseColor);
                }
                break;
            }
            case BuildingType.Refinery:
            {
                // Animated rising smoke puffs from twin smokestacks
                for (int st = 0; st < 2; st++)
                {
                    var stack = pos + new GodotVec2(28f * s, (st == 0 ? 34f : 60f) * s);
                    for (int p = 0; p < 3; p++)
                    {
                        float phase = ReducedMotion ? (p * 0.33f) : (float)((_animTime * 0.8 + p * 0.33 + st * 0.17) % 1.0);
                        var pPos = stack + new GodotVec2((6f + phase * 18f) * s, (-4f - phase * 24f) * s);
                        float pr = (4f + phase * 9f) * s;
                        DrawCircle(pPos, pr, new Color(0.24f, 0.21f, 0.19f, (1f - phase) * 0.48f));
                    }
                }
                break;
            }
            case BuildingType.SpiceSilo:
            {
                // Live orange fill level matching real Solaris / SiloCapacity
                float ratio = Math.Clamp((float)(faction.Solaris / Math.Max(1, faction.SiloCapacity)), 0f, 1f);
                for (int i = 0; i < 2; i++)
                {
                    var center = pos + new GodotVec2((i == 0 ? 38f : 86f) * s, 62f * s);
                    float maxR = 13.5f * s;
                    // Draw vertical gauge window filled bottom-to-top
                    float fillH = (maxR * 2f) * ratio;
                    var barBg = new Rect2(center - new GodotVec2(maxR * 0.55f, maxR), new GodotVec2(maxR * 1.1f, maxR * 2f));
                    DrawRect(barBg, new Color("#1A0F07"));
                    if (ratio > 0.02f)
                    {
                        var fillRect = new Rect2(barBg.Position.X + 1, barBg.End.Y - fillH, barBg.Size.X - 2, fillH);
                        DrawRect(fillRect, Palette.SpiceRich);
                        DrawRect(new Rect2(fillRect.Position, new GodotVec2(fillRect.Size.X, Math.Max(1.5f, 2.5f * s))), new Color("#FDE047"));
                    }
                    DrawRect(barBg, new Color("#9CA3AF"), false, 1.2f);
                }
                break;
            }
            case BuildingType.Outpost:
            {
                var center = pos + new GodotVec2(62f * s, 62f * s);
                float ang = faction.HasLowPower ? 0.6f : (float)(_animTime * (ReducedMotion ? 0.7 : 2.1));
                var dir = new GodotVec2(MathF.Cos(ang), MathF.Sin(ang));
                var perp = new GodotVec2(-dir.Y, dir.X);
                // Rotating parabolic radar dish
                var dishCenter = center + dir * (3f * s);
                var p1 = dishCenter - perp * (19f * s) - dir * (6f * s);
                var p2 = dishCenter + perp * (19f * s) - dir * (6f * s);
                var p3 = dishCenter + perp * (12f * s) + dir * (5f * s);
                var p4 = dishCenter - perp * (12f * s) + dir * (5f * s);
                DrawColoredPolygon(new[] { p1, p2, p3, p4 }, new Color("#E2E8F0"));
                DrawLine(p1, p2, new Color("#475569"), 2.2f);
                // Receiver arm & glowing status LED
                var tip = dishCenter + dir * (16f * s);
                DrawLine(dishCenter, tip, new Color("#94A3B8"), 2.0f);
                Color led = faction.HasLowPower ? Palette.Danger : Palette.Success;
                DrawCircle(tip, Math.Max(2.2f, 3.6f * s), led);
                if (!faction.HasLowPower)
                {
                    DrawArc(center, 22f * s, ang - 0.5f, ang + 0.5f, 10, new Color(Palette.Success.R, Palette.Success.G, Palette.Success.B, 0.55f), 2.0f);
                }
                break;
            }
            case BuildingType.GunTurret:
            {
                var center = rect.GetCenter();
                var dir = new GodotVec2((float)Math.Cos(b.FacingAngle), (float)Math.Sin(b.FacingAngle));
                var right = new GodotVec2(-dir.Y, dir.X);
                bool firing = b.AttackTimer > def.AttackCooldown - 0.14 && def.AttackCooldown > 0;
                float recoil = firing ? -4.5f * s : 0f;
                var turPos = center + dir * recoil;

                // Rotating heavy cannon barrel + breech
                DrawLine(turPos + dir * (2f * s), turPos + dir * (31f * s), Colors.Black, Math.Max(4.5f, 8.5f * s));
                DrawLine(turPos + dir * (2f * s), turPos + dir * (30f * s), new Color("#CBD5E1"), Math.Max(2.8f, 5.2f * s));
                // Turret dome
                DrawCircle(turPos, 11.5f * s, houseColor);
                DrawArc(turPos, 11.5f * s, 0, Mathf.Tau, 16, Colors.Black, 1.5f);
                DrawCircle(turPos - new GodotVec2(2f, 2f) * s, 4.5f * s, accent);
                if (firing)
                {
                    var tip = turPos + dir * (33f * s);
                    DrawCircle(tip, 8.5f * s, new Color("#FEF08A"));
                    DrawCircle(tip + dir * (4f * s), 5f * s, new Color("#FB923C"));
                    DrawLine(tip - right * (6f * s), tip + right * (6f * s), Colors.White, 2f);
                }
                break;
            }
            case BuildingType.RocketTurret:
            {
                var center = rect.GetCenter();
                var dir = new GodotVec2((float)Math.Cos(b.FacingAngle), (float)Math.Sin(b.FacingAngle));
                var right = new GodotVec2(-dir.Y, dir.X);
                bool firing = b.AttackTimer > def.AttackCooldown - 0.16 && def.AttackCooldown > 0;
                // Quad rocket launcher pod
                var p0 = center - dir * (11f * s) - right * (12f * s);
                var p1 = center + dir * (14f * s) - right * (12f * s);
                var p2 = center + dir * (14f * s) + right * (12f * s);
                var p3 = center - dir * (11f * s) + right * (12f * s);
                DrawColoredPolygon(new[] { p0, p1, p2, p3 }, new Color("#334155"));
                DrawPolyline(new[] { p0, p1, p2, p3, p0 }, Colors.Black, 1.5f);
                // Center house stripe
                DrawLine(center - dir * (9f * s), center + dir * (12f * s), houseColor, Math.Max(3f, 5f * s));
                // 4 red warhead tips
                float[] offsets = { -8f, -3f, 3f, 8f };
                foreach (float off in offsets)
                {
                    var tip = center + dir * (15.5f * s) + right * (off * s);
                    DrawCircle(tip, Math.Max(1.8f, 2.8f * s), new Color("#EF4444"));
                }
                if (firing)
                {
                    var muzz = center + dir * (22f * s);
                    DrawCircle(muzz, 9f * s, new Color("#FB923C", 0.9f));
                    DrawCircle(muzz, 4.5f * s, new Color("#FEF08A"));
                }
                break;
            }
            case BuildingType.Starport:
            {
                // 4 blinking CHOAM guidance corner beacons
                float blink = ReducedMotion ? 0.85f : (0.35f + 0.65f * MathF.Abs(MathF.Sin((float)_animTime * 3.8f)));
                var col = new Color(Palette.Warning.R, Palette.Warning.G, Palette.Warning.B, blink);
                GodotVec2[] corners =
                {
                    pos + new GodotVec2(24f * s, (b.Height * 64f - 24f) * s),
                    pos + new GodotVec2((b.Width * 64f - 24f) * s, 24f * s),
                    pos + new GodotVec2((b.Width * 64f - 24f) * s, (b.Height * 64f - 24f) * s),
                    pos + new GodotVec2(35f * s, 24f * s)
                };
                foreach (var c in corners)
                {
                    DrawCircle(c, 5.5f * s, col);
                    DrawCircle(c, 2.4f * s, Colors.White);
                }
                break;
            }
            case BuildingType.IxResearchCenter:
            {
                var center = pos + new GodotVec2(62f * s, 62f * s);
                float pulse = ReducedMotion ? 0.85f : (0.65f + 0.35f * MathF.Sin((float)_animTime * 3.2f));
                DrawCircle(center, 22f * s * (0.9f + 0.1f * pulse), new Color(0.66f, 0.33f, 0.97f, 0.65f));
                DrawCircle(center, 14f * s, new Color(0.22f, 0.74f, 0.97f, 0.82f));
                DrawCircle(center - new GodotVec2(4f, 4f) * s, 6f * s, new Color(1f, 1f, 1f, 0.75f * pulse));
                float orbit = (float)(_animTime * 2.8);
                DrawArc(center, 26f * s, orbit, orbit + 1.4f, 10, new Color("#38BDF8"), 2.2f);
                DrawArc(center, 26f * s, orbit + Mathf.Pi, orbit + Mathf.Pi + 1.4f, 10, new Color("#E879F9"), 2.2f);
                break;
            }
            case BuildingType.Palace:
            {
                var center = rect.GetCenter();
                float charge = (float)Math.Clamp(faction.PalaceCharge / Math.Max(1.0, faction.PalaceChargeTime), 0.0, 1.0);
                float ringR = 56f * s;
                if (faction.PalaceReady)
                {
                    float pulse = ReducedMotion ? 0.9f : (0.55f + 0.45f * MathF.Sin((float)_animTime * 5.2f));
                    DrawArc(center, ringR + (pulse * 6f * s), 0, Mathf.Tau, 32, new Color(Palette.Warning.R, Palette.Warning.G, Palette.Warning.B, 0.85f), 4.0f);
                    DrawArc(center, ringR - 4f * s, 0, Mathf.Tau, 28, new Color(accent.R, accent.G, accent.B, pulse), 2.5f);
                }
                else if (charge > 0.05f)
                {
                    DrawArc(center, ringR, -Mathf.Pi * 0.5f, -Mathf.Pi * 0.5f + Mathf.Tau * charge, 28, accent, 3.0f);
                }
                break;
            }
        }

        // Damage smoke, sparks and flickering fire (< 50% HP)
        float hpRatio = (float)(b.Hp / Math.Max(1.0, b.MaxHp));
        if (hpRatio < 0.50f && b.Type != BuildingType.ConcreteSlab)
        {
            int puffCount = hpRatio < 0.25f ? 3 : 2;
            for (int i = 0; i < puffCount; i++)
            {
                float seed = (b.Id * 0.71f + i * 0.37f) % 1f;
                float phase = ReducedMotion ? 0.35f : (float)((_animTime * 0.9 + seed) % 1.0);
                var origin = rect.Position + new GodotVec2(
                    rect.Size.X * (0.28f + 0.44f * ((i * 37 + b.Id * 13) % 10) / 10f),
                    rect.Size.Y * (0.30f + 0.35f * ((i * 19 + b.Id * 7) % 10) / 10f));
                var smokePos = origin + new GodotVec2((phase * 14f - 3f) * s, (-phase * 28f) * s);
                DrawCircle(smokePos, (6f + phase * 11f) * s, new Color(0.12f, 0.11f, 0.10f, (1f - phase) * 0.62f));
                if (hpRatio < 0.35f || i == 0)
                {
                    float flick = ReducedMotion ? 1f : (0.7f + 0.3f * MathF.Sin((float)_animTime * 14f + i * 2.1f));
                    DrawCircle(origin, 5.5f * s * flick, new Color(0.98f, 0.45f, 0.08f, 0.85f));
                    DrawCircle(origin, 2.8f * s * flick, new Color(1f, 0.95f, 0.5f, 0.95f));
                }
            }
        }

        // Low-power vector lightning icon
        if (faction.HasLowPower && def.PowerDelta < 0 && b.Team == TeamId.Player)
        {
            float pulse = ReducedMotion ? 0.9f : (0.45f + 0.5f * MathF.Abs(MathF.Sin((float)_animTime * 5.0f)));
            var badge = rect.Position + new GodotVec2(11f, 11f);
            DrawCircle(badge, 8f, new Color(0f, 0f, 0f, 0.78f));
            var boltCol = new Color(Palette.Warning.R, Palette.Warning.G, Palette.Warning.B, pulse);
            DrawColoredPolygon(new[]
            {
                badge + new GodotVec2(1.5f, -6f),
                badge + new GodotVec2(-4.5f, 1f),
                badge + new GodotVec2(0f, 1f),
                badge + new GodotVec2(-2f, 6.5f),
                badge + new GodotVec2(4.5f, -0.8f),
                badge + new GodotVec2(0.2f, -0.8f)
            }, boltCol);
        }

        // Bare-rock erosion warning dot
        if (!b.OnFullConcrete && b.Team == TeamId.Player && b.Type != BuildingType.ConcreteSlab)
        {
            float pulse = ReducedMotion ? 0.85f : (float)(0.45 + (Math.Sin(_animTime * 6.0) * 0.4));
            DrawCircle(rect.Position + new GodotVec2(rect.Size.X - 9, 9), 5.5f, new Color(Palette.Warning.R, Palette.Warning.G, Palette.Warning.B, pulse));
        }

        // Repairing vector cross indicator
        if (b.IsRepairing)
        {
            var rPos = rect.Position + new GodotVec2(rect.Size.X - 18f, 14f);
            DrawCircle(rPos, 7.5f, new Color(0f, 0f, 0f, 0.72f));
            DrawRect(new Rect2(rPos.X - 2f, rPos.Y - 5f, 4f, 10f), Palette.Success);
            DrawRect(new Rect2(rPos.X - 5f, rPos.Y - 2f, 10f, 4f), Palette.Success);
        }

        // HP bar
        if (b.Hp < b.MaxHp * 0.99 || b.Id == SelectedBuildingId)
        {
            DrawHpBar(new GodotVec2(rect.Position.X + 2, rect.Position.Y - 6), rect.Size.X - 4, hpRatio);
        }
    }

    private void DrawUnit(Unit u, float pxPerTile)
    {
        var sp = WorldToScreen(u.Position.X, u.Position.Y);
        var def = HouseCatalog.UnitsByType[u.Type];
        var houseColor = GameTheme.GetHouseColor(u.House);
        var accent = GameTheme.GetHouseAccent(u.House);
        float alpha = def.IsStealth && u.Team == TeamId.Player ? 0.72f : 1.0f;
        var col = u.FlashTimer > 0.0 ? Colors.White : new Color(houseColor.R, houseColor.G, houseColor.B, alpha);

        bool firing = def.AttackDamage > 0 && u.AttackTimer > def.AttackCooldown - 0.14;
        double walkPhase = _unitVisuals.TryGetValue(u.Id, out var vst) ? vst.WalkPhase : 0.0;

        if (def.Category == UnitCategory.Infantry)
        {
            // Keep infantry clearly readable even at 0.7x zoom
            float unitScale = Math.Max(pxPerTile, 28f);
            float selR = unitScale * 0.44f;
            if (u.IsSelected)
            {
                DrawArc(sp, selR, 0, Mathf.Tau, 24, Palette.Success, 2.3f);
            }
            if (u.IsTemporarilyConverted)
            {
                DrawArc(sp, selR + 3f, 0, Mathf.Tau, 18, new Color("#4ADE80"), 2.0f);
            }

            DrawInfantrySquad(u, sp, unitScale, col, accent, walkPhase, firing, alpha);
            if (u.Hp < u.MaxHp * 0.99 || u.IsSelected)
            {
                DrawHpBar(sp + new GodotVec2(-selR * 0.85f, -selR - 6f), selR * 1.7f, (float)(u.Hp / u.MaxHp));
            }
            return;
        }

        // Ground Vehicles
        float r = (u.Type is UnitType.Devastator or UnitType.Harvester or UnitType.Mcv ? 0.46f
                 : (u.Type is UnitType.Trike or UnitType.StealthRaider ? 0.34f : 0.40f)) * Math.Max(pxPerTile, 24f);

        if (u.IsSelected)
        {
            DrawArc(sp, r + 4.5f, 0, Mathf.Tau, 24, Palette.Success, 2.4f);
        }
        if (u.IsTemporarilyConverted)
        {
            DrawArc(sp, r + 7f, 0, Mathf.Tau, 18, new Color("#4ADE80"), 2.2f);
        }

        DrawVehicle(u, sp, r, col, accent, alpha, firing, pxPerTile);

        if (u.Hp < u.MaxHp * 0.99 || u.IsSelected)
        {
            DrawHpBar(sp + new GodotVec2(-r, -r - 7f), r * 2f, (float)(u.Hp / u.MaxHp));
        }
    }

    private void DrawInfantrySquad(Unit u, GodotVec2 sp, float tilePx, Color houseCol, Color accent, double walkPhase, bool firing, float alpha)
    {
        float aimAng = u.AttackTimer > 0 ? (float)u.TurretAngle : (float)u.FacingAngle;
        var aimDir = new GodotVec2(MathF.Cos(aimAng), MathF.Sin(aimAng));
        var aimRight = new GodotVec2(-aimDir.Y, aimDir.X);
        float s = tilePx / 44f;

        switch (u.Type)
        {
            case UnitType.LightInfantry:
            {
                // 3-soldier staggered tactical wedge
                GodotVec2[] offsets =
                {
                    new(0f, -8.5f * s),
                    new(-9.5f * s, 6.0f * s),
                    new(9.5f * s, 6.5f * s)
                };
                for (int i = 0; i < 3; i++)
                {
                    float stride = ReducedMotion ? 0f : MathF.Sin((float)walkPhase + i * 2.1f);
                    DrawDetailedSoldier(sp + offsets[i], s, 1.0f, houseCol, new Color("#FDE68A"), new Color("#1F2937"), aimDir, aimRight, stride, weaponType: 0, firing: firing && (i == 0 || i == 1), alpha: alpha);
                }
                break;
            }
            case UnitType.Trooper:
            {
                // 2 wide armored heavy anti-tank troopers with shoulder rocket launchers
                GodotVec2[] offsets =
                {
                    new(-8.0f * s, -2.0f * s),
                    new(8.0f * s, 3.0f * s)
                };
                for (int i = 0; i < 2; i++)
                {
                    float stride = ReducedMotion ? 0f : MathF.Sin((float)walkPhase + i * 3.14f);
                    DrawDetailedSoldier(sp + offsets[i], s, 1.24f, houseCol, new Color("#FB923C"), new Color("#0F172A"), aimDir, aimRight, stride, weaponType: 1, firing: firing && i == 0, alpha: alpha);
                }
                break;
            }
            case UnitType.Engineer:
            {
                // High-contrast specialist with white/yellow safety helmet, tool backpack & wrench emblem
                float stride = ReducedMotion ? 0f : MathF.Sin((float)walkPhase);
                // Ground shadow
                DrawCircle(sp + new GodotVec2(1.5f * s, 6.5f * s), 7.5f * s, new Color(0, 0, 0, 0.42f));
                // Animated boots
                DrawCircle(sp + new GodotVec2(-3.2f * s, (5.5f + stride * 2.8f) * s), 2.5f * s, new Color("#111827"));
                DrawCircle(sp + new GodotVec2(3.2f * s, (5.5f - stride * 2.8f) * s), 2.5f * s, new Color("#111827"));
                // Tool backpack
                DrawRect(new Rect2(sp - new GodotVec2(9.0f * s, 3.5f * s), new GodotVec2(5.5f * s, 8.5f * s)), new Color("#475569"));
                DrawRect(new Rect2(sp - new GodotVec2(9.0f * s, 3.5f * s), new GodotVec2(5.5f * s, 8.5f * s)), Colors.Black, false, 1f);
                // Dark jumpsuit + bold house sash
                var torso = new Rect2(sp + new GodotVec2(-5.5f * s, -4.0f * s), new GodotVec2(11.0f * s, 10.5f * s));
                DrawRect(torso, new Color("#1E293B"));
                DrawLine(torso.Position, torso.End, houseCol, Math.Max(2.2f, 3.2f * s));
                DrawRect(torso, Colors.Black, false, 1.2f);
                // White/yellow safety hard hat
                DrawCircle(sp + new GodotVec2(0, -7.0f * s), 5.8f * s, new Color("#FACC15"));
                DrawArc(sp + new GodotVec2(0, -7.0f * s), 5.8f * s, Mathf.Pi, Mathf.Tau, 12, Colors.White, 2.0f);
                DrawArc(sp + new GodotVec2(0, -7.0f * s), 5.8f * s, 0, Mathf.Tau, 14, Colors.Black, 1.1f);
                // Prominent wrench / capture emblem
                var wStart = sp + new GodotVec2(5.5f * s, 2.0f * s);
                var wEnd = sp + new GodotVec2(13.0f * s, -6.5f * s);
                DrawLine(wStart, wEnd, Colors.Black, 4.5f * s);
                DrawLine(wStart, wEnd, new Color("#F8FAFC"), 2.4f * s);
                DrawCircle(wEnd, 3.6f * s, new Color("#F8FAFC"));
                DrawCircle(wEnd + new GodotVec2(1.4f * s, -1.4f * s), 1.6f * s, new Color("#0F172A"));
                break;
            }
            case UnitType.Fremen:
            {
                // 3 stealth desert warriors in sand-gray hooded stillsuits with glowing blue eyes
                GodotVec2[] offsets =
                {
                    new(0f, -9.0f * s),
                    new(-10.0f * s, 6.0f * s),
                    new(10.0f * s, 6.5f * s)
                };
                float fAlpha = u.Team == TeamId.Player ? 0.78f : alpha;
                var cloakCol = new Color(0.68f, 0.62f, 0.52f, fAlpha);
                for (int i = 0; i < 3; i++)
                {
                    float stride = ReducedMotion ? 0f : MathF.Sin((float)walkPhase + i * 2.1f);
                    DrawDetailedSoldier(sp + offsets[i], s, 1.05f, cloakCol, new Color("#38BDF8"), new Color("#3F3931"), aimDir, aimRight, stride, weaponType: 2, firing: firing && (i == 0 || i == 2), alpha: fAlpha);
                }
                break;
            }
            case UnitType.Saboteur:
            {
                // Translucent hooded emerald/dark operative with explosive pack & blinking LED
                float sAlpha = u.Team == TeamId.Player ? 0.70f : 0.90f;
                float stride = ReducedMotion ? 0f : MathF.Sin((float)walkPhase);
                DrawCircle(sp + new GodotVec2(1.5f * s, 6.5f * s), 7.5f * s, new Color(0, 0, 0, 0.35f * sAlpha));
                DrawCircle(sp + new GodotVec2(-3f * s, (5f + stride * 2.8f) * s), 2.3f * s, new Color(0.05f, 0.08f, 0.07f, sAlpha));
                DrawCircle(sp + new GodotVec2(3f * s, (5f - stride * 2.8f) * s), 2.3f * s, new Color(0.05f, 0.08f, 0.07f, sAlpha));
                // Cloak silhouette
                var hood = new[]
                {
                    sp + new GodotVec2(0, -13f * s),
                    sp + new GodotVec2(-9f * s, 5.5f * s),
                    sp + new GodotVec2(9f * s, 5.5f * s)
                };
                DrawColoredPolygon(hood, new Color(0.02f, 0.35f, 0.24f, sAlpha));
                DrawPolyline(new[] { hood[0], hood[1], hood[2], hood[0] }, new Color(0.29f, 0.87f, 0.50f, sAlpha * 0.8f), 1.4f);
                // Hood face shadow & visor
                DrawCircle(sp + new GodotVec2(0, -6.5f * s), 4.0f * s, new Color(0.03f, 0.05f, 0.05f, sAlpha));
                DrawCircle(sp + aimDir * (1.8f * s) + new GodotVec2(0, -6.5f * s), 1.5f * s, accent);
                // Demolition satchel + blinking LED
                var pack = new Rect2(sp + new GodotVec2(4.0f * s, -2.5f * s), new GodotVec2(6.5f * s, 7.5f * s));
                DrawRect(pack, new Color(0.18f, 0.19f, 0.20f, sAlpha));
                bool ledOn = ReducedMotion || ((int)(_animTime * 6.0) % 2 == 0);
                DrawCircle(pack.GetCenter(), 2.3f * s, ledOn ? new Color("#EF4444") : new Color("#7F1D1D"));
                if (ledOn)
                {
                    DrawArc(pack.GetCenter(), 5.0f * s, 0, Mathf.Tau, 12, new Color(0.94f, 0.27f, 0.27f, 0.55f), 1.2f);
                }
                break;
            }
        }
    }

    private void DrawDetailedSoldier(
        GodotVec2 pos, float s, float bulk,
        Color armorCol, Color visorOrAccent, Color darkCol,
        GodotVec2 aimDir, GodotVec2 aimRight,
        float stride, int weaponType, bool firing, float alpha)
    {
        float b = s * bulk;
        // 1. Oval grounded cast shadow
        DrawCircle(pos + new GodotVec2(1.4f * b, 5.2f * b), 5.6f * b, new Color(0f, 0f, 0f, 0.36f * alpha));

        // 2. Animated boots/legs
        var legCol = new Color(darkCol.R, darkCol.G, darkCol.B, alpha);
        DrawCircle(pos + new GodotVec2(-2.2f * b, (4.2f + stride * 2.2f) * b), 1.9f * b, legCol);
        DrawCircle(pos + new GodotVec2(2.2f * b, (4.2f - stride * 2.2f) * b), 1.9f * b, legCol);

        // 3. Torso & wide shoulder pauldrons
        DrawCircle(pos + new GodotVec2(-3.8f * b, -1.0f * b), 2.7f * b, armorCol);
        DrawCircle(pos + new GodotVec2(3.8f * b, -1.0f * b), 2.7f * b, armorCol);
        DrawRect(new Rect2(pos + new GodotVec2(-4.0f * b, -2.8f * b), new GodotVec2(8.0f * b, 6.2f * b)), armorCol);
        DrawRect(new Rect2(pos + new GodotVec2(-4.0f * b, -2.8f * b), new GodotVec2(8.0f * b, 6.2f * b)), new Color(0, 0, 0, 0.7f * alpha), false, 1.0f);

        // 4. Rounded helmet + visor oriented to FacingAngle
        var head = pos + new GodotVec2(0, -4.6f * b);
        if (weaponType == 2)
        {
            // Fremen pointed desert hood
            DrawColoredPolygon(new[] { head + new GodotVec2(0, -4.6f * b), head + new GodotVec2(-4.2f * b, 2.2f * b), head + new GodotVec2(4.2f * b, 2.2f * b) }, armorCol);
            DrawCircle(head, 3.0f * b, legCol);
            // Glowing blue Eyes of Ibad!
            var eyeBase = head + aimDir * (1.2f * b);
            DrawCircle(eyeBase - aimRight * (1.0f * b), 1.15f * b, new Color("#38BDF8"));
            DrawCircle(eyeBase + aimRight * (1.0f * b), 1.15f * b, new Color("#38BDF8"));
        }
        else
        {
            DrawCircle(head, 3.6f * b, armorCol.Lightened(0.12f));
            DrawArc(head, 3.6f * b, 0, Mathf.Tau, 12, new Color(0, 0, 0, 0.75f * alpha), 1.0f);
            var visorPos = head + aimDir * (1.6f * b);
            DrawLine(visorPos - aimRight * (2.0f * b), visorPos + aimRight * (2.0f * b), visorOrAccent, Math.Max(1.4f, 1.8f * b));
        }

        // 5. Weapon oriented to target
        if (weaponType == 1)
        {
            // Shoulder-mounted rocket launcher with red/amber warhead tip
            var wBack = pos + aimRight * (3.6f * b) - aimDir * (4.0f * b) + new GodotVec2(0, -2.5f * b);
            var wFront = pos + aimRight * (3.6f * b) + aimDir * (9.5f * b) + new GodotVec2(0, -2.5f * b);
            DrawLine(wBack, wFront, new Color(0, 0, 0, 0.8f * alpha), Math.Max(3.4f, 4.4f * b));
            DrawLine(wBack, wFront, new Color("#475569"), Math.Max(2.2f, 2.8f * b));
            DrawCircle(wFront + aimDir * (1.4f * b), Math.Max(1.8f, 2.1f * b), new Color("#EF4444"));
            if (firing)
            {
                DrawCircle(wFront + aimDir * (4.5f * b), 4.8f * b, new Color("#FEF08A"));
                DrawCircle(wBack - aimDir * (3.0f * b), 3.6f * b, new Color("#FB923C", 0.75f));
            }
        }
        else
        {
            // Rifle / Maula rifle
            float len = weaponType == 2 ? 10.5f : 8.2f;
            var wStart = pos + aimRight * (2.4f * b) + new GodotVec2(0, -1.0f * b);
            var wEnd = wStart + aimDir * (len * b);
            DrawLine(wStart, wEnd, new Color(0.10f, 0.11f, 0.13f, alpha), Math.Max(1.8f, 2.0f * b));
            if (firing)
            {
                DrawCircle(wEnd + aimDir * (1.8f * b), 3.6f * b, new Color("#FEF08A"));
            }
        }
    }

    private void DrawVehicle(Unit u, GodotVec2 sp, float r, Color col, Color accent, float alpha, bool firing, float pxPerTile)
    {
        var def = HouseCatalog.UnitsByType[u.Type];
        var fwd = new GodotVec2((float)Math.Cos(u.FacingAngle), (float)Math.Sin(u.FacingAngle));
        var right = new GodotVec2(-fwd.Y, fwd.X);
        var tDir = new GodotVec2((float)Math.Cos(u.TurretAngle), (float)Math.Sin(u.TurretAngle));
        var tRight = new GodotVec2(-tDir.Y, tDir.X);

        // Ground shadow
        var shOff = new GodotVec2(3.5f, 4.5f);
        DrawRotatedRect(sp + shOff, fwd, right, r * 1.15f, r * 0.9f, new Color(0, 0, 0, 0.36f * alpha));

        switch (u.Type)
        {
            case UnitType.Harvester:
            {
                // 6 heavy tread pods (3 per side)
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int pod = -1; pod <= 1; pod++)
                    {
                        var podPos = sp + fwd * (pod * r * 0.72f) + right * (side * r * 0.80f);
                        DrawRotatedRect(podPos, fwd, right, r * 0.28f, r * 0.21f, new Color("#1A1A1A"));
                    }
                }
                // Industrial beveled body
                DrawRotatedRect(sp, fwd, right, r * 1.12f, r * 0.72f, new Color("#B45309"));
                DrawRotatedRect(sp, fwd, right, r * 1.12f, r * 0.72f, Colors.Black, filled: false, lineWidth: 1.5f);
                // Front armored cab + cyan windshield
                var cabPos = sp + fwd * (r * 0.62f);
                DrawRotatedRect(cabPos, fwd, right, r * 0.38f, r * 0.56f, col);
                DrawRotatedRect(cabPos + fwd * (r * 0.14f), fwd, right, r * 0.18f, r * 0.44f, new Color("#38BDF8"));
                // Rear spice hopper that fills live with orange melange
                var hopCenter = sp - fwd * (r * 0.34f);
                DrawRotatedRect(hopCenter, fwd, right, r * 0.54f, r * 0.56f, new Color("#291709"));
                float cargoRatio = Math.Clamp((float)(u.Cargo / Math.Max(1, def.MaxCargo)), 0f, 1f);
                if (cargoRatio > 0.03f)
                {
                    DrawRotatedRect(hopCenter - fwd * (r * 0.48f * (1f - cargoRatio)), fwd, right, r * 0.48f * cargoRatio, r * 0.48f, Palette.SpiceRich);
                    DrawCircle(hopCenter, r * 0.20f * cargoRatio, new Color("#FDE047", 0.75f));
                }
                // Harvest dust clouds
                if (u.HarvesterState == HarvesterState.Harvesting)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float ph = ReducedMotion ? (i * 0.33f) : (float)((_animTime * 2.2 + i * 0.33) % 1.0);
                        var dPos = sp + fwd * (r * 0.9f) + right * ((i - 1) * r * 0.45f) + new GodotVec2(0, -ph * 10f);
                        DrawCircle(dPos, r * (0.20f + ph * 0.22f), new Color(0.95f, 0.52f, 0.14f, (1f - ph) * 0.55f));
                    }
                }
                break;
            }
            case UnitType.Mcv:
            {
                // Massive armored 6-track flatbed
                DrawRotatedRect(sp - right * (r * 0.76f), fwd, right, r * 1.15f, r * 0.22f, new Color("#1A1A1A"));
                DrawRotatedRect(sp + right * (r * 0.76f), fwd, right, r * 1.15f, r * 0.22f, new Color("#1A1A1A"));
                DrawRotatedRect(sp, fwd, right, r * 1.18f, r * 0.68f, col);
                DrawRotatedRect(sp, fwd, right, r * 1.18f, r * 0.68f, Colors.Black, filled: false, lineWidth: 1.6f);
                // Folded construction module + hazard stripe
                DrawRotatedRect(sp - fwd * (r * 0.24f), fwd, right, r * 0.66f, r * 0.54f, new Color("#F59E0B"));
                DrawRotatedRect(sp - fwd * (r * 0.24f), fwd, right, r * 0.50f, r * 0.36f, new Color("#334155"));
                DrawLine(sp - fwd * (r * 0.7f), sp + fwd * (r * 0.2f), new Color("#FDE047"), 3.0f);
                // Front cab & blue windshield
                DrawRotatedRect(sp + fwd * (r * 0.78f), fwd, right, r * 0.24f, r * 0.46f, new Color("#38BDF8"));
                break;
            }
            case UnitType.Trike:
            case UnitType.StealthRaider:
            {
                // Narrow 3-wheeled agile scout chassis
                DrawCircle(sp - fwd * (r * 0.55f) - right * (r * 0.55f), r * 0.26f, new Color("#111317"));
                DrawCircle(sp - fwd * (r * 0.55f) + right * (r * 0.55f), r * 0.26f, new Color("#111317"));
                DrawCircle(sp + fwd * (r * 0.70f), r * 0.24f, new Color("#111317"));
                var bodyCol = u.Type == UnitType.StealthRaider ? new Color(0.02f, 0.52f, 0.36f, alpha) : col;
                var nose = sp + fwd * (r * 1.05f);
                var bl = sp - fwd * (r * 0.85f) - right * (r * 0.62f);
                var br = sp - fwd * (r * 0.85f) + right * (r * 0.62f);
                DrawColoredPolygon(new[] { nose, br, bl }, bodyCol);
                DrawPolyline(new[] { nose, br, bl, nose }, u.Type == UnitType.StealthRaider ? new Color(0.29f, 0.87f, 0.5f, alpha) : Colors.Black, 1.5f);
                // Windshield
                DrawCircle(sp + fwd * (r * 0.15f), r * 0.28f, new Color("#38BDF8", alpha));
                // Swivel machine gun
                DrawLine(sp, sp + tDir * (r * 1.05f), Colors.WhiteSmoke, 2.2f);
                if (firing) DrawCircle(sp + tDir * (r * 1.15f), r * 0.28f, new Color("#FEF08A"));
                break;
            }
            case UnitType.Quad:
            {
                // 4 sturdy wheels + twin missile pods
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        DrawRotatedRect(sp + fwd * (sx * r * 0.58f) + right * (sy * r * 0.70f), fwd, right, r * 0.30f, r * 0.20f, new Color("#111317"));
                DrawRotatedRect(sp, fwd, right, r * 0.88f, r * 0.62f, col);
                DrawRotatedRect(sp, fwd, right, r * 0.88f, r * 0.62f, Colors.Black, filled: false, lineWidth: 1.5f);
                DrawLine(sp - tRight * (r * 0.28f), sp - tRight * (r * 0.28f) + tDir * (r * 0.95f), new Color("#FB923C"), 3.0f);
                DrawLine(sp + tRight * (r * 0.28f), sp + tRight * (r * 0.28f) + tDir * (r * 0.95f), new Color("#FB923C"), 3.0f);
                if (firing) DrawCircle(sp + tDir * (r * 1.1f), r * 0.32f, new Color("#FEF08A"));
                break;
            }
            case UnitType.Devastator:
            {
                // Double-hull heavy Harkonnen juggernaut with pulsing self-destruct warning
                bool critical = u.Hp <= u.MaxHp * 0.28;
                if (critical)
                {
                    float pulse = ReducedMotion ? 0.8f : (0.35f + 0.65f * MathF.Abs(MathF.Sin((float)_animTime * 9.0f)));
                    DrawArc(sp, r + 5f, 0, Mathf.Tau, 24, new Color(0.98f, 0.2f, 0.2f, pulse), 3.5f);
                }
                DrawRotatedRect(sp - right * (r * 0.82f), fwd, right, r * 1.12f, r * 0.28f, new Color("#111317"));
                DrawRotatedRect(sp + right * (r * 0.82f), fwd, right, r * 1.12f, r * 0.28f, new Color("#111317"));
                DrawRotatedRect(sp, fwd, right, r * 1.05f, r * 0.72f, col.Darkened(0.15f));
                DrawRotatedRect(sp, fwd, right, r * 1.05f, r * 0.72f, Colors.Black, filled: false, lineWidth: 1.8f);
                // Dual heavy plasma cannons
                DrawLine(sp + tRight * (r * 0.34f), sp + tRight * (r * 0.34f) + tDir * (r * 1.35f), Colors.Black, 5.5f);
                DrawLine(sp - tRight * (r * 0.34f), sp - tRight * (r * 0.34f) + tDir * (r * 1.35f), Colors.Black, 5.5f);
                DrawLine(sp + tRight * (r * 0.34f), sp + tRight * (r * 0.34f) + tDir * (r * 1.30f), new Color("#F59E0B"), 3.2f);
                DrawLine(sp - tRight * (r * 0.34f), sp - tRight * (r * 0.34f) + tDir * (r * 1.30f), new Color("#F59E0B"), 3.2f);
                DrawCircle(sp, r * 0.56f, new Color("#7F1D1D"));
                DrawCircle(sp, r * 0.28f, critical ? new Color("#FEF08A") : accent);
                if (firing)
                {
                    DrawCircle(sp + tRight * (r * 0.34f) + tDir * (r * 1.38f), r * 0.35f, new Color("#EF4444"));
                    DrawCircle(sp - tRight * (r * 0.34f) + tDir * (r * 1.38f), r * 0.35f, new Color("#EF4444"));
                }
                break;
            }
            case UnitType.SonicTank:
            {
                DrawStandardTracksAndHull(sp, fwd, right, r, col);
                // Bright cyan parabolic sonic emitter dish
                DrawCircle(sp, r * 0.48f, new Color("#0284C7"));
                DrawArc(sp + tDir * (r * 0.26f), r * 0.56f, (float)u.TurretAngle - 0.95f, (float)u.TurretAngle + 0.95f, 12, new Color("#E0F2FE"), 3.6f);
                DrawCircle(sp + tDir * (r * 0.40f), r * 0.20f, new Color("#38BDF8"));
                if (firing)
                {
                    DrawArc(sp + tDir * (r * 0.8f), r * 0.85f, (float)u.TurretAngle - 0.7f, (float)u.TurretAngle + 0.7f, 12, new Color("#7DD3FC"), 3.0f);
                }
                break;
            }
            case UnitType.Deviator:
            {
                DrawStandardTracksAndHull(sp, fwd, right, r, col);
                // Nerve-gas green warhead turret + hazard stripes
                DrawCircle(sp, r * 0.48f, new Color("#15803D"));
                DrawLine(sp - tRight * (r * 0.24f), sp - tRight * (r * 0.24f) + tDir * (r * 1.12f), new Color("#4ADE80"), 4.2f);
                DrawLine(sp + tRight * (r * 0.24f), sp + tRight * (r * 0.24f) + tDir * (r * 1.12f), new Color("#4ADE80"), 4.2f);
                DrawCircle(sp + tDir * (r * 1.12f) - tRight * (r * 0.24f), r * 0.17f, new Color("#BBF7D0"));
                DrawCircle(sp + tDir * (r * 1.12f) + tRight * (r * 0.24f), r * 0.17f, new Color("#BBF7D0"));
                if (firing) DrawCircle(sp + tDir * (r * 1.25f), r * 0.42f, new Color(0.29f, 0.87f, 0.50f, 0.75f));
                break;
            }
            case UnitType.MissileTank:
            {
                DrawStandardTracksAndHull(sp, fwd, right, r, col);
                // Elevated multi-tube rocket rack
                DrawRotatedRect(sp, tDir, tRight, r * 0.56f, r * 0.52f, new Color("#334155"));
                DrawRotatedRect(sp, tDir, tRight, r * 0.56f, r * 0.52f, Colors.Black, filled: false, lineWidth: 1.4f);
                foreach (float off in new[] { -0.28f, 0f, 0.28f })
                {
                    DrawCircle(sp + tDir * (r * 0.62f) + tRight * (r * off), Math.Max(2f, r * 0.14f), new Color("#EF4444"));
                }
                if (firing) DrawCircle(sp + tDir * (r * 0.85f), r * 0.36f, new Color("#FB923C"));
                break;
            }
            case UnitType.SiegeTank:
            {
                DrawStandardTracksAndHull(sp, fwd, right, r * 1.08f, col);
                // Heavy artillery boxy turret + long cannon with muzzle brake
                DrawLine(sp, sp + tDir * (r * 1.48f), Colors.Black, 6.0f);
                DrawLine(sp, sp + tDir * (r * 1.44f), new Color("#CBD5E1"), 3.6f);
                DrawRotatedRect(sp + tDir * (r * 1.44f), tDir, tRight, r * 0.14f, r * 0.22f, new Color("#475569"));
                DrawRotatedRect(sp, tDir, tRight, r * 0.56f, r * 0.48f, accent.Darkened(0.2f));
                DrawRotatedRect(sp, tDir, tRight, r * 0.56f, r * 0.48f, Colors.Black, filled: false, lineWidth: 1.4f);
                if (firing) DrawCircle(sp + tDir * (r * 1.62f), r * 0.44f, new Color("#FEF08A"));
                break;
            }
            default:
            {
                // CombatTank
                DrawStandardTracksAndHull(sp, fwd, right, r, col);
                DrawLine(sp, sp + tDir * (r * 1.24f), Colors.Black, 4.6f);
                DrawLine(sp, sp + tDir * (r * 1.20f), new Color("#E2E8F0"), 2.6f);
                DrawCircle(sp, r * 0.44f, accent.Darkened(0.18f));
                DrawArc(sp, r * 0.44f, 0, Mathf.Tau, 14, Colors.Black, 1.3f);
                if (firing) DrawCircle(sp + tDir * (r * 1.32f), r * 0.34f, new Color("#FEF08A"));
                break;
            }
        }
    }

    private void DrawStandardTracksAndHull(GodotVec2 sp, GodotVec2 fwd, GodotVec2 right, float r, Color col)
    {
        DrawRotatedRect(sp - right * (r * 0.72f), fwd, right, r * 1.06f, r * 0.24f, new Color("#1A1A1A"));
        DrawRotatedRect(sp + right * (r * 0.72f), fwd, right, r * 1.06f, r * 0.24f, new Color("#1A1A1A"));
        DrawRotatedRect(sp, fwd, right, r * 0.96f, r * 0.62f, col);
        DrawRotatedRect(sp, fwd, right, r * 0.96f, r * 0.62f, Colors.Black, filled: false, lineWidth: 1.5f);
    }

    private void DrawRotatedRect(GodotVec2 center, GodotVec2 fwd, GodotVec2 right, float halfLen, float halfWidth, Color col, bool filled = true, float lineWidth = 1.5f)
    {
        var pts = new[]
        {
            center + fwd * halfLen - right * halfWidth,
            center + fwd * halfLen + right * halfWidth,
            center - fwd * halfLen + right * halfWidth,
            center - fwd * halfLen - right * halfWidth
        };
        if (filled) DrawColoredPolygon(pts, col);
        else DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, col, lineWidth);
    }

    private void DrawAircraft(Unit u, float pxPerTile)
    {
        var sp = WorldToScreen(u.Position.X, u.Position.Y);
        var shadow = sp + new GodotVec2(14f, 18f);
        float r = (u.Type == UnitType.Carryall ? 0.58f : 0.44f) * pxPerTile;
        var col = GameTheme.GetHouseColor(u.House);
        var accent = GameTheme.GetHouseAccent(u.House);
        var fwd = new GodotVec2((float)Math.Cos(u.FacingAngle), (float)Math.Sin(u.FacingAngle));
        var right = new GodotVec2(-fwd.Y, fwd.X);

        // Ground shadow
        DrawCircle(shadow, r * 0.72f, new Color(0, 0, 0, 0.28f));

        if (u.Type == UnitType.Carryall)
        {
            // Slung Harvester or CHOAM cargo crate visibly dangling underneath
            bool carrying = u.CarryingUnitId != 0 || u.IsStarportDelivery || u.DeliveryPayload.Count > 0;
            if (carrying)
            {
                var slungPos = sp + new GodotVec2(0, r * 0.46f);
                DrawLine(sp - right * (r * 0.35f), slungPos - right * (r * 0.30f), new Color("#94A3B8"), 1.6f);
                DrawLine(sp + right * (r * 0.35f), slungPos + right * (r * 0.30f), new Color("#94A3B8"), 1.6f);
                DrawRotatedRect(slungPos, fwd, right, r * 0.48f, r * 0.34f, new Color("#D97706"));
                DrawRotatedRect(slungPos, fwd, right, r * 0.48f, r * 0.34f, Colors.Black, filled: false, lineWidth: 1.5f);
                DrawRotatedRect(slungPos - fwd * (r * 0.14f), fwd, right, r * 0.22f, r * 0.24f, Palette.SpiceRich);
            }

            // Heavy fuselage & twin booms
            DrawRotatedRect(sp, fwd, right, r * 0.95f, r * 0.36f, col);
            DrawRotatedRect(sp, fwd, right, r * 0.95f, r * 0.36f, Colors.Black, filled: false, lineWidth: 1.5f);
            DrawLine(sp - right * (r * 1.15f), sp + right * (r * 1.15f), new Color("#CBD5E1"), 6.5f);
            DrawCircle(sp + fwd * (r * 0.60f), r * 0.22f, accent);

            // Twin animated spinning rotors
            float rotAng = ReducedMotion ? 0.5f : (float)(_animTime * 19.0);
            foreach (float side in new[] { -1.0f, 1.0f })
            {
                var rc = sp + right * (side * r * 1.02f);
                DrawCircle(rc, r * 0.52f, new Color(0.85f, 0.90f, 0.95f, 0.22f));
                DrawArc(rc, r * 0.52f, 0, Mathf.Tau, 16, new Color(1f, 1f, 1f, 0.42f), 1.4f);
                for (int b = 0; b < 3; b++)
                {
                    float a = rotAng * side + b * (Mathf.Tau / 3f);
                    var blade = new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * (r * 0.48f);
                    DrawLine(rc - blade, rc + blade, new Color("#1E293B"), 2.4f);
                }
            }
        }
        else
        {
            // Ornithopter with rapidly flapping dragonfly wings
            float flap = ReducedMotion ? 0.35f : MathF.Sin((float)_animTime * 28.0f + u.Id);
            float wingSpan = r * (1.28f + 0.32f * flap);
            var wColor = new Color(0.92f, 0.96f, 1f, 0.68f);

            // Left & right paired flapping wings
            DrawColoredPolygon(new[] { sp, sp - right * wingSpan + fwd * (r * 0.38f), sp - right * (wingSpan * 0.85f) - fwd * (r * 0.28f) }, wColor);
            DrawColoredPolygon(new[] { sp, sp + right * wingSpan + fwd * (r * 0.38f), sp + right * (wingSpan * 0.85f) - fwd * (r * 0.28f) }, wColor);

            // Sleek fuselage & cockpit
            DrawLine(sp - fwd * (r * 0.95f), sp + fwd * (r * 0.92f), Colors.Black, 6.2f);
            DrawLine(sp - fwd * (r * 0.90f), sp + fwd * (r * 0.88f), col.Lightened(0.18f), 4.0f);
            DrawCircle(sp + fwd * (r * 0.45f), r * 0.22f, accent);
        }
    }

    private void DrawSandworm(Sandworm w, float pxPerTile)
    {
        var sp = WorldToScreen(w.Position.X, w.Position.Y);
        if (w.State == WormState.Patrolling)
        {
            float baseR = 0.55f * pxPerTile;
            float pulse = (float)(Math.Sin(w.SeismicPulse) * 0.24f);
            DrawArc(sp, baseR + pulse * pxPerTile, 0, Mathf.Tau, 24, new Color("#92400E", 0.50f), 2.5f);
            DrawArc(sp, baseR * 0.6f, 0, Mathf.Tau, 18, new Color("#D97706", 0.32f), 1.8f);
            return;
        }

        if (w.State == WormState.Alerted)
        {
            for (int i = 0; i < 3; i++)
            {
                float ringPhase = (float)((w.SeismicPulse * 0.8 + i * 0.33) % 1.0);
                float ringR = (0.55f + ringPhase * 1.45f) * pxPerTile;
                DrawArc(sp, ringR, 0, Mathf.Tau, 28, new Color(0.96f, 0.62f, 0.04f, (1f - ringPhase) * 0.85f), 3.0f);
            }
            DrawCircle(sp, 0.48f * pxPerTile, new Color("#78350F", 0.68f));
            return;
        }

        // Surfacing / Engulfing / Submerging Shai-Hulud with ringed body segments & radial toothed maw!
        float open = (float)Math.Max(0.28, w.EmergeProgress);
        float radius = (0.82f + (open * 0.72f)) * pxPerTile;
        var backDir = new GodotVec2(-(float)Math.Cos(w.Heading), -(float)Math.Sin(w.Heading));

        // 4 curved armored sandy body rings trailing behind
        for (int seg = 4; seg >= 1; seg--)
        {
            float segR = radius * (1.0f - seg * 0.11f);
            var segPos = sp + backDir * (seg * radius * 0.42f);
            DrawCircle(segPos, segR * 1.06f, new Color("#2D1405", 0.75f));
            DrawCircle(segPos, segR * 0.94f, seg % 2 == 0 ? new Color("#78350F") : new Color("#92400E"));
            DrawArc(segPos, segR * 0.94f, 0, Mathf.Tau, 20, new Color("#D97706", 0.5f), 2.0f);
        }

        // Outer churned sand lip
        DrawCircle(sp, radius * 1.12f, new Color("#92400E", 0.65f));
        DrawCircle(sp, radius, new Color("#451A03"));
        DrawCircle(sp, radius * 0.76f, new Color("#1C0A04"));
        // 16 sharp ivory crystalline radial teeth
        for (int i = 0; i < 16; i++)
        {
            float a = i * (Mathf.Tau / 16f);
            var tip = sp + new GodotVec2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * 0.30f);
            var b1 = sp + new GodotVec2(Mathf.Cos(a - 0.12f), Mathf.Sin(a - 0.12f)) * (radius * 0.78f);
            var b2 = sp + new GodotVec2(Mathf.Cos(a + 0.12f), Mathf.Sin(a + 0.12f)) * (radius * 0.78f);
            DrawColoredPolygon(new[] { tip, b1, b2 }, i % 2 == 0 ? new Color("#FEF3C7") : new Color("#FDE68A"));
        }
    }

    private void DrawProjectile(Projectile p, float pxPerTile)
    {
        var sp = WorldToScreen(p.Position.X, p.Position.Y);
        var dir = (p.TargetPos - p.StartPos).Normalized();
        var d = new GodotVec2((float)dir.X, (float)dir.Y);
        switch (p.Type)
        {
            case ProjectileType.Bullet:
                DrawLine(sp - d * 5f, sp + d * 4f, new Color("#FEF08A"), Math.Max(2f, pxPerTile * 0.06f));
                break;
            case ProjectileType.CannonShell:
                DrawCircle(sp, Math.Max(3.2f, pxPerTile * 0.10f), new Color("#FDE68A"));
                DrawLine(sp - d * 9f, sp, new Color(0.98f, 0.75f, 0.15f, 0.65f), 2.5f);
                break;
            case ProjectileType.Rocket:
                DrawLine(sp - d * 12f, sp, new Color(0.85f, 0.85f, 0.85f, 0.55f), 3.0f);
                DrawCircle(sp, Math.Max(3.5f, pxPerTile * 0.11f), new Color("#FB923C"));
                DrawCircle(sp + d * 3f, Math.Max(2f, pxPerTile * 0.06f), Colors.White);
                break;
            case ProjectileType.Plasma:
                DrawCircle(sp, Math.Max(4.5f, pxPerTile * 0.16f), new Color("#EF4444"));
                DrawCircle(sp, Math.Max(2.2f, pxPerTile * 0.09f), new Color("#FEF08A"));
                break;
            case ProjectileType.DeviatorGas:
                DrawCircle(sp, Math.Max(5f, pxPerTile * 0.17f), new Color(0.29f, 0.87f, 0.50f, 0.85f));
                DrawArc(sp, Math.Max(6f, pxPerTile * 0.22f), 0, Mathf.Tau, 14, new Color("#BBF7D0"), 1.6f);
                break;
            case ProjectileType.DeathHand:
                DrawLine(sp - (d * 20f), sp + (d * 13f), new Color("#EF4444"), 6.5f);
                DrawCircle(sp + (d * 13f), 8.0f, new Color("#FEF08A"));
                break;
        }
    }

    private void DrawEffect(VisualEffect ef, float pxPerTile)
    {
        float t = Math.Clamp((float)(ef.Age / Math.Max(0.01, ef.Duration)), 0f, 1f);
        var sp = WorldToScreen(ef.Position.X, ef.Position.Y);
        switch (ef.Kind)
        {
            case "sonic_beam":
                var ep = WorldToScreen(ef.EndPosition.X, ef.EndPosition.Y);
                DrawLine(sp, ep, new Color(0.22f, 0.74f, 0.97f, 1f - t), 12f * (1f - (t * 0.5f)));
                DrawLine(sp, ep, new Color(1f, 1f, 1f, (1f - t) * 0.92f), 3.8f);
                // Concentric sonic wave rings along beam
                for (int w = 0; w < 3; w++)
                {
                    float frac = Math.Clamp((t + w * 0.22f) % 1.0f, 0f, 1f);
                    var rp = sp.Lerp(ep, frac);
                    DrawArc(rp, (8f + frac * 16f), 0, Mathf.Tau, 16, new Color(0.49f, 0.83f, 0.99f, (1f - t) * 0.7f), 2.0f);
                }
                break;
            case "deviator_gas":
                DrawCircle(sp, (float)ef.Radius * pxPerTile * (0.5f + t * 0.65f), new Color(0.29f, 0.87f, 0.5f, (1f - t) * 0.48f));
                DrawArc(sp, (float)ef.Radius * pxPerTile * (0.6f + t * 0.6f), 0, Mathf.Tau, 20, new Color(0.73f, 0.97f, 0.81f, (1f - t) * 0.65f), 2.2f);
                break;
            case "death_hand":
                float r = (float)ef.Radius * pxPerTile * (0.3f + (t * 0.9f));
                DrawCircle(sp, r, new Color(0.98f, 0.45f, 0.08f, (1f - t) * 0.68f));
                DrawCircle(sp, r * 0.55f, new Color(1f, 0.96f, 0.65f, (1f - t) * 0.85f));
                DrawArc(sp, r * 1.15f, 0, Mathf.Tau, 32, new Color(1f, 0.95f, 0.6f, 1f - t), 5.5f);
                break;
            case "spice_bloom":
                float br = (float)ef.Radius * pxPerTile * (0.3f + (t * 0.8f));
                DrawArc(sp, br, 0, Mathf.Tau, 28, new Color(0.97f, 0.45f, 0.08f, 1f - t), 4f);
                break;
            case "worm_burst":
                float wr = (float)ef.Radius * pxPerTile * (0.35f + (t * 0.75f));
                DrawArc(sp, wr, 0, Mathf.Tau, 28, new Color(0.99f, 0.85f, 0.45f, 1f - t), 4.5f);
                break;
            default:
                // Multi-layer explosion + shockwave ring
                float er = (float)ef.Radius * pxPerTile * (0.35f + (t * 0.78f));
                DrawCircle(sp, er, new Color(0.22f, 0.16f, 0.12f, (1f - t) * 0.55f));
                DrawCircle(sp, er * 0.85f, new Color(0.97f, 0.45f, 0.09f, (1f - t) * 0.78f));
                DrawCircle(sp, er * 0.44f, new Color(1f, 0.97f, 0.75f, (1f - t) * 0.92f));
                DrawArc(sp, er * 1.12f, 0, Mathf.Tau, 22, new Color(1f, 0.85f, 0.45f, (1f - t) * 0.65f), 2.6f);
                break;
        }
    }

    private void DrawHoverTooltip()
    {
        if (Session == null) return;
        var world = ScreenToWorld(_lastMouseScreen);
        var simPos = new SimVec2(world.X, world.Y);

        string? title = null;
        string? line2 = null;
        string? line3 = null;
        HouseId house = HouseId.Atreides;

        var u = Session.PickUnitAt(simPos, 0.72);
        if (u != null && u.IsAlive && !u.IsCarried && Session.IsUnitVisibleToTeam(u, TeamId.Player))
        {
            var def = HouseCatalog.UnitsByType[u.Type];
            house = u.House;
            title = $"{def.Name} · {HouseCatalog.HousesById[u.House].ShortName}";
            int pct = (int)Math.Round(u.Hp / Math.Max(1.0, u.MaxHp) * 100.0);
            line2 = $"HP: {(int)u.Hp} / {(int)u.MaxHp} ({pct} %)";
            if (u.Type == UnitType.Harvester)
            {
                int cargoPct = (int)Math.Round(u.Cargo / Math.Max(1, def.MaxCargo) * 100.0);
                string st = u.HarvesterState switch
                {
                    HarvesterState.Harvesting => "Cosechando",
                    HarvesterState.ReturningToRefinery => "Regresando a Refinería",
                    HarvesterState.Unloading => "Descargando",
                    HarvesterState.SeekingSpice => "Buscando especia",
                    HarvesterState.RescuedByCarryall => "Rescatada por Carryall",
                    _ => "En espera"
                };
                line3 = $"{st} · Especia {cargoPct} %";
            }
            else if (u.IsTemporarilyConverted) line3 = "Estado: Convertido (Deviator)";
            else if (def.IsStealth) line3 = "Estado: Sigilo activo";
            else
            {
                line3 = u.Order switch
                {
                    UnitOrder.AttackTarget or UnitOrder.AttackMove => "Estado: En combate",
                    UnitOrder.Move => "Estado: En movimiento",
                    UnitOrder.Capture => "Estado: Capturando",
                    UnitOrder.Sabotage => "Estado: Saboteando",
                    _ => "Estado: En guardia"
                };
            }
        }
        else
        {
            var b = Session.PickBuildingAt(simPos);
            if (b != null && b.IsAlive && (b.Team == TeamId.Player || Session.GetTile(b.TileX, b.TileY).Fog != FogState.Unexplored))
            {
                var def = HouseCatalog.BuildingsByType[b.Type];
                var faction = Session.GetFaction(b.Team);
                house = b.House;
                title = $"{def.Name} · {HouseCatalog.HousesById[b.House].ShortName}";
                int pct = (int)Math.Round(b.Hp / Math.Max(1.0, b.MaxHp) * 100.0);
                line2 = $"HP: {(int)b.Hp} / {(int)b.MaxHp} ({pct} %)";
                if (b.Type == BuildingType.SpiceSilo || b.Type == BuildingType.Refinery)
                {
                    int spPct = (int)Math.Round(faction.Solaris / Math.Max(1, faction.SiloCapacity) * 100.0);
                    line3 = $"Almacén: {(int)faction.Solaris}/{faction.SiloCapacity} ({spPct} %)";
                }
                else if (b.Type == BuildingType.Palace)
                {
                    int cPct = (int)Math.Clamp(faction.PalaceCharge / Math.Max(1.0, faction.PalaceChargeTime) * 100.0, 0, 100);
                    line3 = faction.PalaceReady ? "¡Superarma LISTA!" : $"Cargando superarma: {cPct} %";
                }
                else if (b.IsRepairing) line3 = "Estado: Reparando";
                else if (!b.OnFullConcrete && b.Type != BuildingType.ConcreteSlab) line3 = "⚠ Sin losa (sufre erosión)";
                else if (faction.HasLowPower && def.PowerDelta < 0) line3 = "⚠ Déficit de energía";
                else line3 = "Estado: Operativo";
            }
        }

        if (title == null) return;

        var font = ThemeDB.FallbackFont;
        const int fSize = 14;
        float w1 = font.GetStringSize(title, HorizontalAlignment.Left, -1, fSize).X;
        float w2 = font.GetStringSize(line2!, HorizontalAlignment.Left, -1, fSize).X;
        float w3 = font.GetStringSize(line3!, HorizontalAlignment.Left, -1, fSize).X;
        float cardW = Math.Max(w1, Math.Max(w2, w3)) + 20f;
        const float cardH = 64f;

        var pos = _lastMouseScreen + new GodotVec2(18f, 18f);
        if (pos.X + cardW > Size.X - 8f) pos.X = _lastMouseScreen.X - cardW - 12f;
        if (pos.Y + cardH > Size.Y - 8f) pos.Y = _lastMouseScreen.Y - cardH - 12f;
        pos.X = Math.Max(6f, pos.X);
        pos.Y = Math.Max(6f, pos.Y);

        var rect = new Rect2(pos, new GodotVec2(cardW, cardH));
        DrawRect(rect, new Color(Palette.BgWindow.R, Palette.BgWindow.G, Palette.BgWindow.B, 0.94f));
        DrawRect(rect, GameTheme.GetHouseAccent(house), false, 2.0f);
        DrawString(font, pos + new GodotVec2(10, 19), title, HorizontalAlignment.Left, -1, fSize, Palette.Accent);
        DrawString(font, pos + new GodotVec2(10, 38), line2!, HorizontalAlignment.Left, -1, fSize, Palette.TextPrimary);
        DrawString(font, pos + new GodotVec2(10, 56), line3!, HorizontalAlignment.Left, -1, fSize, Palette.TextMuted);
    }

    private void DrawPlacementPreview(BuildingType type, float pxPerTile)
    {
        if (Session == null) return;
        var world = ScreenToWorld(_lastMouseScreen);
        int tx = (int)Math.Floor(world.X);
        int ty = (int)Math.Floor(world.Y);
        var def = HouseCatalog.BuildingsByType[type];
        var eval = Session.EvaluatePlacement(TeamId.Player, type, tx, ty);

        Color fill = eval.Status switch
        {
            PlacementStatus.ValidConcrete => new Color(0.13f, 0.77f, 0.37f, 0.38f),
            PlacementStatus.ValidBareRock => new Color(0.96f, 0.62f, 0.04f, 0.42f),
            _ => new Color(0.94f, 0.27f, 0.27f, 0.40f)
        };
        Color border = eval.Status switch
        {
            PlacementStatus.ValidConcrete => Palette.Success,
            PlacementStatus.ValidBareRock => Palette.Warning,
            _ => Palette.Danger
        };

        var pos = WorldToScreen(tx, ty);
        var rect = new Rect2(pos, new GodotVec2(def.Width * pxPerTile, def.Height * pxPerTile));
        DrawTextureRect(Atlas.GetBuildingTexture(type, Session.PlayerFaction.House, Palette), rect, false, new Color(1f, 1f, 1f, 0.65f));
        DrawRect(rect, fill);
        DrawRect(rect, border, false, 3.0f);
        DrawString(ThemeDB.FallbackFont, pos + new GodotVec2(4, -8), eval.Reason, HorizontalAlignment.Left, -1, 14, border);
    }

    private void DrawHpBar(GodotVec2 topLeft, float width, float ratio)
    {
        ratio = Math.Clamp(ratio, 0f, 1f);
        DrawRect(new Rect2(topLeft, new GodotVec2(width, 5.0f)), new Color(0, 0, 0, 0.80f));
        Color col = ratio > 0.55f ? Palette.Success : (ratio > 0.28f ? Palette.Warning : Palette.Danger);
        DrawRect(new Rect2(topLeft + new GodotVec2(1, 1), new GodotVec2(Math.Max(1f, (width - 2f) * ratio), 3.0f)), col);
    }

    private void DrawRallyPoint(SimVec2 fromWorld, SimVec2 toWorld, float pxPerTile)
    {
        var a = WorldToScreen(fromWorld.X, fromWorld.Y);
        var b = WorldToScreen(toWorld.X, toWorld.Y);
        var delta = b - a;
        float dist = delta.Length();
        if (dist > 4f)
        {
            var dir = delta / dist;
            const float dashLen = 10f;
            const float gapLen = 7f;
            float offset = ReducedMotion ? 0f : (float)((_animTime * 28.0) % (dashLen + gapLen));
            var outlineCol = new Color(0f, 0f, 0f, 0.7f);
            for (float d = offset; d < dist; d += dashLen + gapLen)
            {
                float dEnd = Math.Min(dist, d + dashLen);
                var p0 = a + dir * d;
                var p1 = a + dir * dEnd;
                DrawLine(p0, p1, outlineCol, 4.2f);
                DrawLine(p0, p1, Palette.Accent, 2.4f);
            }
        }

        // Pennant flag marker
        float scale = Math.Clamp(pxPerTile / 40f, 0.75f, 1.35f);
        float poleH = 26f * scale;
        DrawCircle(b, 5.5f * scale, new Color(0f, 0f, 0f, 0.55f));
        DrawArc(b, 6.5f * scale, 0, Mathf.Tau, 18, Palette.Accent, 2.0f);
        var poleTop = b + new GodotVec2(0, -poleH);
        DrawLine(b, poleTop, Colors.Black, 4.0f);
        DrawLine(b, poleTop, Colors.White, 2.2f);
        var wave = ReducedMotion ? 0f : MathF.Sin((float)_animTime * 6.0f) * 2.0f * scale;
        var pennant = new[]
        {
            poleTop,
            poleTop + new GodotVec2(17f * scale, 5.5f * scale + wave),
            poleTop + new GodotVec2(0, 12f * scale)
        };
        DrawColoredPolygon(pennant, Palette.Accent);
        DrawPolyline(new[] { pennant[0], pennant[1], pennant[2], pennant[0] }, Colors.Black, 1.3f);
    }
}
