namespace F1.Simulation;

public static class CircuitCatalog
{
    public static IReadOnlyList<CircuitDefinition> All { get; } = BuildAll();

    public static CircuitDefinition GetById(string id)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return All[i];
            }
        }
        return All[0];
    }

    public static IReadOnlyList<string> Regions { get; } = All
        .Select(c => c.Region)
        .Distinct()
        .OrderBy(r => r, StringComparer.Ordinal)
        .ToArray();

    private static IReadOnlyList<CircuitDefinition> BuildAll() => new[]
    {
        // 1. Melbourne — Albert Park Circuit
        new CircuitDefinition(
            Id: "melbourne",
            Name: "Albert Park Circuit",
            City: "Melbourne",
            Country: "Australia",
            Region: "Oceanía",
            LengthKm: 5.278,
            Turns: 14,
            DrsZones: 4,
            Laps: 58,
            AltitudeM: 10,
            RainProbability: 0.25,
            Difficulty: 2,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.09, 0.96, "Recta Principal"),
                new DrsZone(0.14, 0.24, 0.11, "Recta T2-T3"),
                new DrsZone(0.46, 0.59, 0.42, "Lakeside Drive"),
                new DrsZone(0.71, 0.80, 0.67, "Aproximación T11")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.10, "Jones (T1)", 1),
                new CornerLabel(0.26, "Sports Centre (T3)", 3),
                new CornerLabel(0.41, "Ascari", 8),
                new CornerLabel(0.62, "Chicane Alta Velocidad", 10),
                new CornerLabel(0.88, "Clark (T13)", 13)
            },
            ControlPoints: Pts(
                (-280, 210), (-40, 215), (210, 220), (370, 195), (390, 95),
                (310, 35), (350, -55), (280, -165), (140, -195), (40, -135),
                (-70, -180), (-210, -205), (-355, -145), (-395, -20), (-330, 85),
                (-380, 160))),

        // 2. Shanghai — Shanghai International Circuit
        new CircuitDefinition(
            Id: "shanghai",
            Name: "Shanghai International Circuit",
            City: "Shanghái",
            Country: "China",
            Region: "Asia",
            LengthKm: 5.451,
            Turns: 16,
            DrsZones: 2,
            Laps: 56,
            AltitudeM: 14,
            RainProbability: 0.30,
            Difficulty: 3,
            TrackWidthM: 15.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.11, 0.95, "Recta Principal"),
                new DrsZone(0.64, 0.80, 0.59, "Recta Trasera 1.2 km")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.13, "Caracol T1-T3", 1),
                new CornerLabel(0.35, "Curva 6", 6),
                new CornerLabel(0.50, "Eses T7-T8", 7),
                new CornerLabel(0.83, "Horquilla T14", 14),
                new CornerLabel(0.95, "Última Curva", 16)
            },
            ControlPoints: Pts(
                (-280, 220), (40, 225), (310, 225), (420, 185), (435, 90),
                (350, 40), (260, 85), (205, 30), (275, -55), (210, -140),
                (90, -120), (30, -210), (-110, -245), (-320, -240), (-435, -180),
                (-380, -80), (-260, -20), (-340, 100), (-390, 185))),

        // 3. Suzuka — Suzuka Circuit (figure-8 bridge crossing!)
        new CircuitDefinition(
            Id: "suzuka",
            Name: "Suzuka Circuit",
            City: "Suzuka",
            Country: "Japón",
            Region: "Asia",
            LengthKm: 5.807,
            Turns: 18,
            DrsZones: 1,
            Laps: 53,
            AltitudeM: 45,
            RainProbability: 0.35,
            Difficulty: 5,
            TrackWidthM: 13.5,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.12, 0.94, "Recta Principal")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Primera Curva", 1),
                new CornerLabel(0.24, "Eses", 4),
                new CornerLabel(0.36, "Dunlop / Degner", 8),
                new CornerLabel(0.49, "Horquilla", 11),
                new CornerLabel(0.62, "Spoon", 13),
                new CornerLabel(0.78, "130R", 15),
                new CornerLabel(0.89, "Casio Triangle", 16)
            },
            ControlPoints: Pts(
                (-160, 210), (140, 210), (360, 185), (430, 95), (360, 20),
                (290, -15), (225, -75), (150, -35), (85, -100), (15, -165),
                (-70, -110), (-15, 25), (35, 115), (-55, 180), (-185, 125),
                (-310, 45), (-435, -35), (-445, -155), (-320, -215), (-190, -135),
                (-230, 15), (-275, 145)),
            AllowsBridgeCrossing: true),

        // 4. Bahrain — Bahrain International Circuit
        new CircuitDefinition(
            Id: "bahrain",
            Name: "Bahrain International Circuit",
            City: "Sakhir",
            Country: "Baréin",
            Region: "Medio Oriente",
            LengthKm: 5.412,
            Turns: 15,
            DrsZones: 3,
            Laps: 57,
            AltitudeM: 7,
            RainProbability: 0.05,
            Difficulty: 2,
            TrackWidthM: 15.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.13, 0.95, "Recta Principal"),
                new DrsZone(0.20, 0.30, 0.17, "Recta T3-T4"),
                new DrsZone(0.68, 0.79, 0.64, "Recta Trasera")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Curva 1 (Sakhir)", 1),
                new CornerLabel(0.32, "Curva 4", 4),
                new CornerLabel(0.49, "Horquilla T10", 10),
                new CornerLabel(0.66, "Curva 13", 13),
                new CornerLabel(0.84, "Curva 14", 14)
            },
            ControlPoints: Pts(
                (-300, 215), (40, 220), (350, 215), (420, 150), (310, 95),
                (380, 10), (340, -135), (210, -210), (75, -135), (-35, -90),
                (-115, -185), (-260, -185), (-350, -90), (-260, 0), (-360, 85),
                (-390, 175))),

        // 5. Jeddah — Jeddah Corniche Circuit
        new CircuitDefinition(
            Id: "jeddah",
            Name: "Jeddah Corniche Circuit",
            City: "Yeda",
            Country: "Arabia Saudita",
            Region: "Medio Oriente",
            LengthKm: 6.174,
            Turns: 27,
            DrsZones: 3,
            Laps: 50,
            AltitudeM: 12,
            RainProbability: 0.03,
            Difficulty: 5,
            TrackWidthM: 12.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.11, 0.95, "Recta Principal"),
                new DrsZone(0.57, 0.67, 0.53, "Zona Rápida T20"),
                new DrsZone(0.79, 0.90, 0.74, "Recta del Mar Rojo")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.13, "Chicane T1-T2", 1),
                new CornerLabel(0.32, "Peralte T13", 13),
                new CornerLabel(0.54, "Eses Corniche", 22),
                new CornerLabel(0.92, "Horquilla T27", 27)
            },
            ControlPoints: Pts(
                (-180, 290), (-40, 275), (90, 255), (210, 230), (310, 185),
                (365, 115), (335, 45), (395, -25), (345, -105), (410, -180),
                (355, -265), (235, -290), (140, -230), (70, -145), (15, -60),
                (-35, 10), (-110, -55), (-185, -125), (-265, -75), (-240, 20),
                (-310, 105), (-295, 195), (-320, 270))),

        // 6. Miami — Miami International Autodrome
        new CircuitDefinition(
            Id: "miami",
            Name: "Miami International Autodrome",
            City: "Miami Gardens",
            Country: "EE. UU.",
            Region: "América",
            LengthKm: 5.412,
            Turns: 19,
            DrsZones: 3,
            Laps: 57,
            AltitudeM: 2,
            RainProbability: 0.35,
            Difficulty: 3,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.10, 0.95, "Recta Principal"),
                new DrsZone(0.28, 0.42, 0.24, "Recta del Estadio"),
                new DrsZone(0.69, 0.85, 0.64, "Recta Trasera 1.28 km")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.11, "Curva 1", 1),
                new CornerLabel(0.22, "Marina T6-T8", 6),
                new CornerLabel(0.56, "Chicane T14-T15", 14),
                new CornerLabel(0.88, "Horquilla T17", 17)
            },
            ControlPoints: Pts(
                (-280, 210), (20, 210), (310, 205), (410, 145), (360, 75),
                (260, 45), (330, -30), (240, -110), (110, -145), (-20, -165),
                (-160, -195), (-305, -205), (-405, -145), (-380, -60), (-295, -20),
                (-330, 55), (-395, 115), (-370, 190))),

        // 7. Imola — Autodromo Enzo e Dino Ferrari
        new CircuitDefinition(
            Id: "imola",
            Name: "Autodromo Enzo e Dino Ferrari",
            City: "Imola",
            Country: "Italia",
            Region: "Europa",
            LengthKm: 4.909,
            Turns: 19,
            DrsZones: 1,
            Laps: 63,
            AltitudeM: 47,
            RainProbability: 0.35,
            Difficulty: 4,
            TrackWidthM: 12.5,
            PitEntryT: 0.94,
            PitExitT: 0.06,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.14, 0.93, "Recta Principal")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.16, "Tamburello", 2),
                new CornerLabel(0.30, "Villeneuve", 5),
                new CornerLabel(0.42, "Tosa", 7),
                new CornerLabel(0.56, "Piratella", 9),
                new CornerLabel(0.66, "Acque Minerali", 12),
                new CornerLabel(0.79, "Variante Alta", 14),
                new CornerLabel(0.90, "Rivazza", 17)
            },
            ControlPoints: Pts(
                (-280, 185), (40, 190), (310, 155), (410, 90), (355, 15),
                (275, -25), (320, -105), (225, -180), (105, -145), (20, -210),
                (-110, -200), (-185, -110), (-290, -165), (-400, -115), (-420, -5),
                (-355, 95), (-375, 165)),
            Clockwise: false),

        // 8. Monaco — Circuit de Monaco
        new CircuitDefinition(
            Id: "monaco",
            Name: "Circuit de Monaco",
            City: "Montecarlo",
            Country: "Mónaco",
            Region: "Europa",
            LengthKm: 3.337,
            Turns: 19,
            DrsZones: 1,
            Laps: 78,
            AltitudeM: 42,
            RainProbability: 0.20,
            Difficulty: 5,
            TrackWidthM: 10.5,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.11, 0.95, "Recta de Salida")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.12, "Sainte Dévote", 1),
                new CornerLabel(0.27, "Casino", 4),
                new CornerLabel(0.39, "Loews (Horquilla)", 6),
                new CornerLabel(0.55, "Túnel", 9),
                new CornerLabel(0.66, "Nouvelle Chicane", 10),
                new CornerLabel(0.76, "Tabac / Piscina", 12),
                new CornerLabel(0.90, "La Rascasse", 18)
            },
            ControlPoints: Pts(
                (-230, 175), (-20, 185), (175, 175), (285, 145), (305, 55),
                (235, 10), (315, -55), (345, -135), (265, -185), (180, -140),
                (125, -205), (15, -195), (-95, -170), (-185, -110), (-125, -25),
                (-210, 45), (-305, 25), (-330, 105), (-295, 165))),

        // 9. Barcelona — Circuit de Barcelona-Catalunya
        new CircuitDefinition(
            Id: "barcelona",
            Name: "Circuit de Barcelona-Catalunya",
            City: "Barcelona",
            Country: "España",
            Region: "Europa",
            LengthKm: 4.657,
            Turns: 14,
            DrsZones: 2,
            Laps: 66,
            AltitudeM: 109,
            RainProbability: 0.15,
            Difficulty: 3,
            TrackWidthM: 13.5,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.13, 0.95, "Recta Principal"),
                new DrsZone(0.58, 0.70, 0.54, "Recta T9-T10")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Elf (T1-T2)", 1),
                new CornerLabel(0.27, "Renault (T3)", 3),
                new CornerLabel(0.47, "Campsa (T9)", 9),
                new CornerLabel(0.72, "La Caixa (T10)", 10),
                new CornerLabel(0.92, "Última Curva", 14)
            },
            ControlPoints: Pts(
                (-285, 200), (30, 205), (320, 205), (410, 155), (370, 65),
                (290, 5), (350, -90), (255, -185), (120, -195), (10, -120),
                (-120, -165), (-270, -195), (-385, -130), (-360, -25), (-260, 25),
                (-350, 105), (-380, 175))),

        // 10. Montreal — Circuit Gilles Villeneuve
        new CircuitDefinition(
            Id: "montreal",
            Name: "Circuit Gilles Villeneuve",
            City: "Montreal",
            Country: "Canadá",
            Region: "América",
            LengthKm: 4.361,
            Turns: 14,
            DrsZones: 2,
            Laps: 70,
            AltitudeM: 13,
            RainProbability: 0.35,
            Difficulty: 3,
            TrackWidthM: 13.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.11, 0.95, "Recta Principal"),
                new DrsZone(0.68, 0.87, 0.62, "Recta del Casino")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.13, "Senna (T1-T2)", 1),
                new CornerLabel(0.42, "Chicane T8-T9", 8),
                new CornerLabel(0.63, "Horquilla (T10)", 10),
                new CornerLabel(0.91, "Muro de los Campeones", 14)
            },
            ControlPoints: Pts(
                (-330, 145), (-90, 145), (190, 140), (370, 120), (430, 45),
                (370, -45), (240, -110), (70, -135), (-110, -145), (-285, -155),
                (-420, -110), (-430, -25), (-310, 15), (-145, 35), (-290, 85),
                (-390, 115))),

        // 11. Spielberg — Red Bull Ring
        new CircuitDefinition(
            Id: "spielberg",
            Name: "Red Bull Ring",
            City: "Spielberg",
            Country: "Austria",
            Region: "Europa",
            LengthKm: 4.309,
            Turns: 10,
            DrsZones: 3,
            Laps: 71,
            AltitudeM: 677,
            RainProbability: 0.40,
            Difficulty: 1,
            TrackWidthM: 14.5,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.13, 0.94, "Recta Principal"),
                new DrsZone(0.17, 0.32, 0.14, "Recta a T3"),
                new DrsZone(0.36, 0.50, 0.33, "Recta a T4")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Castrol Edge (T1)", 1),
                new CornerLabel(0.33, "Remus (T3)", 3),
                new CornerLabel(0.52, "Schlossgold (T4)", 4),
                new CornerLabel(0.76, "Rindt (T9)", 9),
                new CornerLabel(0.90, "Red Bull Mobile (T10)", 10)
            },
            ControlPoints: Pts(
                (-260, 195), (60, 195), (340, 180), (415, 115), (365, -20),
                (290, -175), (150, -210), (-15, -145), (-135, -75), (-255, -130),
                (-380, -85), (-400, 40), (-340, 150))),

        // 12. Silverstone — Silverstone Circuit
        new CircuitDefinition(
            Id: "silverstone",
            Name: "Silverstone Circuit",
            City: "Silverstone",
            Country: "Reino Unido",
            Region: "Europa",
            LengthKm: 5.891,
            Turns: 18,
            DrsZones: 2,
            Laps: 52,
            AltitudeM: 153,
            RainProbability: 0.45,
            Difficulty: 3,
            TrackWidthM: 15.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.24, 0.34, 0.20, "Wellington Straight"),
                new DrsZone(0.66, 0.78, 0.61, "Hangar Straight")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.08, "Abbey (T1)", 1),
                new CornerLabel(0.18, "Village / Loop", 3),
                new CornerLabel(0.36, "Brooklands / Luffield", 6),
                new CornerLabel(0.46, "Copse (T9)", 9),
                new CornerLabel(0.57, "Maggotts / Becketts", 11),
                new CornerLabel(0.80, "Stowe (T15)", 15),
                new CornerLabel(0.92, "Club (T18)", 18)
            },
            ControlPoints: Pts(
                (-250, 215), (30, 215), (275, 195), (365, 125), (320, 45),
                (235, 35), (210, -55), (300, -135), (225, -225), (90, -230),
                (-35, -185), (-135, -230), (-255, -205), (-355, -145), (-405, -45),
                (-390, 75), (-355, 165))),

        // 13. Spa — Circuit de Spa-Francorchamps
        new CircuitDefinition(
            Id: "spa",
            Name: "Circuit de Spa-Francorchamps",
            City: "Spa",
            Country: "Bélgica",
            Region: "Europa",
            LengthKm: 7.004,
            Turns: 19,
            DrsZones: 2,
            Laps: 44,
            AltitudeM: 401,
            RainProbability: 0.55,
            Difficulty: 4,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.14, 0.30, 0.10, "Recta de Kemmel"),
                new DrsZone(0.91, 0.99, 0.87, "Recta Principal")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.05, "La Source (T1)", 1),
                new CornerLabel(0.11, "Eau Rouge / Raidillon", 3),
                new CornerLabel(0.32, "Les Combes", 5),
                new CornerLabel(0.45, "Bruxelles", 8),
                new CornerLabel(0.55, "Pouhon (T10)", 10),
                new CornerLabel(0.75, "Stavelot", 14),
                new CornerLabel(0.83, "Blanchimont", 17),
                new CornerLabel(0.90, "Bus Stop (T18-T19)", 18)
            },
            ControlPoints: Pts(
                (-310, 210), (-110, 225), (90, 210), (265, 160), (410, 80),
                (460, -40), (390, -155), (260, -210), (140, -165), (50, -230),
                (-95, -245), (-220, -185), (-260, -85), (-375, -135), (-460, -45),
                (-435, 75), (-380, 155))),

        // 14. Budapest — Hungaroring
        new CircuitDefinition(
            Id: "budapest",
            Name: "Hungaroring",
            City: "Budapest",
            Country: "Hungría",
            Region: "Europa",
            LengthKm: 4.381,
            Turns: 14,
            DrsZones: 2,
            Laps: 70,
            AltitudeM: 264,
            RainProbability: 0.25,
            Difficulty: 4,
            TrackWidthM: 12.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.13, 0.95, "Recta Principal"),
                new DrsZone(0.16, 0.25, 0.13, "Recta T1-T2")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Curva 1", 1),
                new CornerLabel(0.28, "Curva 2", 2),
                new CornerLabel(0.45, "Chicane T6-T7", 6),
                new CornerLabel(0.68, "Curva 11", 11),
                new CornerLabel(0.89, "Horquilla T13-T14", 13)
            },
            ControlPoints: Pts(
                (-260, 210), (60, 215), (340, 200), (410, 120), (315, 45),
                (235, 100), (145, 50), (205, -35), (150, -130), (35, -170),
                (-90, -120), (-205, -190), (-340, -160), (-395, -55), (-320, 45),
                (-365, 145))),

        // 15. Zandvoort — Circuit Zandvoort
        new CircuitDefinition(
            Id: "zandvoort",
            Name: "Circuit Zandvoort",
            City: "Zandvoort",
            Country: "Países Bajos",
            Region: "Europa",
            LengthKm: 4.259,
            Turns: 14,
            DrsZones: 2,
            Laps: 72,
            AltitudeM: 15,
            RainProbability: 0.45,
            Difficulty: 3,
            TrackWidthM: 12.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.12, 0.90, "Recta Principal"),
                new DrsZone(0.66, 0.78, 0.62, "Recta T10-T11")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.14, "Tarzan (T1)", 1),
                new CornerLabel(0.28, "Hugenholtz (T3)", 3),
                new CornerLabel(0.45, "Scheivlak (T7)", 7),
                new CornerLabel(0.79, "Hans Ernst (T11)", 11),
                new CornerLabel(0.93, "Luyendyk (Peralte)", 14)
            },
            ControlPoints: Pts(
                (-245, 200), (45, 205), (305, 190), (370, 110), (285, 35),
                (345, -55), (275, -155), (140, -195), (25, -135), (-85, -190),
                (-240, -180), (-365, -110), (-380, 15), (-320, 125))),

        // 16. Monza — Autodromo Nazionale Monza
        new CircuitDefinition(
            Id: "monza",
            Name: "Autodromo Nazionale Monza",
            City: "Monza",
            Country: "Italia",
            Region: "Europa",
            LengthKm: 5.793,
            Turns: 11,
            DrsZones: 2,
            Laps: 53,
            AltitudeM: 162,
            RainProbability: 0.20,
            Difficulty: 1,
            TrackWidthM: 15.0,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.14, 0.95, "Recta Principal"),
                new DrsZone(0.55, 0.72, 0.50, "Recta a Ascari")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.16, "Variante del Rettifilo", 1),
                new CornerLabel(0.28, "Curva Grande", 3),
                new CornerLabel(0.39, "Variante della Roggia", 4),
                new CornerLabel(0.50, "Lesmo 1 y 2", 6),
                new CornerLabel(0.74, "Variante Ascari", 8),
                new CornerLabel(0.90, "Parabolica (Alboreto)", 11)
            },
            ControlPoints: Pts(
                (-330, 195), (-40, 195), (280, 195), (420, 175), (445, 95),
                (390, -25), (340, -145), (200, -195), (50, -185), (-140, -185),
                (-335, -180), (-445, -110), (-440, 40), (-405, 160))),

        // 17. Baku — Baku City Circuit
        new CircuitDefinition(
            Id: "baku",
            Name: "Baku City Circuit",
            City: "Bakú",
            Country: "Azerbaiyán",
            Region: "Europa/Asia",
            LengthKm: 6.003,
            Turns: 20,
            DrsZones: 2,
            Laps: 51,
            AltitudeM: -28,
            RainProbability: 0.10,
            Difficulty: 4,
            TrackWidthM: 12.0,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.14, 0.94, "Recta del Bulevar 2.2 km"),
                new DrsZone(0.20, 0.30, 0.17, "Recta T2-T3")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.16, "Curva 1", 1),
                new CornerLabel(0.32, "Curva 3", 3),
                new CornerLabel(0.54, "Sección del Castillo (T8)", 8),
                new CornerLabel(0.75, "Curva 15", 15),
                new CornerLabel(0.86, "Curva 16", 16)
            },
            ControlPoints: Pts(
                (-390, 200), (-80, 200), (240, 200), (430, 190), (435, 95),
                (315, 75), (305, -25), (380, -100), (320, -185), (165, -185),
                (60, -155), (-40, -175), (-145, -135), (-235, -185), (-355, -150),
                (-395, -55), (-310, 40), (-415, 115))),

        // 18. Singapore — Marina Bay Street Circuit
        new CircuitDefinition(
            Id: "singapore",
            Name: "Marina Bay Street Circuit",
            City: "Singapur",
            Country: "Singapur",
            Region: "Asia",
            LengthKm: 4.927,
            Turns: 19,
            DrsZones: 3,
            Laps: 62,
            AltitudeM: 18,
            RainProbability: 0.50,
            Difficulty: 5,
            TrackWidthM: 11.5,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.10, 0.95, "Recta Principal"),
                new DrsZone(0.24, 0.35, 0.20, "Raffles Boulevard"),
                new DrsZone(0.67, 0.78, 0.63, "Esplanade Drive")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.11, "Sheares (T1-T3)", 1),
                new CornerLabel(0.38, "Memorial (T7)", 7),
                new CornerLabel(0.56, "Anderson Bridge (T13)", 13),
                new CornerLabel(0.84, "Singapore Sling", 16)
            },
            ControlPoints: Pts(
                (-280, 195), (20, 200), (295, 190), (390, 130), (355, 45),
                (260, 25), (305, -65), (225, -150), (110, -135), (20, -205),
                (-115, -195), (-185, -120), (-290, -150), (-395, -90), (-375, 15),
                (-295, 65), (-355, 145)),
            Clockwise: false),

        // 19. Austin — Circuit of The Americas
        new CircuitDefinition(
            Id: "austin",
            Name: "Circuit of The Americas",
            City: "Austin",
            Country: "EE. UU.",
            Region: "América",
            LengthKm: 5.513,
            Turns: 20,
            DrsZones: 2,
            Laps: 56,
            AltitudeM: 161,
            RainProbability: 0.20,
            Difficulty: 4,
            TrackWidthM: 14.5,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.11, 0.94, "Recta Principal"),
                new DrsZone(0.52, 0.69, 0.48, "Recta Trasera")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.12, "Big Red (T1)", 1),
                new CornerLabel(0.24, "Las Eses (T3-T6)", 4),
                new CornerLabel(0.49, "Horquilla (T11)", 11),
                new CornerLabel(0.71, "Frenada T12", 12),
                new CornerLabel(0.84, "Triple Derecha (T16-T18)", 17)
            },
            ControlPoints: Pts(
                (-290, 210), (30, 210), (330, 195), (425, 130), (355, 50),
                (260, 80), (205, 5), (275, -75), (225, -165), (90, -210),
                (-100, -210), (-290, -205), (-420, -150), (-395, -55), (-300, -20),
                (-265, 65), (-350, 125), (-375, 190)),
            Clockwise: false),

        // 20. Mexico — Autódromo Hermanos Rodríguez (2240 m!)
        new CircuitDefinition(
            Id: "mexico",
            Name: "Autódromo Hermanos Rodríguez",
            City: "Ciudad de México",
            Country: "México",
            Region: "América",
            LengthKm: 4.304,
            Turns: 17,
            DrsZones: 3,
            Laps: 71,
            AltitudeM: 2240,
            RainProbability: 0.25,
            Difficulty: 3,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.14, 0.95, "Recta Principal 1.2 km"),
                new DrsZone(0.18, 0.29, 0.15, "Recta T3-T4"),
                new DrsZone(0.89, 0.99, 0.85, "Salida Foro Sol")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.15, "Curva 1 (Moisés Solana)", 1),
                new CornerLabel(0.32, "Curva 4", 4),
                new CornerLabel(0.55, "Eses de México", 9),
                new CornerLabel(0.76, "Foro Sol (Estadio)", 13),
                new CornerLabel(0.88, "Nigel Mansell (T17)", 17)
            },
            ControlPoints: Pts(
                (-330, 195), (20, 195), (340, 190), (435, 130), (370, 50),
                (275, -15), (335, -105), (230, -195), (85, -185), (-40, -145),
                (-160, -175), (-285, -145), (-375, -75), (-335, 25), (-410, 100),
                (-400, 175))),

        // 21. Interlagos — Autódromo José Carlos Pace
        new CircuitDefinition(
            Id: "interlagos",
            Name: "Autódromo José Carlos Pace",
            City: "São Paulo",
            Country: "Brasil",
            Region: "América",
            LengthKm: 4.309,
            Turns: 15,
            DrsZones: 2,
            Laps: 71,
            AltitudeM: 786,
            RainProbability: 0.45,
            Difficulty: 3,
            TrackWidthM: 13.5,
            PitEntryT: 0.93,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.12, 0.94, "Subida dos Boxes"),
                new DrsZone(0.18, 0.29, 0.15, "Reta Oposta")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.13, "S de Senna", 1),
                new CornerLabel(0.31, "Descida do Lago", 4),
                new CornerLabel(0.49, "Ferradura", 6),
                new CornerLabel(0.64, "Laranjinha", 8),
                new CornerLabel(0.79, "Junção", 12)
            },
            ControlPoints: Pts(
                (-280, 200), (40, 210), (330, 195), (395, 115), (320, 45),
                (380, -45), (310, -145), (170, -205), (45, -145), (-25, -45),
                (-125, -90), (-210, -175), (-350, -155), (-405, -55), (-355, 65),
                (-380, 155)),
            Clockwise: false),

        // 22. Las Vegas — Las Vegas Strip Circuit
        new CircuitDefinition(
            Id: "lasvegas",
            Name: "Las Vegas Strip Circuit",
            City: "Las Vegas",
            Country: "EE. UU.",
            Region: "América",
            LengthKm: 6.201,
            Turns: 17,
            DrsZones: 2,
            Laps: 50,
            AltitudeM: 620,
            RainProbability: 0.05,
            Difficulty: 3,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.19, 0.30, 0.15, "Koval Straight"),
                new DrsZone(0.56, 0.78, 0.51, "The Strip 1.9 km")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.09, "Horquilla T1", 1),
                new CornerLabel(0.36, "The Sphere (T5-T9)", 7),
                new CornerLabel(0.55, "Entrada al Strip", 12),
                new CornerLabel(0.82, "Frenada T14", 14)
            },
            ControlPoints: Pts(
                (-310, 200), (10, 200), (290, 190), (410, 145), (420, 45),
                (350, -55), (385, -145), (275, -210), (135, -195), (-55, -195),
                (-255, -195), (-420, -145), (-425, -45), (-370, 55), (-405, 145)),
            Clockwise: false),

        // 23. Lusail — Lusail International Circuit
        new CircuitDefinition(
            Id: "lusail",
            Name: "Lusail International Circuit",
            City: "Lusail",
            Country: "Catar",
            Region: "Medio Oriente",
            LengthKm: 5.419,
            Turns: 16,
            DrsZones: 1,
            Laps: 57,
            AltitudeM: 11,
            RainProbability: 0.02,
            Difficulty: 2,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.01, 0.14, 0.95, "Recta Principal")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.15, "Curva 1", 1),
                new CornerLabel(0.34, "Curva 6", 6),
                new CornerLabel(0.56, "Curva 10", 10),
                new CornerLabel(0.74, "Triple Derecha (T12-T14)", 13),
                new CornerLabel(0.90, "Curva 16", 16)
            },
            ControlPoints: Pts(
                (-310, 210), (40, 210), (350, 200), (420, 125), (345, 45),
                (250, 5), (320, -85), (255, -180), (125, -195), (10, -125),
                (-115, -185), (-260, -190), (-385, -120), (-395, -10), (-310, 65),
                (-380, 145))),

        // 24. Abu Dhabi — Yas Marina Circuit
        new CircuitDefinition(
            Id: "abudhabi",
            Name: "Yas Marina Circuit",
            City: "Abu Dabi",
            Country: "EAU",
            Region: "Medio Oriente",
            LengthKm: 5.281,
            Turns: 16,
            DrsZones: 2,
            Laps: 58,
            AltitudeM: 9,
            RainProbability: 0.02,
            Difficulty: 2,
            TrackWidthM: 14.0,
            PitEntryT: 0.94,
            PitExitT: 0.05,
            PitLaneSide: 1.0,
            SectorSplits: new[] { 0.33, 0.66 },
            DrsRanges: new[]
            {
                new DrsZone(0.34, 0.48, 0.30, "Recta Trasera 1.2 km"),
                new DrsZone(0.55, 0.69, 0.51, "Recta de la Marina")
            },
            CornerLabels: new[]
            {
                new CornerLabel(0.11, "Curva 1", 1),
                new CornerLabel(0.31, "Horquilla (T5)", 5),
                new CornerLabel(0.50, "Chicane T6-T7", 6),
                new CornerLabel(0.73, "Curva 9 (Marsas)", 9),
                new CornerLabel(0.86, "Hotel Yas (T12-T15)", 14)
            },
            ControlPoints: Pts(
                (-280, 200), (20, 205), (300, 195), (390, 135), (360, 45),
                (290, -25), (360, -110), (260, -195), (75, -195), (-115, -190),
                (-310, -190), (-415, -120), (-360, -25), (-270, 20), (-340, 100),
                (-375, 175)),
            Clockwise: false)
    };

    private static IReadOnlyList<Vec2> Pts(params (double X, double Y)[] coords)
    {
        var list = new Vec2[coords.Length];
        for (int i = 0; i < coords.Length; i++)
        {
            list[i] = new Vec2(coords[i].X, coords[i].Y);
        }
        return list;
    }
}
