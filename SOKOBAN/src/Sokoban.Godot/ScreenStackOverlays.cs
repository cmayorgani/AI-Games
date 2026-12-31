using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Sokoban.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;
    public void ApplyPalette(SokobanPalette palette) => _palette = palette;

    public void Pop()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        var top = _stack.Pop();
        if (ReferenceEquals(top, _instructionsOverlay))
        {
            _instructionsOverlay = null;
        }
        top.QueueFree();

        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), true);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, true);
            MouseFilter = MouseFilterEnum.Ignore;
        }
    }

    public void ClearAll()
    {
        _instructionsOverlay = null;
        while (_stack.Count > 0)
        {
            _stack.Pop().QueueFree();
        }
        if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, true);
        }
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowMainMenu(
        SokobanSession session,
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<int> onStartLevel,
        Action onOpenLevelSelect,
        Action onOpenEditor,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        int completedCount = session.Levels.Count(l => session.GetProgress(l.Id).Completed);
        int nextLevelIdx = 0;
        for (int i = 0; i < session.Levels.Count; i++)
        {
            if (!session.GetProgress(session.Levels[i].Id).Completed)
            {
                nextLevelIdx = i;
                break;
            }
        }

        var (backdrop, card) = CreateModal(
            "SOKOBAN — MAESTRO DEL ALMACÉN",
            $"AI-Games Series v1.0.0  ·  {session.Levels.Count} Niveles en 4 Capítulos  ·  {completedCount}/{session.Levels.Count} completados  ·  {session.TotalStarsEarned()}/{session.Levels.Count * 3} ★");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var nextLvl = session.Levels[nextLevelIdx];
        var playBtn = new Button
        {
            Text = completedCount > 0
                ? $"CONTINUAR — NIVEL {nextLvl.Number:000}: {nextLvl.Name}"
                : $"INICIAR — NIVEL 001: {session.Levels[0].Name}",
            CustomMinimumSize = new GodotVec2(0, 44)
        };
        playBtn.Pressed += () => { ClearAll(); onStartLevel(nextLevelIdx); };
        card.AddChild(playBtn);

        var levelsBtn = new Button { Text = "Selector de 100 Niveles (L)", CustomMinimumSize = new GodotVec2(0, 38) };
        levelsBtn.Pressed += onOpenLevelSelect;
        card.AddChild(levelsBtn);

        var editorBtn = new Button { Text = "Editor de Niveles (.xsb / BFS)", CustomMinimumSize = new GodotVec2(0, 38) };
        editorBtn.Pressed += onOpenEditor;
        card.AddChild(editorBtn);

        var instructionsBtn = new Button { Text = "Instrucciones (F1)" };
        instructionsBtn.Pressed += onShowInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onShowCredits;
        card.AddChild(creditsBtn);

        var footer = new Label
        {
            Text = "AI-Games Series v1.0.0 · Por Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(footer);

        Push(backdrop, playBtn);
    }

    public void ShowLevelEditor(
        string initialXsb,
        Action<LevelDefinition> onTestLevel)
    {
        var (backdrop, card) = CreateModal(
            "EDITOR DE NIVELES (.XSB)",
            "Pinta celdas con la paleta o edita el texto .xsb, valida y verifica solubilidad BFS.",
            maxWidth: 780f);

        string lastSolvedMoves = "";

        var nameRow = new HBoxContainer();
        nameRow.AddThemeConstantOverride("separation", 6);
        nameRow.AddChild(new Label { Text = "Nombre:" });
        var nameInput = new LineEdit { Text = "Nivel personalizado", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        nameRow.AddChild(nameInput);
        card.AddChild(nameRow);

        // Paleta de pinceles
        var paletteRow = new HBoxContainer();
        paletteRow.AddThemeConstantOverride("separation", 6);
        paletteRow.AddChild(new Label { Text = "Paleta:" });
        var brushes = new (char Code, string Label)[]
        {
            ('#', "# Muro"),
            ('@', "@ Jugador"),
            ('$', "$ Caja"),
            ('.', ". Meta"),
            (' ', "Vacío")
        };

        var gridCanvas = new EditorGridCanvas();
        gridCanvas.ApplyPalette(_palette);
        var brushButtons = new List<(char Code, Button Btn)>();

        void SelectBrush(char code)
        {
            gridCanvas.ActiveBrush = code;
            foreach (var (c, btn) in brushButtons)
            {
                bool active = c == code;
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(
                    active ? _palette.Primary.Darkened(0.5f) : _palette.SurfaceElevated,
                    active ? _palette.Primary : _palette.Border,
                    active ? 2 : 1, 4, 6));
            }
        }

        foreach (var (code, label) in brushes)
        {
            char captured = code;
            var btn = new Button { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            btn.Pressed += () => SelectBrush(captured);
            paletteRow.AddChild(btn);
            brushButtons.Add((captured, btn));
        }
        card.AddChild(paletteRow);
        SelectBrush('#');

        // Área dividida: cuadrícula interactiva + texto .xsb
        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 10);
        card.AddChild(split);

        var gridPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        gridPanel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Background, _palette.Border, 1, 4, 4));
        gridPanel.AddChild(gridCanvas);
        split.AddChild(gridPanel);

        var textCol = new VBoxContainer { CustomMinimumSize = new GodotVec2(240, 220), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        textCol.AddThemeConstantOverride("separation", 4);
        split.AddChild(textCol);

        textCol.AddChild(new Label { Text = "Texto .xsb (# @ $ . + *):" });
        var xsbEdit = new TextEdit
        {
            Text = initialXsb,
            CustomMinimumSize = new GodotVec2(220, 190),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.None
        };
        textCol.AddChild(xsbEdit);

        var syncBtn = new Button { Text = "Cargar texto → Cuadrícula" };
        syncBtn.Pressed += () => gridCanvas.LoadFromText(xsbEdit.Text);
        textCol.AddChild(syncBtn);

        gridCanvas.LoadFromText(initialXsb);
        gridCanvas.GridChanged += () =>
        {
            xsbEdit.Text = gridCanvas.ExportText();
            lastSolvedMoves = "";
        };

        var statusLabel = new Label
        {
            Text = "Pulsa «Validar» o «Verificar BFS» para comprobar el nivel.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        statusLabel.AddThemeFontSizeOverride("font_size", 12);
        statusLabel.Modulate = _palette.TextMuted;
        card.AddChild(statusLabel);

        bool TryParseAndValidate(out SokobanBoard? board, out string msg)
        {
            board = null;
            try
            {
                board = LevelEditorService.ParseXsb(xsbEdit.Text);
                gridCanvas.LoadFromText(xsbEdit.Text);
                var val = LevelEditorService.ValidateLevel(board);
                if (!val.IsValid)
                {
                    msg = $"✗ Inválido: {val.Summary}";
                    statusLabel.Modulate = _palette.Critical;
                    return false;
                }
                msg = $"✓ {val.Summary}  ({board.Boxes.Count} caja(s), {board.Goals.Count} meta(s), {board.Width}×{board.Height})";
                statusLabel.Modulate = _palette.Accent;
                return true;
            }
            catch (FormatException ex)
            {
                msg = $"✗ Error de formato .xsb: {ex.Message}";
                statusLabel.Modulate = _palette.Critical;
                return false;
            }
        }

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 6);
        card.AddChild(actionRow);

        var validateBtn = new Button { Text = "Validar", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        validateBtn.Pressed += () =>
        {
            TryParseAndValidate(out _, out string msg);
            statusLabel.Text = msg;
        };
        actionRow.AddChild(validateBtn);

        var solveBtn = new Button { Text = "Verificar BFS", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        solveBtn.Pressed += () =>
        {
            if (!TryParseAndValidate(out var board, out string msg) || board == null)
            {
                statusLabel.Text = msg;
                return;
            }

            var solve = LevelEditorService.TrySolveBfs(board, 25000);
            if (solve.Solvable)
            {
                lastSolvedMoves = solve.Moves;
                string preview = solve.Moves.Length > 60 ? solve.Moves[..60] + "…" : solve.Moves;
                statusLabel.Text = $"✓ {solve.Message}\nSolución: {preview}";
                statusLabel.Modulate = _palette.Accent;
            }
            else
            {
                lastSolvedMoves = "";
                statusLabel.Text = $"✗ {solve.Message}";
                statusLabel.Modulate = solve.LimitReached ? _palette.Warning : _palette.Critical;
            }
        };
        actionRow.AddChild(solveBtn);

        var testBtn = new Button { Text = "Probar nivel", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        testBtn.Pressed += () =>
        {
            if (!TryParseAndValidate(out var board, out string msg) || board == null)
            {
                statusLabel.Text = msg;
                return;
            }
            var custom = LevelEditorService.CreateCustomLevel(board, nameInput.Text, lastSolvedMoves);
            ClearAll();
            onTestLevel(custom);
        };
        actionRow.AddChild(testBtn);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, testBtn);
    }

    public void ShowLevelSelect(SokobanSession session, Action<int> onPickLevel)
    {
        int completedCount = session.Levels.Count(l => session.GetProgress(l.Id).Completed);
        var (backdrop, card) = CreateModal(
            "SELECTOR DE 100 NIVELES",
            $"Progreso global: {completedCount}/{session.Levels.Count} niveles  ·  {session.TotalStarsEarned()}/{session.Levels.Count * 3} ★",
            maxWidth: 760f);

        var chapters = new[]
        {
            (Id: ChapterId.AlmacenBasico, Label: "Cap. 1 (1–25)"),
            (Id: ChapterId.PasillosEsquinas, Label: "Cap. 2 (26–50)"),
            (Id: ChapterId.LogisticaAvanzada, Label: "Cap. 3 (51–75)"),
            (Id: ChapterId.MaestroAlmacen, Label: "Cap. 4 (76–100)")
        };

        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 6);
        card.AddChild(tabRow);

        var chapterDesc = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        chapterDesc.AddThemeFontSizeOverride("font_size", 12);
        chapterDesc.Modulate = _palette.TextMuted;
        card.AddChild(chapterDesc);

        var grid = new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        card.AddChild(grid);

        var tabButtons = new List<(ChapterId Id, Button Btn)>();

        void ShowChapter(ChapterId chapter)
        {
            foreach (var child in grid.GetChildren())
            {
                child.QueueFree();
            }

            foreach (var (cid, tbtn) in tabButtons)
            {
                bool active = cid == chapter;
                tbtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(
                    active ? _palette.Primary.Darkened(0.55f) : _palette.SurfaceElevated,
                    active ? _palette.Primary : _palette.Border,
                    active ? 2 : 1, 4, 6));
            }

            int chDone = session.Levels.Count(l => l.Chapter == chapter && session.GetProgress(l.Id).Completed);
            int chStars = session.Levels.Where(l => l.Chapter == chapter).Sum(l => session.GetProgress(l.Id).BestStars);
            chapterDesc.Text = $"{session.Levels.First(l => l.Chapter == chapter).ChapterLabel}  ·  {chDone}/25 completados  ·  {chStars}/75 ★";

            for (int i = 0; i < session.Levels.Count; i++)
            {
                var lvl = session.Levels[i];
                if (lvl.Chapter != chapter)
                {
                    continue;
                }

                int idx = i;
                var p = session.GetProgress(lvl.Id);
                string stars = p.BestStars > 0 ? new string('★', p.BestStars) + new string('☆', 3 - p.BestStars) : "☆☆☆";
                string rec = p.Completed ? $"\n{p.BestMoves}p/{p.BestPushes}e" : $"\nPar {lvl.ParMoves}/{lvl.ParPushes}";

                var btn = new Button
                {
                    Text = $"#{lvl.Number:000}\n{stars}{rec}",
                    CustomMinimumSize = new GodotVec2(0, 68),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    TooltipText = $"{lvl.Name} (Dif. {lvl.Difficulty}/5)"
                };
                btn.AddThemeFontSizeOverride("font_size", 11);
                var border = i == session.CurrentLevelIndex ? _palette.Primary : (p.Completed ? _palette.Accent : _palette.Border);
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.SurfaceElevated, border, p.Completed ? 2 : 1, 5, 4));
                btn.Pressed += () => { ClearAll(); onPickLevel(idx); };
                grid.AddChild(btn);
            }
        }

        foreach (var ch in chapters)
        {
            var cid = ch.Id;
            var tbtn = new Button { Text = ch.Label, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            tbtn.Pressed += () => ShowChapter(cid);
            tabRow.AddChild(tbtn);
            tabButtons.Add((cid, tbtn));
        }

        ShowChapter(session.CurrentLevel.Chapter);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowPauseSettings(
        SokobanPaletteId currentPalette,
        float currentUiScale,
        bool deadlockWarnings,
        bool showGridLines,
        bool showStaticHints,
        bool reducedMotion,
        bool muted,
        Action<SokobanPaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onDeadlockWarnings,
        Action<bool> onShowGridLines,
        Action<bool> onShowStaticHints,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Personaliza la experiencia sin perder el progreso.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.WarehouseIndustrial.Name);
        paletteBox.AddItem(GameTheme.LogisticsP31.Name);
        paletteBox.AddItem(GameTheme.HighContrast.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((SokobanPaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(paletteBox);

        var deadCheck = new CheckBox { Text = "Avisar cajas bloqueadas (Deadlock)", ButtonPressed = deadlockWarnings };
        deadCheck.Toggled += pressed => onDeadlockWarnings(pressed);
        card.AddChild(deadCheck);

        var gridCheck = new CheckBox { Text = "Mostrar cuadrícula del suelo", ButtonPressed = showGridLines };
        gridCheck.Toggled += pressed => onShowGridLines(pressed);
        card.AddChild(gridCheck);

        var staticHintCheck = new CheckBox { Text = "Marcar casillas muertas estáticas (✕ tenue)", ButtonPressed = showStaticHints };
        staticHintCheck.Toggled += pressed => onShowStaticHints(pressed);
        card.AddChild(staticHintCheck);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (sin interpolación ni pulsos)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio procedural", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        var resumeBtn = new Button { Text = "Reanudar (Esc)" };
        resumeBtn.Pressed += Pop;
        resumeBtn.Pressed += onResume;
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar nivel (R)" };
        restartBtn.Pressed += () => { Pop(); onRestart(); };
        card.AddChild(restartBtn);

        var instructionsBtn = new Button { Text = "Instrucciones del Juego (F1)" };
        instructionsBtn.Pressed += onInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onCredits;
        card.AddChild(creditsBtn);

        var menuBtn = new Button { Text = "Menú principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            return;
        }

        var (backdrop, card) = CreateModal("INSTRUCCIONES DEL JUEGO", "Guía completa de operación — Sokoban v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. OBJETIVO\n" +
                "Empuja todas las cajas hasta colocarlas sobre las casillas meta (rombo esmeralda/cian). Cuando una caja queda en su meta cambia de forma y muestra un icono ✓.\n" +
                "• Solo puedes EMPUJAR una caja a la vez (nunca jalar ni empujar dos juntas).\n" +
                "• Incluye 100 niveles verificados organizados en 4 capítulos de 25 niveles:\n" +
                "  Cap. 1 · Almacén Básico (1–25)\n" +
                "  Cap. 2 · Pasillos y Esquinas (26–50)\n" +
                "  Cap. 3 · Logística Avanzada (51–75)\n" +
                "  Cap. 4 · Maestro del Almacén (76–100)\n\n" +
                "2. CONTROLES DE TECLADO Y RATÓN\n" +
                "• Flechas o WASD: mover al operario y empujar cajas.\n" +
                "• Click-to-Move: haz clic en cualquier casilla libre para caminar automáticamente por la ruta más corta (BFS), o haz clic en una caja adyacente para empujarla.\n" +
                "• Rueda del ratón en el tablero: acercar o alejar únicamente el tablero (0.5x–2.5x). Doble clic para restablecer.\n\n" +
                "3. DESHACER, REHACER Y REINICIAR\n" +
                "• Z / Ctrl+Z / Backspace: deshacer ilimitado (¡incluso un reinicio accidental!).\n" +
                "• Y / Ctrl+Y: rehacer.\n" +
                "• R: reiniciar el nivel actual.\n" +
                "• H: mostrar una flecha de pista cuando estás sobre la ruta verificada.\n\n" +
                "4. DETECCIÓN DE BLOQUEOS (DEADLOCK)\n" +
                "• Si una caja queda atrapada en una esquina/pared sin meta o formando un bloqueo mutuo contra muros, se resalta con borde rojo e icono ✕.\n" +
                "• Pulsa «Deshacer bloqueo» en el panel derecho para retroceder al último estado seguro.\n" +
                "• En Ajustes puedes activar opcionalmente marcas tenues en las casillas muertas estáticas.\n\n" +
                "5. SISTEMA DE ESTRELLAS (1★ A 3★)\n" +
                "• ★ (1 estrella): completar el nivel.\n" +
                "• ★★ (2 estrellas): completar en Par de Pasos o menos.\n" +
                "• ★★★ (3 estrellas): completar en Par de Empujes o menos (máximo 300 ★ en total).\n\n" +
                "6. EDITOR DE NIVELES (.XSB) Y REPLAY\n" +
                "• Abre «Editor de Niveles» desde el menú principal para pintar celdas (#, @, $, ., vacío) o editar/pegar mapas en formato .xsb.\n" +
                "• Incluye validador (1 jugador, misma cantidad de cajas y metas, ≥1 caja), verificador de solubilidad BFS (hasta 25,000 nodos) y botón «Probar nivel».\n" +
                "• Al completar cualquier nivel se guarda tu última solución para reproducirla paso a paso con el botón «Replay» del resumen o del panel derecho.\n\n" +
                "7. ACCESIBILIDAD Y ATAJOS\n" +
                "• Zoom global (baja visión): A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%).\n" +
                "• 3 paletas visuales (incluyendo Alto Contraste), Movimiento Reducido y audio procedural silenciable.\n" +
                "• L: abrir el selector de los 100 niveles. F1: abrir/cerrar estas instrucciones. Esc: cerrar ventana o abrir Ajustes."
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · Sokoban v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n\n" +
                "Motor y tecnología:\n" +
                "• Godot Engine 4.5 (.NET) — Godot.NET.Sdk/4.5.0\n" +
                "• C# / .NET 8 (Sokoban.Simulation + Sokoban.GodotUi)\n" +
                "• xUnit (verificación automática de los 100 niveles)\n" +
                "• Audio procedural vía AudioStreamGenerator\n" +
                "• Desarrollado con Google Antigravity / Google Gemini"
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowLevelVictory(
        LevelSummary summary,
        bool hasNextLevel,
        Action onNextLevel,
        Action onRetry,
        Action onLevelSelect,
        Action? onReplay = null)
    {
        string stars = new string('★', summary.Stars) + new string('☆', 3 - summary.Stars);
        string title = summary.LevelNumber > 0
            ? $"¡NIVEL {summary.LevelNumber:000} COMPLETADO!"
            : "¡NIVEL PERSONALIZADO COMPLETADO!";
        var (backdrop, card) = CreateModal(
            title,
            $"{summary.LevelName}   ·   {stars}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        string rec = summary.IsNewRecord ? "\n★ ¡Nuevo récord personal guardado!" : "";
        var info = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            HorizontalAlignment = HorizontalAlignment.Center,
            Text =
                $"Pasos: {summary.Moves}  (Par ★★: {summary.ParMoves})\n" +
                $"Empujes: {summary.Pushes}  (Par ★★★: {summary.ParPushes})\n" +
                $"Tiempo: {mins:00}:{secs:00}{rec}"
        };
        card.AddChild(info);

        Button defaultBtn;
        if (hasNextLevel)
        {
            var nextBtn = new Button { Text = "Siguiente Nivel (Enter)", CustomMinimumSize = new GodotVec2(0, 42) };
            nextBtn.Pressed += () => { ClearAll(); onNextLevel(); };
            card.AddChild(nextBtn);
            defaultBtn = nextBtn;
        }
        else
        {
            var doneBtn = new Button { Text = "¡Completaste los 100 niveles! Ver selector", CustomMinimumSize = new GodotVec2(0, 42) };
            doneBtn.Pressed += () => { ClearAll(); onLevelSelect(); };
            card.AddChild(doneBtn);
            defaultBtn = doneBtn;
        }

        if (onReplay != null)
        {
            var replayBtn = new Button { Text = "Replay de la solución" };
            replayBtn.Pressed += () => { ClearAll(); onReplay(); };
            card.AddChild(replayBtn);
        }

        var retryBtn = new Button { Text = "Repetir nivel" };
        retryBtn.Pressed += () => { ClearAll(); onRetry(); };
        card.AddChild(retryBtn);

        var levelsBtn = new Button { Text = "Selector de 100 Niveles" };
        levelsBtn.Pressed += () => { ClearAll(); onLevelSelect(); };
        card.AddChild(levelsBtn);

        Push(backdrop, defaultBtn);
    }

    private Control CreateZoomRow(float initialScale, Action<float> onUiScaleChanged)
    {
        float scale = Mathf.Clamp(MathF.Round(initialScale * 4f) / 4f, 1.0f, 2.0f);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);

        row.AddChild(new Label { Text = "Zoom pantalla:", SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var valueBtn = new Button { Text = $"{(int)MathF.Round(scale * 100f)}%" };
        var minusBtn = new Button { Text = "A-" };
        var plusBtn = new Button { Text = "A+" };

        void Update(float next)
        {
            scale = Mathf.Clamp(MathF.Round(next * 4f) / 4f, 1.0f, 2.0f);
            valueBtn.Text = $"{(int)MathF.Round(scale * 100f)}%";
            onUiScaleChanged(scale);
        }

        minusBtn.Pressed += () => Update(scale - 0.25f);
        valueBtn.Pressed += () => Update(scale >= 2.0f ? 1.0f : scale + 0.25f);
        plusBtn.Pressed += () => Update(scale + 0.25f);

        row.AddChild(minusBtn);
        row.AddChild(valueBtn);
        row.AddChild(plusBtn);
        return row;
    }

    private (Control Backdrop, VBoxContainer Card) CreateModal(string title, string subtitle, float maxWidth = 560f)
    {
        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.72f) };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        backdrop.AddChild(margin);

        var center = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        margin.AddChild(center);

        float vpW = Math.Max(320f, GetViewportRect().Size.X - 64f);
        float vpH = Math.Max(260f, GetViewportRect().Size.Y - 64f);
        float panelW = Math.Min(maxWidth, vpW);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Math.Min(300f, panelW), 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Primary, 2, 6, 14));
        center.AddChild(panel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(560f, vpH - 28f)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);

        var card = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(card);

        var h = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Word };
        h.AddThemeFontSizeOverride("font_size", 18);
        card.AddChild(h);

        var sub = new Label { Text = subtitle, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Word };
        sub.AddThemeFontSizeOverride("font_size", 12);
        sub.Modulate = _palette.TextMuted;
        card.AddChild(sub);

        card.AddChild(new HSeparator());
        return (backdrop, card);
    }

    private void Push(Control overlay, Control defaultFocus)
    {
        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), false);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, false);
        }

        _stack.Push(overlay);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(overlay);
        defaultFocus.GrabFocus();
    }

    private static void SetSubtreeInteractive(Control node, bool interactive)
    {
        node.FocusBehaviorRecursive = interactive ? FocusBehaviorRecursiveEnum.Inherited : FocusBehaviorRecursiveEnum.Disabled;
        node.MouseBehaviorRecursive = interactive ? MouseBehaviorRecursiveEnum.Inherited : MouseBehaviorRecursiveEnum.Disabled;
    }
}
