namespace AirlineTycoon.Simulation;

public static class WorldCatalog
{
    public static readonly IReadOnlyList<WorldAirport> Airports = new[]
    {
        // América Latina (incl. MNMG, MMMX, SKBO, SBGR de ATC)
        new WorldAirport("MNMG", "MGA", "Augusto C. Sandino", "Managua", "Nicaragua", WorldRegion.AmericaLatina, 12.14, -86.17, 2442, 16, 450, 0.8, 0.14, 0.7, false),
        new WorldAirport("MMMX", "MEX", "Benito Juárez", "Ciudad de México", "México", WorldRegion.AmericaLatina, 19.44, -99.07, 3985, 64, 1450, 1.8, 0.24, 1.5, true),
        new WorldAirport("MPTO", "PTY", "Tocumen", "Panamá", "Panamá", WorldRegion.AmericaLatina, 9.07, -79.38, 3050, 42, 1100, 1.4, 0.26, 1.6, true),
        new WorldAirport("SKBO", "BOG", "El Dorado", "Bogotá", "Colombia", WorldRegion.AmericaLatina, 4.70, -74.15, 3800, 48, 1200, 1.5, 0.22, 1.7, true),
        new WorldAirport("SPJC", "LIM", "Jorge Chávez", "Lima", "Perú", WorldRegion.AmericaLatina, -12.02, -77.11, 3507, 36, 980, 1.3, 0.20, 1.3, false),
        new WorldAirport("SCEL", "SCL", "Arturo Merino Benítez", "Santiago", "Chile", WorldRegion.AmericaLatina, -33.39, -70.79, 3800, 40, 1150, 1.3, 0.23, 1.2, false),
        new WorldAirport("SAEZ", "EZE", "Ezeiza", "Buenos Aires", "Argentina", WorldRegion.AmericaLatina, -34.82, -58.54, 3300, 38, 1250, 1.4, 0.22, 1.3, false),
        new WorldAirport("SBGR", "GRU", "Guarulhos", "São Paulo", "Brasil", WorldRegion.AmericaLatina, -23.43, -46.47, 3700, 56, 1500, 1.9, 0.27, 1.8, true),
        new WorldAirport("SBGL", "GIG", "Galeão", "Río de Janeiro", "Brasil", WorldRegion.AmericaLatina, -22.81, -43.25, 4000, 34, 1100, 1.2, 0.19, 1.0, false),
        new WorldAirport("MROC", "SJO", "Juan Santamaría", "San José", "Costa Rica", WorldRegion.AmericaLatina, 9.99, -84.21, 3012, 24, 650, 1.0, 0.16, 0.9, false),
        new WorldAirport("MUHA", "HAV", "José Martí", "La Habana", "Cuba", WorldRegion.AmericaLatina, 22.99, -82.41, 4000, 22, 700, 0.9, 0.12, 0.7, false),

        // América del Norte (incl. KJFK, KSAN de ATC)
        new WorldAirport("KJFK", "JFK", "John F. Kennedy", "Nueva York", "EE. UU.", WorldRegion.AmericaNorte, 40.64, -73.78, 4423, 88, 2800, 2.3, 0.36, 2.1, true),
        new WorldAirport("KSAN", "SAN", "San Diego Intl", "San Diego", "EE. UU.", WorldRegion.AmericaNorte, 32.73, -117.19, 2865, 32, 1400, 1.2, 0.24, 0.9, false),
        new WorldAirport("KLAX", "LAX", "Los Angeles Intl", "Los Ángeles", "EE. UU.", WorldRegion.AmericaNorte, 33.94, -118.41, 3939, 92, 2600, 2.4, 0.33, 2.2, true),
        new WorldAirport("KATL", "ATL", "Hartsfield-Jackson", "Atlanta", "EE. UU.", WorldRegion.AmericaNorte, 33.64, -84.43, 3776, 98, 2200, 2.5, 0.30, 1.9, true),
        new WorldAirport("KORD", "ORD", "O'Hare Intl", "Chicago", "EE. UU.", WorldRegion.AmericaNorte, 41.97, -87.91, 3962, 84, 2400, 2.1, 0.32, 2.0, true),
        new WorldAirport("KMIA", "MIA", "Miami Intl", "Miami", "EE. UU.", WorldRegion.AmericaNorte, 25.80, -80.29, 3962, 68, 2000, 1.9, 0.28, 2.3, true),
        new WorldAirport("KDFW", "DFW", "Dallas/Fort Worth", "Dallas", "EE. UU.", WorldRegion.AmericaNorte, 32.90, -97.04, 4085, 80, 2100, 2.0, 0.31, 1.7, true),
        new WorldAirport("CYYZ", "YYZ", "Toronto Pearson", "Toronto", "Canadá", WorldRegion.AmericaNorte, 43.68, -79.63, 3389, 58, 2150, 1.7, 0.29, 1.5, true),

        // Europa (incl. LEMD, EGKK, EHAM de ATC)
        new WorldAirport("LEMD", "MAD", "Adolfo Suárez Barajas", "Madrid", "España", WorldRegion.Europa, 40.47, -3.56, 4179, 76, 2100, 2.0, 0.28, 1.6, true),
        new WorldAirport("LEBL", "BCN", "El Prat", "Barcelona", "España", WorldRegion.Europa, 41.30, 2.08, 3352, 58, 1850, 1.7, 0.24, 1.2, false),
        new WorldAirport("EGKK", "LGW", "London Gatwick", "Londres", "Reino Unido", WorldRegion.Europa, 51.15, -0.19, 3316, 62, 2500, 1.9, 0.28, 1.3, true),
        new WorldAirport("EGLL", "LHR", "London Heathrow", "Londres", "Reino Unido", WorldRegion.Europa, 51.47, -0.46, 3902, 92, 3400, 2.5, 0.40, 2.0, true),
        new WorldAirport("EHAM", "AMS", "Schiphol", "Ámsterdam", "Países Bajos", WorldRegion.Europa, 52.31, 4.76, 3800, 78, 2400, 2.0, 0.31, 2.1, true),
        new WorldAirport("LFPG", "CDG", "Charles de Gaulle", "París", "Francia", WorldRegion.Europa, 49.01, 2.55, 4215, 86, 2700, 2.3, 0.35, 2.0, true),
        new WorldAirport("EDDF", "FRA", "Frankfurt", "Fráncfort", "Alemania", WorldRegion.Europa, 50.03, 8.57, 4000, 82, 2600, 2.1, 0.37, 2.4, true),
        new WorldAirport("LIRF", "FCO", "Fiumicino", "Roma", "Italia", WorldRegion.Europa, 41.80, 12.24, 3900, 62, 1950, 1.8, 0.24, 1.2, false),
        new WorldAirport("LSZH", "ZRH", "Zúrich", "Zúrich", "Suiza", WorldRegion.Europa, 47.46, 8.55, 3700, 48, 2550, 1.4, 0.38, 1.3, false),
        new WorldAirport("LPPT", "LIS", "Humberto Delgado", "Lisboa", "Portugal", WorldRegion.Europa, 38.78, -9.14, 3805, 44, 1650, 1.4, 0.22, 1.0, false),
        new WorldAirport("LTFM", "IST", "Istanbul Airport", "Estambul", "Turquía", WorldRegion.Europa, 41.28, 28.75, 4100, 84, 1900, 2.2, 0.27, 2.1, true),
        new WorldAirport("ESSA", "ARN", "Stockholm Arlanda", "Estocolmo", "Suecia", WorldRegion.Europa, 59.65, 17.92, 3301, 38, 1800, 1.2, 0.29, 1.0, false),

        // Medio Oriente (incl. OMDB de ATC)
        new WorldAirport("OMDB", "DXB", "Dubai Intl", "Dubái", "EAU", WorldRegion.MedioOriente, 25.25, 55.36, 4447, 94, 2400, 2.4, 0.36, 2.4, true),
        new WorldAirport("OTHH", "DOH", "Hamad Intl", "Doha", "Catar", WorldRegion.MedioOriente, 25.27, 51.61, 4850, 74, 2100, 1.9, 0.34, 2.1, true),
        new WorldAirport("OERK", "RUH", "King Khalid", "Riad", "Arabia Saudita", WorldRegion.MedioOriente, 24.96, 46.70, 4205, 52, 1600, 1.5, 0.29, 1.5, false),
        new WorldAirport("LLBG", "TLV", "Ben Gurion", "Tel Aviv", "Israel", WorldRegion.MedioOriente, 32.01, 34.89, 4062, 42, 1750, 1.3, 0.31, 1.1, false),

        // Asia-Pacífico (incl. RJTT de ATC)
        new WorldAirport("RJTT", "HND", "Tokyo Haneda", "Tokio", "Japón", WorldRegion.AsiaPacifico, 35.55, 139.78, 3360, 88, 2900, 2.4, 0.38, 2.0, true),
        new WorldAirport("RKSI", "ICN", "Incheon Intl", "Seúl", "Corea del Sur", WorldRegion.AsiaPacifico, 37.46, 126.44, 4000, 76, 2300, 2.1, 0.33, 2.4, true),
        new WorldAirport("ZSPD", "PVG", "Shanghai Pudong", "Shanghái", "China", WorldRegion.AsiaPacifico, 31.14, 121.81, 4000, 86, 2200, 2.3, 0.34, 2.6, true),
        new WorldAirport("VHHH", "HKG", "Hong Kong Intl", "Hong Kong", "China", WorldRegion.AsiaPacifico, 22.31, 113.91, 3800, 78, 2500, 2.1, 0.37, 2.7, true),
        new WorldAirport("WSSS", "SIN", "Singapore Changi", "Singapur", "Singapur", WorldRegion.AsiaPacifico, 1.36, 103.99, 4000, 80, 2250, 2.2, 0.38, 2.3, true),
        new WorldAirport("VTBS", "BKK", "Suvarnabhumi", "Bangkok", "Tailandia", WorldRegion.AsiaPacifico, 13.69, 100.75, 4000, 66, 1600, 2.0, 0.22, 1.6, true),
        new WorldAirport("VIDP", "DEL", "Indira Gandhi", "Nueva Delhi", "India", WorldRegion.AsiaPacifico, 28.56, 77.10, 4430, 70, 1550, 2.1, 0.25, 1.7, true),
        new WorldAirport("RPLL", "MNL", "Ninoy Aquino", "Manila", "Filipinas", WorldRegion.AsiaPacifico, 14.51, 121.02, 3737, 46, 1300, 1.5, 0.19, 1.2, false),
        new WorldAirport("WMKK", "KUL", "Kuala Lumpur Intl", "Kuala Lumpur", "Malasia", WorldRegion.AsiaPacifico, 2.75, 101.71, 4124, 58, 1400, 1.6, 0.23, 1.5, false),

        // África y Oceanía (incl. FAOR, YSSY de ATC)
        new WorldAirport("FAOR", "JNB", "O. R. Tambo", "Johannesburgo", "Sudáfrica", WorldRegion.AfricaOceania, -26.14, 28.25, 4418, 52, 1550, 1.5, 0.25, 1.6, true),
        new WorldAirport("HECA", "CAI", "Cairo Intl", "El Cairo", "Egipto", WorldRegion.AfricaOceania, 30.12, 31.41, 4000, 48, 1350, 1.5, 0.21, 1.3, false),
        new WorldAirport("GMMN", "CMN", "Mohammed V", "Casablanca", "Marruecos", WorldRegion.AfricaOceania, 33.37, -7.59, 3720, 34, 1150, 1.2, 0.20, 1.0, false),
        new WorldAirport("DNMM", "LOS", "Murtala Muhammed", "Lagos", "Nigeria", WorldRegion.AfricaOceania, 6.58, 3.32, 3900, 32, 1250, 1.2, 0.21, 1.2, false),
        new WorldAirport("YSSY", "SYD", "Sydney Kingsford Smith", "Sídney", "Australia", WorldRegion.AfricaOceania, -33.95, 151.18, 3962, 62, 2450, 1.9, 0.34, 1.6, true),
        new WorldAirport("NZAA", "AKL", "Auckland Intl", "Auckland", "Nueva Zelanda", WorldRegion.AfricaOceania, -37.01, 174.79, 3635, 36, 1750, 1.2, 0.26, 1.2, false)
    };

