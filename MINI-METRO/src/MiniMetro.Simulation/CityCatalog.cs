using System;
using System.Collections.Generic;

namespace MiniMetro.Simulation;

public static class CityCatalog
{
    public const float WorldWidth = 1600f;
    public const float WorldHeight = 900f;

    public static readonly IReadOnlyList<CityMapDef> Cities = new List<CityMapDef>
    {
        // 1. Londres — Támesis serpenteante
        new(
            Id: "london",
            Name: "Londres",
            Country: "Reino Unido",
            Subtitle: "Támesis serpenteante · 3 líneas iniciales y puentes clásicos.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "thames",
                    "Río Támesis",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 560), new Vec2f(220, 540), new Vec2f(420, 490),
                        new Vec2f(640, 520), new Vec2f(830, 430), new Vec2f(1040, 465),
                        new Vec2f(1240, 565), new Vec2f(1420, 505), new Vec2f(1640, 520)
                    },
                    HalfWidth: 26f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(620, 310, StationShape.Circle),
                new StationSeedDef(910, 300, StationShape.Triangle),
                new StationSeedDef(780, 620, StationShape.Square)
            }),

        // 2. Nueva York — Hudson + East River + Manhattan
        new(
            Id: "nyc",
            Name: "Nueva York",
            Country: "EE. UU.",
            Subtitle: "Hudson y East River · Isla de Manhattan entre puentes.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "hudson",
                    "Río Hudson",
                    false,
                    new[]
                    {
                        new Vec2f(520, -40), new Vec2f(545, 220), new Vec2f(570, 460),
                        new Vec2f(590, 720), new Vec2f(600, 940)
                    },
                    HalfWidth: 28f),
                new WaterBody(
                    "east_river",
                    "East River",
                    false,
                    new[]
                    {
                        new Vec2f(1030, -40), new Vec2f(995, 210), new Vec2f(940, 420),
                        new Vec2f(915, 610), new Vec2f(840, 780), new Vec2f(770, 940)
                    },
                    HalfWidth: 24f),
                new WaterBody(
                    "ny_bay",
                    "Bahía Superior",
                    true,
                    new[]
                    {
                        new Vec2f(540, 770), new Vec2f(890, 750),
                        new Vec2f(940, 950), new Vec2f(500, 950)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(750, 270, StationShape.Circle),
                new StationSeedDef(770, 500, StationShape.Triangle),
                new StationSeedDef(360, 420, StationShape.Square)
            }),

        // 3. París — Sena + Île de la Cité
        new(
            Id: "paris",
            Name: "París",
            Country: "Francia",
            Subtitle: "Sena y la Île de la Cité · Alta densidad en torno al centro.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "seine_north",
                    "Sena (ramal norte)",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 430), new Vec2f(280, 390), new Vec2f(560, 420),
                        new Vec2f(760, 395), new Vec2f(900, 420), new Vec2f(1130, 520),
                        new Vec2f(1390, 610), new Vec2f(1640, 650)
                    },
                    HalfWidth: 20f),
                new WaterBody(
                    "seine_south",
                    "Sena (ramal sur)",
                    false,
                    new[]
                    {
                        new Vec2f(670, 412), new Vec2f(780, 470), new Vec2f(910, 430)
                    },
                    HalfWidth: 16f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(620, 270, StationShape.Circle),
                new StationSeedDef(960, 310, StationShape.Square),
                new StationSeedDef(790, 600, StationShape.Triangle)
            }),

        // 4. Tokio — Bahía de Tokio + Sumida (Shinkansen)
        new(
            Id: "tokyo",
            Name: "Tokio",
            Country: "Japón",
            Subtitle: "Bahía de Tokio y río Sumida · Incluye tren bala Shinkansen.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 3,
            HasShinkansen: true,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "sumida",
                    "Río Sumida",
                    false,
                    new[]
                    {
                        new Vec2f(1020, -40), new Vec2f(1000, 220),
                        new Vec2f(1040, 440), new Vec2f(1080, 660)
                    },
                    HalfWidth: 22f),
                new WaterBody(
                    "tokyo_bay",
                    "Bahía de Tokio",
                    true,
                    new[]
                    {
                        new Vec2f(700, 940), new Vec2f(820, 740), new Vec2f(1060, 640),
                        new Vec2f(1320, 560), new Vec2f(1640, 540), new Vec2f(1640, 940)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 95, 1480, 780),
            InitialStations: new[]
            {
                new StationSeedDef(590, 320, StationShape.Circle),
                new StationSeedDef(830, 460, StationShape.Triangle),
                new StationSeedDef(700, 190, StationShape.Square)
            }),

        // 5. Berlín — Spree + Havel
        new(
            Id: "berlin",
            Name: "Berlín",
            Country: "Alemania",
            Subtitle: "Ríos Spree y Havel · Dos ejes fluviales cruzando la ciudad.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "spree",
                    "Río Spree",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 390), new Vec2f(290, 395), new Vec2f(580, 340),
                        new Vec2f(880, 430), new Vec2f(1190, 510), new Vec2f(1640, 600)
                    },
                    HalfWidth: 20f),
                new WaterBody(
                    "havel",
                    "Río Havel",
                    false,
                    new[]
                    {
                        new Vec2f(310, -40), new Vec2f(330, 260), new Vec2f(290, 400),
                        new Vec2f(230, 620), new Vec2f(160, 940)
                    },
                    HalfWidth: 24f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(680, 250, StationShape.Circle),
                new StationSeedDef(990, 280, StationShape.Triangle),
                new StationSeedDef(780, 580, StationShape.Square)
            }),

        // 6. Ciudad de México — Xochimilco / Texcoco
        new(
            Id: "cdmx",
            Name: "Ciudad de México",
            Country: "México",
            Subtitle: "Canales de Xochimilco y remanentes de Texcoco.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "texcoco",
                    "Lago de Texcoco",
                    true,
                    new[]
                    {
                        new Vec2f(1120, 150), new Vec2f(1340, 120), new Vec2f(1470, 260),
                        new Vec2f(1410, 430), new Vec2f(1180, 420), new Vec2f(1080, 280)
                    }),
                new WaterBody(
                    "xochimilco",
                    "Canales de Xochimilco",
                    false,
                    new[]
                    {
                        new Vec2f(420, 740), new Vec2f(700, 710), new Vec2f(970, 745),
                        new Vec2f(1210, 690), new Vec2f(1480, 725)
                    },
                    HalfWidth: 18f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(520, 320, StationShape.Circle),
                new StationSeedDef(830, 360, StationShape.Triangle),
                new StationSeedDef(690, 560, StationShape.Square)
            }),

        // 7. Madrid — Manzanares suave (ideal para loops)
        new(
            Id: "madrid",
            Name: "Madrid",
            Country: "España",
            Subtitle: "Manzanares suave · Ideal para líneas circulares y transbordos.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "manzanares",
                    "Río Manzanares",
                    false,
                    new[]
                    {
                        new Vec2f(290, -40), new Vec2f(420, 260), new Vec2f(490, 510),
                        new Vec2f(640, 700), new Vec2f(780, 940)
                    },
                    HalfWidth: 18f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(790, 260, StationShape.Circle),
                new StationSeedDef(1050, 410, StationShape.Triangle),
                new StationSeedDef(770, 550, StationShape.Square)
            }),

        // 8. El Cairo — Nilo + isla Zamalek
        new(
            Id: "cairo",
            Name: "El Cairo",
            Country: "Egipto",
            Subtitle: "El Nilo e isla de Zamalek · Puentes clave de este a oeste.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "nile_west",
                    "Nilo (brazo oeste)",
                    false,
                    new[]
                    {
                        new Vec2f(830, -40), new Vec2f(790, 210), new Vec2f(710, 390),
                        new Vec2f(700, 530), new Vec2f(760, 700), new Vec2f(780, 940)
                    },
                    HalfWidth: 20f),
                new WaterBody(
                    "nile_east",
                    "Nilo (brazo este)",
                    false,
                    new[]
                    {
                        new Vec2f(792, 230), new Vec2f(875, 385), new Vec2f(865, 530),
                        new Vec2f(765, 680)
                    },
                    HalfWidth: 18f)
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(520, 360, StationShape.Circle),
                new StationSeedDef(1050, 340, StationShape.Square),
                new StationSeedDef(1010, 610, StationShape.Triangle)
            }),

        // 9. Sídney — Puerto ramificado
        new(
            Id: "sydney",
            Name: "Sídney",
            Country: "Australia",
            Subtitle: "Puerto ramificado · Ensenadas sinuosas y largos puentes.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "sydney_harbour",
                    "Puerto de Sídney",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 470), new Vec2f(280, 445), new Vec2f(560, 495),
                        new Vec2f(820, 430), new Vec2f(1080, 380), new Vec2f(1380, 330),
                        new Vec2f(1640, 290)
                    },
                    HalfWidth: 28f),
                new WaterBody(
                    "middle_harbour",
                    "Middle Harbour",
                    false,
                    new[]
                    {
                        new Vec2f(950, 405), new Vec2f(930, 210), new Vec2f(980, -40)
                    },
                    HalfWidth: 22f),
                new WaterBody(
                    "parramatta_bay",
                    "Ensenada Sur",
                    false,
                    new[]
                    {
                        new Vec2f(640, 478), new Vec2f(690, 660), new Vec2f(650, 940)
                    },
                    HalfWidth: 20f)
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(460, 260, StationShape.Circle),
                new StationSeedDef(880, 620, StationShape.Triangle),
                new StationSeedDef(1180, 560, StationShape.Square)
            }),

        // 10. Managua — Lago Xolotlán al norte + lagunas Tiscapa / Asososca
        new(
            Id: "managua",
            Name: "Managua",
            Country: "Nicaragua",
            Subtitle: "Lago Xolotlán al norte y lagunas volcánicas Tiscapa y Asososca.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "xolotlan",
                    "Lago Xolotlán",
                    true,
                    new[]
                    {
                        new Vec2f(-40, -40), new Vec2f(1640, -40), new Vec2f(1640, 250),
                        new Vec2f(1380, 225), new Vec2f(1100, 255), new Vec2f(820, 210),
                        new Vec2f(540, 235), new Vec2f(240, 195), new Vec2f(-40, 240)
                    }),
                new WaterBody(
                    "tiscapa",
                    "Laguna de Tiscapa",
                    true,
                    new[]
                    {
                        new Vec2f(770, 440), new Vec2f(830, 430), new Vec2f(865, 475),
                        new Vec2f(840, 525), new Vec2f(775, 520), new Vec2f(745, 480)
                    }),
                new WaterBody(
                    "asososca",
                    "Laguna de Asososca",
                    true,
                    new[]
                    {
                        new Vec2f(310, 415), new Vec2f(365, 405), new Vec2f(395, 445),
                        new Vec2f(375, 490), new Vec2f(315, 485), new Vec2f(290, 445)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 285, 1490, 810),
            InitialStations: new[]
            {
                new StationSeedDef(580, 430, StationShape.Circle),
                new StationSeedDef(990, 460, StationShape.Triangle),
                new StationSeedDef(790, 670, StationShape.Square)
            }),

        // 11. Osaka — Bahía de Osaka + río Yodo (Shinkansen)
        new(
            Id: "osaka",
            Name: "Osaka",
            Country: "Japón",
            Subtitle: "Bahía de Osaka y río Yodo · Incluye tren bala Shinkansen.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 3,
            HasShinkansen: true,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "yodo",
                    "Río Yodo",
                    false,
                    new[]
                    {
                        new Vec2f(1640, 140), new Vec2f(1240, 270), new Vec2f(840, 405),
                        new Vec2f(420, 465)
                    },
                    HalfWidth: 24f),
                new WaterBody(
                    "osaka_bay",
                    "Bahía de Osaka",
                    true,
                    new[]
                    {
                        new Vec2f(-40, 320), new Vec2f(370, 360), new Vec2f(410, 560),
                        new Vec2f(320, 940), new Vec2f(-40, 940)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(860, 230, StationShape.Circle),
                new StationSeedDef(940, 570, StationShape.Triangle),
                new StationSeedDef(1240, 480, StationShape.Square)
            }),

        // 12. Estocolmo — Archipiélago de islas
        new(
            Id: "stockholm",
            Name: "Estocolmo",
            Country: "Suecia",
            Subtitle: "Archipiélago de islas · Alta demanda de puentes y túneles.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 5,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "stockholm_north_channel",
                    "Canal Norte",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 345), new Vec2f(410, 325), new Vec2f(760, 385),
                        new Vec2f(1220, 345)
                    },
                    HalfWidth: 20f),
                new WaterBody(
                    "stockholm_south_channel",
                    "Canal Sur",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 610), new Vec2f(450, 575), new Vec2f(800, 535),
                        new Vec2f(1220, 595)
                    },
                    HalfWidth: 22f),
                new WaterBody(
                    "saltsjon_bay",
                    "Saltsjön",
                    true,
                    new[]
                    {
                        new Vec2f(1210, 260), new Vec2f(1640, 210), new Vec2f(1640, 740),
                        new Vec2f(1200, 680), new Vec2f(1140, 470)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(540, 455, StationShape.Circle),
                new StationSeedDef(940, 460, StationShape.Triangle),
                new StationSeedDef(640, 200, StationShape.Square)
            }),

        // 13. San Petersburgo — Delta del río Neva
        new(
            Id: "saint_petersburg",
            Name: "San Petersburgo",
            Country: "Rusia",
            Subtitle: "Delta del río Neva · Múltiples brazos y desembocadura al golfo.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "finland_gulf",
                    "Golfo de Finlandia",
                    true,
                    new[]
                    {
                        new Vec2f(-40, 120), new Vec2f(270, 150), new Vec2f(310, 480),
                        new Vec2f(280, 830), new Vec2f(-40, 870)
                    }),
                new WaterBody(
                    "neva_main",
                    "Río Neva",
                    false,
                    new[]
                    {
                        new Vec2f(295, 495), new Vec2f(680, 470), new Vec2f(1080, 520),
                        new Vec2f(1640, 565)
                    },
                    HalfWidth: 24f),
                new WaterBody(
                    "neva_north",
                    "Bolshaya Nevka",
                    false,
                    new[]
                    {
                        new Vec2f(680, 470), new Vec2f(580, 265), new Vec2f(275, 225)
                    },
                    HalfWidth: 16f),
                new WaterBody(
                    "neva_south",
                    "Canal Fontanka",
                    false,
                    new[]
                    {
                        new Vec2f(680, 470), new Vec2f(595, 705), new Vec2f(280, 755)
                    },
                    HalfWidth: 16f)
            },
            SpawnBounds: new SpawnBounds(120, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(900, 300, StationShape.Circle),
                new StationSeedDef(960, 690, StationShape.Triangle),
                new StationSeedDef(1240, 360, StationShape.Square)
            }),

        // 14. Montreal — Isla de Montreal entre San Lorenzo y Rivière des Prairies
        new(
            Id: "montreal",
            Name: "Montreal",
            Country: "Canadá",
            Subtitle: "Isla entre el San Lorenzo y Rivière des Prairies.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "st_lawrence",
                    "Río San Lorenzo",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 735), new Vec2f(420, 675), new Vec2f(880, 620),
                        new Vec2f(1260, 485), new Vec2f(1640, 385)
                    },
                    HalfWidth: 26f),
                new WaterBody(
                    "des_prairies",
                    "Rivière des Prairies",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 330), new Vec2f(390, 270), new Vec2f(790, 230),
                        new Vec2f(1160, 300), new Vec2f(1640, 340)
                    },
                    HalfWidth: 20f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(620, 465, StationShape.Circle),
                new StationSeedDef(920, 430, StationShape.Triangle),
                new StationSeedDef(420, 520, StationShape.Square)
            }),

        // 15. San Francisco — Bahía de San Francisco + Golden Gate + East Bay
        new(
            Id: "san_francisco",
            Name: "San Francisco",
            Country: "EE. UU.",
            Subtitle: "Bahía de San Francisco, Golden Gate y corredor de East Bay.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "pacific_ocean",
                    "Océano Pacífico",
                    true,
                    new[]
                    {
                        new Vec2f(-40, -40), new Vec2f(340, -40), new Vec2f(420, 260),
                        new Vec2f(460, 350), new Vec2f(420, 560), new Vec2f(450, 940),
                        new Vec2f(-40, 940)
                    }),
                new WaterBody(
                    "golden_gate",
                    "Golden Gate",
                    false,
                    new[]
                    {
                        new Vec2f(450, 345), new Vec2f(730, 345)
                    },
                    HalfWidth: 28f),
                new WaterBody(
                    "sf_bay",
                    "Bahía de San Francisco",
                    true,
                    new[]
                    {
                        new Vec2f(710, 240), new Vec2f(1070, 225), new Vec2f(1130, 595),
                        new Vec2f(1045, 940), new Vec2f(665, 940), new Vec2f(675, 560),
                        new Vec2f(695, 360)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(555, 515, StationShape.Circle),
                new StationSeedDef(565, 720, StationShape.Triangle),
                new StationSeedDef(1270, 420, StationShape.Square)
            }),

        // 16. Estambul — Estrecho del Bósforo + Cuerno de Oro
        new(
            Id: "istanbul",
            Name: "Estambul",
            Country: "Turquía",
            Subtitle: "Bósforo y Cuerno de Oro · Conecta Europa y Asia.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "bosphorus",
                    "Estrecho del Bósforo",
                    false,
                    new[]
                    {
                        new Vec2f(840, -40), new Vec2f(800, 240), new Vec2f(765, 485),
                        new Vec2f(810, 720), new Vec2f(830, 940)
                    },
                    HalfWidth: 26f),
                new WaterBody(
                    "golden_horn",
                    "Cuerno de Oro",
                    false,
                    new[]
                    {
                        new Vec2f(768, 520), new Vec2f(580, 470), new Vec2f(420, 415),
                        new Vec2f(300, 360)
                    },
                    HalfWidth: 18f),
                new WaterBody(
                    "marmara",
                    "Mar de Mármara",
                    true,
                    new[]
                    {
                        new Vec2f(-40, 815), new Vec2f(1640, 795), new Vec2f(1640, 940),
                        new Vec2f(-40, 940)
                    })
            },
            SpawnBounds: new SpawnBounds(110, 95, 1490, 780),
            InitialStations: new[]
            {
                new StationSeedDef(520, 640, StationShape.Circle),
                new StationSeedDef(610, 265, StationShape.Triangle),
                new StationSeedDef(1080, 460, StationShape.Square)
            }),

        // 17. Hong Kong — Puerto Victoria entre Kowloon y la Isla de Hong Kong
        new(
            Id: "hong_kong",
            Name: "Hong Kong",
            Country: "China",
            Subtitle: "Puerto Victoria entre Kowloon y la Isla de Hong Kong.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 3,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "victoria_harbour",
                    "Puerto Victoria",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 520), new Vec2f(360, 490), new Vec2f(780, 510),
                        new Vec2f(1180, 470), new Vec2f(1640, 530)
                    },
                    HalfWidth: 32f),
                new WaterBody(
                    "east_channel",
                    "Canal Oriental",
                    false,
                    new[]
                    {
                        new Vec2f(1165, 472), new Vec2f(1225, 275), new Vec2f(1195, -40)
                    },
                    HalfWidth: 20f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(640, 310, StationShape.Circle),
                new StationSeedDef(940, 300, StationShape.Triangle),
                new StationSeedDef(790, 700, StationShape.Square)
            }),

        // 18. São Paulo — Ríos Tietê y Pinheiros
        new(
            Id: "sao_paulo",
            Name: "São Paulo",
            Country: "Brasil",
            Subtitle: "Ríos Tietê y Pinheiros · Metrópoli de alta densidad.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "tiete",
                    "Río Tietê",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 300), new Vec2f(380, 280), new Vec2f(820, 315),
                        new Vec2f(1220, 260), new Vec2f(1640, 290)
                    },
                    HalfWidth: 20f),
                new WaterBody(
                    "pinheiros",
                    "Río Pinheiros",
                    false,
                    new[]
                    {
                        new Vec2f(380, 280), new Vec2f(420, 520), new Vec2f(490, 740),
                        new Vec2f(640, 940)
                    },
                    HalfWidth: 18f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(780, 490, StationShape.Circle),
                new StationSeedDef(1080, 470, StationShape.Triangle),
                new StationSeedDef(880, 680, StationShape.Square)
            }),

        // 19. Buenos Aires — Río de la Plata + Riachuelo
        new(
            Id: "buenos_aires",
            Name: "Buenos Aires",
            Country: "Argentina",
            Subtitle: "Río de la Plata y Riachuelo · Corredor radial metropolitano.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 3,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "rio_de_la_plata",
                    "Río de la Plata",
                    true,
                    new[]
                    {
                        new Vec2f(980, -40), new Vec2f(1640, -40), new Vec2f(1640, 940),
                        new Vec2f(1260, 940), new Vec2f(1180, 660), new Vec2f(1080, 410),
                        new Vec2f(920, 180)
                    }),
                new WaterBody(
                    "riachuelo",
                    "Riachuelo",
                    false,
                    new[]
                    {
                        new Vec2f(380, 710), new Vec2f(690, 680), new Vec2f(960, 640),
                        new Vec2f(1195, 620)
                    },
                    HalfWidth: 18f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1400, 800),
            InitialStations: new[]
            {
                new StationSeedDef(640, 310, StationShape.Circle),
                new StationSeedDef(860, 420, StationShape.Triangle),
                new StationSeedDef(540, 510, StationShape.Square)
            }),

        // 20. Seúl — Río Han ancho este-oeste
        new(
            Id: "seoul",
            Name: "Seúl",
            Country: "Corea del Sur",
            Subtitle: "Río Han de este a oeste · Alta capacidad y ritmo intenso.",
            InitialLines: 3,
            MaxLines: 8,
            InitialLocomotives: 4,
            InitialTunnels: 4,
            HasShinkansen: false,
            OvercrowdSeconds: 45f,
            WaterRivers: new[]
            {
                new WaterBody(
                    "han_river",
                    "Río Han",
                    false,
                    new[]
                    {
                        new Vec2f(-40, 430), new Vec2f(340, 460), new Vec2f(720, 445),
                        new Vec2f(1120, 490), new Vec2f(1640, 450)
                    },
                    HalfWidth: 34f)
            },
            SpawnBounds: new SpawnBounds(110, 100, 1490, 800),
            InitialStations: new[]
            {
                new StationSeedDef(560, 270, StationShape.Circle),
                new StationSeedDef(980, 290, StationShape.Triangle),
                new StationSeedDef(760, 670, StationShape.Square)
            })
    };

    public static CityMapDef GetById(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            for (int i = 0; i < Cities.Count; i++)
            {
                if (string.Equals(Cities[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return Cities[i];
            }
        }
        return Cities[0];
    }

    public static int GetIndexById(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            for (int i = 0; i < Cities.Count; i++)
            {
                if (string.Equals(Cities[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return 0;
    }
}
