namespace AiGamesHub.Simulation;

public enum GameCategory
{
    Todos = 0,
    Simulacion = 1,
    Arcade = 2,
    Carreras = 3,
    Puzzle = 4
}

public sealed record HubGameEntry(
    string Slug,
    string FolderName,
    string Title,
    string Version,
    GameCategory Category,
    string Description,
    string IconFileName,
    string LinuxBinaryName,
    string WindowsBinaryName,
    string WindowsInstallFolder,
    string SettingsFileName);

public static class HubCatalog
{
    public static readonly IReadOnlyList<HubGameEntry> Games = new[]
    {
        new HubGameEntry("atc", "ATC", "ATC — Control de Tráfico Aéreo", "1.0.0", GameCategory.Simulacion,
            "Radar militar PPI, 13 aeropuertos reales, VOR/ILS, cartillas EFB, handoffs y consola de comandos.",
            "atc-icon.svg", "ATC-Linux.x86_64", "ATC-Windows.exe", "ATC", "atc_settings.cfg"),
        new HubGameEntry("submarine", "SUBMARINE", "Submarine — Silencio en las Profundidades", "1.0.0", GameCategory.Simulacion,
            "4 clases (WWII y Moderno), 5 teatros, termoclina, TMA, sonar LOFAR, periscopio giratorio y torpedos.",
            "submarine-icon.svg", "Submarine-Linux.x86_64", "Submarine-Windows.exe", "Submarine", "submarine_settings.cfg"),
        new HubGameEntry("eagle-lander", "EAGLE-LANDER", "Eagle Lander", "1.0.0", GameCategory.Simulacion,
            "Alunizaje en 5 cuerpos celestes, consola DSKY Apollo, alarmas 1201/1202 y arco balístico.",
            "eagle-lander-icon.svg", "EagleLander-Linux.x86_64", "EagleLander-Windows.exe", "EagleLander", "eagle_lander_settings.cfg"),
        new HubGameEntry("f1", "F1", "F1 — Campeonato 24 GP", "1.0.0", GameCategory.Carreras,
            "24 circuitos reales, 10 escuderías, neumáticos/desgaste, lluvia, Pit Stops, ERS/DRS y campeonato.",
            "f1-icon.svg", "F1-Linux.x86_64", "F1-Windows.exe", "F1", "f1_settings.cfg"),
        new HubGameEntry("run-horse", "RUN-HORSES", "Run Horse", "1.0.0", GameCategory.Carreras,
            "12 caballos con pelajes distintos, Sorteo Justo CSPRNG, Grand Prix Táctico y Foto-Finish.",
            "run-horse-icon.svg", "RunHorse-Linux.x86_64", "RunHorse-Windows.exe", "RunHorse", "run_horse_settings.cfg"),
        new HubGameEntry("tetris", "TETRIS", "Tetris — Bloques Tácticos", "1.0.0", GameCategory.Puzzle,
            "SRS oficial, 7-Bag, Hold, Ghost, T-Spin, Back-to-Back, giro 180°, PPS/APM y Versus 2P local.",
            "tetris-icon.svg", "Tetris-Linux.x86_64", "Tetris-Windows.exe", "Tetris", "tetris_settings.cfg"),
        new HubGameEntry("sokoban", "SOKOBAN", "Sokoban — 100 Niveles", "1.0.0", GameCategory.Puzzle,
            "100 niveles verificados, deadlocks, Click-to-Move BFS, Editor de niveles .xsb y Replay de solución.",
            "sokoban-icon.svg", "Sokoban-Linux.x86_64", "Sokoban-Windows.exe", "Sokoban", "sokoban_settings.cfg"),
        new HubGameEntry("bubble-shot", "BUBBLE-SHOT", "Bubble Shot", "1.0.0", GameCategory.Puzzle,
            "20 puzzles hexagonales + Infinito, bank shots, swap de burbujas, avalanchas y Versus 2P local.",
            "bubble-shot-icon.svg", "BubbleShot-Linux.x86_64", "BubbleShot-Windows.exe", "BubbleShot", "bubble_shot_settings.cfg"),
        new HubGameEntry("brickbreaker", "BRICKBREAKER", "BrickBreaker", "1.0.0", GameCategory.Arcade,
            "20 niveles, rebote ±65° con efecto English, 5 tipos de ladrillo y 7 cápsulas power-up.",
            "brickbreaker-icon.svg", "BrickBreaker-Linux.x86_64", "BrickBreaker-Windows.exe", "BrickBreaker", "brickbreaker_settings.cfg"),
        new HubGameEntry("paratrooper", "PARATROOPER", "Paratrooper — Defensa Antiaérea", "1.0.0", GameCategory.Arcade,
            "Clásico 1982 y Táctico Moderno: corte de paracaídas, aplastamiento, pirámide de 4 y cazas bombarderos.",
            "paratrooper-icon.svg", "Paratrooper-Linux.x86_64", "Paratrooper-Windows.exe", "Paratrooper", "paratrooper_settings.cfg"),
        new HubGameEntry("asteroides", "ASTEROIDES", "Asteroides", "1.0.0", GameCategory.Arcade,
            "Física 0G real, 4 direcciones + Espacio, fragmentación multi-tamaño y oleadas infinitas.",
            "asteroides-icon.svg", "Asteroides-Linux.x86_64", "Asteroides-Windows.exe", "Asteroides", "asteroides_settings.cfg"),
        new HubGameEntry("centipede", "CENTIPEDE", "Centipede", "1.0.0", GameCategory.Arcade,
            "Ciempiés con división auténtica, hongos 4 HP/veneno, araña, pulga y escorpión.",
            "centipede-icon.svg", "Centipede-Linux.x86_64", "Centipede-Windows.exe", "Centipede", "centipede_settings.cfg"),
        new HubGameEntry("pacman", "PACMAN", "Pac-Man", "1.0.0", GameCategory.Arcade,
            "4 laberintos 28×31 con IA auténtica de Blinky, Pinky, Inky y Clyde.",
            "pacman-icon.svg", "PacMan-Linux.x86_64", "PacMan-Windows.exe", "PacMan", "pacman_settings.cfg"),
        new HubGameEntry("pinball", "PINBALL", "Pinball", "1.0.0", GameCategory.Arcade,
            "Física 240 Hz, 3 mesas temáticas (Neón/Espacial/Faro), Multiball, Kickback, DMD y Tilt.",
            "pinball-icon.svg", "Pinball-Linux.x86_64", "Pinball-Windows.exe", "Pinball", "pinball_settings.cfg"),
        new HubGameEntry("pong", "PONG", "Pong", "1.0.0", GameCategory.Arcade,
            "1P vs IA (4 niveles) y 2P local, efecto spin y 4 modificadores arcade.",
            "pong-icon.svg", "Pong-Linux.x86_64", "Pong-Windows.exe", "Pong", "pong_settings.cfg"),
        new HubGameEntry("robots-wars", "ROBOTS-WARS", "Robots Wars", "1.0.0", GameCategory.Arcade,
            "5 clases IA + jefes, línea de visión, barreras destructibles y velocidad constante 60 Hz.",
            "robots-wars-icon.svg", "RobotsWars-Linux.x86_64", "RobotsWars-Windows.exe", "RobotsWars", "robots_wars_settings.cfg"),
        new HubGameEntry("airline-tycoon", "AIRLINE-TYCOON", "Skyline CEO — Gestión de Aerolíneas", "1.0.0", GameCategory.Simulacion,
            "50 aeropuertos reales, 14 modelos, leasing/compra, cobertura Jet-A1, 4 rivales IA y guardado JSON.",
            "airline-tycoon-icon.svg", "AirlineTycoon-Linux.x86_64", "AirlineTycoon-Windows.exe", "AirlineTycoon", "airline_tycoon_settings.cfg"),
        new HubGameEntry("carrier-ops", "CARRIER-OPS", "Carrier Ops — Portaaviones", "1.0.0", GameCategory.Simulacion,
            "Cubierta de vuelo, radar CATCC, LSO La Bola, CIC, catapultas vapor/EMALS, CASE I/III y defensa SAM.",
            "carrier-ops-icon.svg", "CarrierOps-Linux.x86_64", "CarrierOps-Windows.exe", "CarrierOps", "carrier_ops_settings.cfg"),
        new HubGameEntry("dune-2000", "DUNE-2000", "Dune 2000 — Guerra por la Especia", "1.0.0", GameCategory.Simulacion,
            "RTS clásico: Atreides/Harkonnen/Ordos, 20 mapas grandes, losas, energía, Carryalls, gusano Shai-Hulud y campaña.",
            "dune-2000-icon.svg", "Dune2000-Linux.x86_64", "Dune2000-Windows.exe", "Dune2000", "dune_2000_settings.cfg"),
        new HubGameEntry("rail-dispatch", "RAIL-DISPATCH", "Rail Control — Despacho Ferroviario", "1.0.0", GameCategory.Simulacion,
            "8 redes regionales + Infinito, trenes articulados, puentes/túneles, agujas, señales ABS y mejoras.",
            "rail-dispatch-icon.svg", "RailDispatch-Linux.x86_64", "RailDispatch-Windows.exe", "RailDispatch", "rail_dispatch_settings.json"),
        new HubGameEntry("scorched-tanks", "SCORCHED-TANKS", "Scorched Tanks — Artillería Balística", "1.0.0", GameCategory.Arcade,
            "Terreno destructible píxel a píxel, 8 biomas, 12 armas/utilidades, viento, tienda, IA y Hotseat 2-4P.",
            "scorched-tanks-icon.svg", "ScorchedTanks-Linux.x86_64", "ScorchedTanks-Windows.exe", "ScorchedTanks", "scorched_tanks_settings.json"),
        new HubGameEntry("flight-sim", "FLIGHT-SIM", "Skyline Flight — Simulador de Vuelo 3D", "1.0.0", GameCategory.Simulacion,
            "Simulador 3D 6-DOF: 4 aviones, 6 regiones, PFD/HUD/ND/ILS/PAPI/AP, Escuela (6 lecciones) y 5 desafíos.",
            "flight-sim-icon.svg", "FlightSim-Linux.x86_64", "FlightSim-Windows.exe", "FlightSim", "flight_sim_settings.json"),
        new HubGameEntry("mini-metro", "MINI-METRO", "Mini Metro+ — Red de Metro", "1.0.0", GameCategory.Puzzle,
            "20 ciudades mundiales, enrutamiento BFS con transbordos, Shinkansen, trazado octilineal, Undo, 4 modos y audio pentatónico.",
            "mini-metro-icon.svg", "MiniMetro-Linux.x86_64", "MiniMetro-Windows.exe", "MiniMetro", "mini_metro_settings.json")
    };

    public static string CategoryLabel(GameCategory cat) => cat switch
    {
        GameCategory.Simulacion => "Simulación",
        GameCategory.Arcade => "Arcade",
        GameCategory.Carreras => "Carreras",
        GameCategory.Puzzle => "Puzzle",
        _ => "Todos"
    };
}