    public static readonly IReadOnlyList<AircraftModelSpec> AircraftModels = new[]
    {
        // Regional
        new AircraftModelSpec("AT76", "ATR 72-600", AircraftCategory.Regional, 72, 2, 1520, 510, 1350, 1.35, 26_000_000, 210_000, 55_000),
        new AircraftModelSpec("E295", "Embraer E195-E2", AircraftCategory.Regional, 132, 4, 4815, 870, 1800, 2.35, 68_000_000, 460_000, 110_000),
        // Pasillo Único
        new AircraftModelSpec("A223", "Airbus A220-300", AircraftCategory.PasilloUnico, 145, 5, 6300, 871, 1890, 2.55, 86_000_000, 560_000, 135_000),
        new AircraftModelSpec("B38M", "Boeing 737 MAX 8", AircraftCategory.PasilloUnico, 178, 6, 6570, 839, 2100, 2.75, 102_000_000, 680_000, 155_000),
        new AircraftModelSpec("A20N", "Airbus A320neo", AircraftCategory.PasilloUnico, 180, 6, 6300, 840, 2050, 2.68, 108_000_000, 710_000, 160_000),
        new AircraftModelSpec("A21X", "Airbus A321XLR", AircraftCategory.PasilloUnico, 206, 8, 8700, 840, 2350, 3.05, 136_000_000, 880_000, 195_000),
        // Doble Pasillo
        new AircraftModelSpec("B789", "Boeing 787-9 Dreamliner", AircraftCategory.DoblePasillo, 290, 16, 14010, 903, 2800, 5.45, 255_000_000, 1_650_000, 360_000),
        new AircraftModelSpec("A359", "Airbus A350-900", AircraftCategory.DoblePasillo, 315, 18, 15000, 910, 2850, 5.70, 295_000_000, 1_900_000, 400_000),
        new AircraftModelSpec("B77W", "Boeing 777-300ER", AircraftCategory.DoblePasillo, 370, 24, 13650, 905, 3100, 7.60, 325_000_000, 2_150_000, 480_000),
        new AircraftModelSpec("A388", "Airbus A380-800", AircraftCategory.DoblePasillo, 540, 22, 14800, 903, 3300, 11.40, 420_000_000, 2_850_000, 690_000),
        // Cargueros
        new AircraftModelSpec("B73F", "Boeing 737-800BCF", AircraftCategory.Carguero, 0, 23, 3750, 830, 2100, 2.85, 42_000_000, 340_000, 95_000),
        new AircraftModelSpec("B76F", "Boeing 767-300F", AircraftCategory.Carguero, 0, 54, 6025, 851, 2600, 4.95, 135_000_000, 940_000, 220_000),
        new AircraftModelSpec("A33F", "Airbus A330-200F", AircraftCategory.Carguero, 0, 70, 7400, 871, 2700, 5.55, 185_000_000, 1_250_000, 275_000),
        new AircraftModelSpec("B77F", "Boeing 777F", AircraftCategory.Carguero, 0, 102, 9200, 896, 3000, 7.15, 290_000_000, 1_950_000, 390_000)
    };

    public static readonly IReadOnlyList<ScenarioSpec> Scenarios = new[]
    {
        new ScenarioSpec("rescate", "1. Rescate en Quiebra",
            "Toma una aerolínea al borde de la insolvencia en Madrid y alcanza beneficios sólidos en 90 días.",
            "Lograr beneficio diario ≥ $180,000 y valoración ≥ $180M.", "LEMD", 35_000_000, 180_000_000, 180_000, 3, 0, 90, 1.0),
        new ScenarioSpec("latam", "2. Puente Latinoamericano",
            "Conecta los grandes aeropuertos de América Latina partiendo desde Managua o Ciudad de México.",
            "Operar ≥ 6 rutas rentables y valoración ≥ $220M.", "MMMX", 80_000_000, 220_000_000, 200_000, 6, 0, 150, 1.0),
        new ScenarioSpec("atlantico", "3. Dominio Transatlántico",
            "Compite contra gigantes entre Europa y EE. UU. desde JFK.",
            "Valoración ≥ $360M y beneficio diario ≥ $300,000.", "KJFK", 140_000_000, 360_000_000, 300_000, 5, 0, 180, 1.05),
        new ScenarioSpec("petroleo", "4. Crisis Petrolera",
            "El Jet-A1 inicia al doble de precio. Usa cobertura (hedging) y aviones eficientes.",
            "Sobrevivir y lograr valoración ≥ $240M con ≥ 4 rutas.", "EHAM", 110_000_000, 240_000_000, 150_000, 4, 0, 120, 1.85),
        new ScenarioSpec("carga", "5. Gigante de Carga",
            "Crea un operador carguero global aprovechando los corredores de Asia y América.",
            "Poseer ≥ 3 cargueros y beneficio diario ≥ $260,000.", "VHHH", 160_000_000, 320_000_000, 260_000, 4, 3, 160, 1.0),
        new ScenarioSpec("lowcost", "6. Revolución Low-Cost",
            "Domina Europa desde Gatwick con rutas de alta ocupación y bajos costos.",
            "Abrir ≥ 7 rutas y valoración ≥ $280M.", "EGKK", 120_000_000, 280_000_000, 220_000, 7, 0, 150, 0.95),
        new ScenarioSpec("megahub_me", "7. Megahub de Medio Oriente",
            "Convierte a Dubái en el gran puente intercontinental entre Europa, Asia y África.",
            "Operar ≥ 6 rutas y valoración ≥ $380M.", "OMDB", 150_000_000, 380_000_000, 280_000, 6, 0, 165, 0.95),
        new ScenarioSpec("asia_boom", "8. Auge Turístico Asia-Pacífico",
            "Aprovecha el crecimiento turístico regional operando desde Tokio Haneda.",
            "Lograr beneficio diario ≥ $320,000, ≥ 6 rutas y valoración ≥ $400M.", "RJTT", 175_000_000, 400_000_000, 320_000, 6, 0, 170, 1.0),
        new ScenarioSpec("emperador_global", "9. Emperador Global",
            "Construye el mayor imperio aéreo del planeta partiendo desde Nueva York.",
            "Valoración ≥ $600M, ≥ 8 rutas y beneficio diario ≥ $450,000.", "KJFK", 220_000_000, 600_000_000, 450_000, 8, 0, 220, 1.05)
    };

    public static WorldAirport? FindAirport(string? icao) =>
        Airports.FirstOrDefault(a => string.Equals(a.Icao, icao, StringComparison.OrdinalIgnoreCase)
                                  || string.Equals(a.Iata, icao, StringComparison.OrdinalIgnoreCase));

    public static AircraftModelSpec? FindModel(string? code) =>
        AircraftModels.FirstOrDefault(m => string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase));

    public static (string Label, int Level) GetScenarioDifficulty(ScenarioSpec sc) => sc.Id switch
    {
        "rescate" => ("Extrema", 4),
        "emperador_global" => ("Extrema", 4),
        "petroleo" => ("Difícil", 3),
        "atlantico" => ("Difícil", 3),
        "asia_boom" => ("Difícil", 3),
        "carga" => ("Media", 2),
        "lowcost" => ("Media", 2),
        "megahub_me" => ("Media", 2),
        _ => ("Fácil", 1)
    };

    public static double HaversineKm(WorldAirport a, WorldAirport b)
    {
        const double R = 6371.0;
        double dLat = (b.LatDeg - a.LatDeg) * Math.PI / 180.0;
        double dLon = (b.LonDeg - a.LonDeg) * Math.PI / 180.0;
        double lat1 = a.LatDeg * Math.PI / 180.0;
        double lat2 = b.LatDeg * Math.PI / 180.0;
        double h = Math.Pow(Math.Sin(dLat / 2.0), 2)
                 + (Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2.0), 2));
        return 2.0 * R * Math.Asin(Math.Min(1.0, Math.Sqrt(h)));
    }
}
