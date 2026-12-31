namespace Sokoban.Simulation;

/// <summary>
/// Catálogo de 100 niveles verificados (4 capítulos × 25 niveles).
/// Cada nivel posee cierre estructural, unicidad ASCII y solución verificada.
/// </summary>
public static class LevelCatalog
{
    public static readonly IReadOnlyList<LevelDefinition> All = new[]
    {
        new LevelDefinition(
            Number: 1,
            Id: "soko-001",
            Name: "Primer Empuje",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "#######",
                "#     #",
                "# @$ .#",
                "#     #",
                "#######"
            },
            ParMoves: 6,
            ParPushes: 2,
            VerifiedSolution: "RR"),
        new LevelDefinition(
            Number: 2,
            Id: "soko-002",
            Name: "Giro en L",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "######",
                "# .  #",
                "#    #",
                "# $  #",
                "# @  #",
                "######"
            },
            ParMoves: 6,
            ParPushes: 2,
            VerifiedSolution: "UU"),
        new LevelDefinition(
            Number: 3,
            Id: "soko-003",
            Name: "Doble Envío",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "#######",
                "#.   .#",
                "# $ $ #",
                "#  @  #",
                "#######"
            },
            ParMoves: 15,
            ParPushes: 4,
            VerifiedSolution: "ULDLURRRDRU"),
        new LevelDefinition(
            Number: 4,
            Id: "soko-004",
            Name: "Rodear la Carga",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "#######",
                "#  .  #",
                "#  #  #",
                "# @$  #",
                "#     #",
                "#######"
            },
            ParMoves: 12,
            ParPushes: 4,
            VerifiedSolution: "RDRUURUL"),
        new LevelDefinition(
            Number: 5,
            Id: "soko-005",
            Name: "Esquina Segura",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "#.    #",
                "# $ $ #",
                "#  #  #",
                "# @  .#",
                "#######"
            },
            ParMoves: 16,
            ParPushes: 5,
            VerifiedSolution: "UURULDRRURDD"),
        new LevelDefinition(
            Number: 6,
            Id: "soko-006",
            Name: "Cruce Oculto",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "######",
                "# .  #",
                "#$ $@#",
                "#.   #",
                "######"
            },
            ParMoves: 16,
            ParPushes: 3,
            VerifiedSolution: "LULLDURRDDLU"),
        new LevelDefinition(
            Number: 7,
            Id: "soko-007",
            Name: "Corredor Final",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "#######",
                "#    ##",
                "#    .#",
                "#@$   #",
                "#    ##",
                "#######"
            },
            ParMoves: 12,
            ParPushes: 4,
            VerifiedSolution: "RRDRULUR"),
        new LevelDefinition(
            Number: 8,
            Id: "soko-008",
            Name: "Patio Angosto",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "########",
                "#.     #",
                "# $. $@#",
                "#      #",
                "########"
            },
            ParMoves: 17,
            ParPushes: 4,
            VerifiedSolution: "LLDLLUDRRUULL"),
        new LevelDefinition(
            Number: 9,
            Id: "soko-009",
            Name: "Sector Lateral",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "########",
                "#      #",
                "# #    #",
                "# @$ # #",
                "#     .#",
                "########"
            },
            ParMoves: 12,
            ParPushes: 4,
            VerifiedSolution: "RURDLDRR"),
        new LevelDefinition(
            Number: 10,
            Id: "soko-010",
            Name: "Bahía Limpio",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "######",
                "#  . #",
                "# $$ #",
                "#  + #",
                "######"
            },
            ParMoves: 15,
            ParPushes: 3,
            VerifiedSolution: "UDLLUURDLDR"),
        new LevelDefinition(
            Number: 11,
            Id: "soko-011",
            Name: "Giro Este",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "#######",
                "#  .. #",
                "# $#$ #",
                "#   @ #",
                "#######"
            },
            ParMoves: 12,
            ParPushes: 3,
            VerifiedSolution: "UDLLULUR"),
        new LevelDefinition(
            Number: 12,
            Id: "soko-012",
            Name: "Anillo Rápido",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "########",
                "##  .$@#",
                "#    $ #",
                "#    #.#",
                "#     ##",
                "########"
            },
            ParMoves: 17,
            ParPushes: 5,
            VerifiedSolution: "LLDRURDLLLLUR"),
        new LevelDefinition(
            Number: 13,
            Id: "soko-013",
            Name: "Bóveda Gemelo",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 1,
            AsciiLines: new[]
            {
                "########",
                "##    .#",
                "# #  $ #",
                "# # $  #",
                "#  .@  #",
                "########"
            },
            ParMoves: 16,
            ParPushes: 4,
            VerifiedSolution: "RULRULLDURUR"),
        new LevelDefinition(
            Number: 14,
            Id: "soko-014",
            Name: "Galería Maestro",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#      #",
                "#      #",
                "# ## $ #",
                "# .  @##",
                "########"
            },
            ParMoves: 18,
            ParPushes: 4,
            VerifiedSolution: "LUURRDLULDRDLL"),
        new LevelDefinition(
            Number: 15,
            Id: "soko-015",
            Name: "Nudo Doble",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "#    .#",
                "#  ##$#",
                "# . $@#",
                "#######"
            },
            ParMoves: 9,
            ParPushes: 3,
            VerifiedSolution: "LLRRU"),
        new LevelDefinition(
            Number: 16,
            Id: "soko-016",
            Name: "Sala Cerrado",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "######",
                "#@$ .#",
                "# ## #",
                "# $. #",
                "######"
            },
            ParMoves: 11,
            ParPushes: 3,
            VerifiedSolution: "RRLLDDR"),
        new LevelDefinition(
            Number: 17,
            Id: "soko-017",
            Name: "Estiba Exacto",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "##@   #",
                "# $   #",
                "#   $ #",
                "#..   #",
                "#######"
            },
            ParMoves: 17,
            ParPushes: 6,
            VerifiedSolution: "DDRDRRULLLULD"),
        new LevelDefinition(
            Number: 18,
            Id: "soko-018",
            Name: "Bloque Sur",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "######",
                "#    #",
                "# # $#",
                "#. $+#",
                "######"
            },
            ParMoves: 11,
            ParPushes: 3,
            VerifiedSolution: "LLRUURD"),
        new LevelDefinition(
            Number: 19,
            Id: "soko-019",
            Name: "Terminal Bajo",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "# .@  #",
                "#  $$ #",
                "#.    #",
                "#     #",
                "#######"
            },
            ParMoves: 14,
            ParPushes: 6,
            VerifiedSolution: "RDLRRDLLLU"),
        new LevelDefinition(
            Number: 20,
            Id: "soko-020",
            Name: "Puente Exterior",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#     .#",
                "#  $@  #",
                "#  ##  #",
                "##    ##",
                "########"
            },
            ParMoves: 14,
            ParPushes: 4,
            VerifiedSolution: "ULLDRRRDRU"),
        new LevelDefinition(
            Number: 21,
            Id: "soko-021",
            Name: "Línea Fino",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#.     #",
                "#  @$  #",
                "#      #",
                "########"
            },
            ParMoves: 12,
            ParPushes: 4,
            VerifiedSolution: "DRURULLL"),
        new LevelDefinition(
            Number: 22,
            Id: "soko-022",
            Name: "Dársena Central",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#     .#",
                "#  $ # #",
                "#.  @$ #",
                "#      #",
                "########"
            },
            ParMoves: 18,
            ParPushes: 6,
            VerifiedSolution: "RDRUUDLLULLULD"),
        new LevelDefinition(
            Number: 23,
            Id: "soko-023",
            Name: "Archivo Abierto",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "######",
                "#..  #",
                "#$ $@#",
                "#    #",
                "######"
            },
            ParMoves: 11,
            ParPushes: 3,
            VerifiedSolution: "LDLUDLU"),
        new LevelDefinition(
            Number: 24,
            Id: "soko-024",
            Name: "Planta Clave",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "#  @  #",
                "# $$# #",
                "#..   #",
                "#######"
            },
            ParMoves: 17,
            ParPushes: 4,
            VerifiedSolution: "DURRDDLLULULD"),
        new LevelDefinition(
            Number: 25,
            Id: "soko-025",
            Name: "Muelle Norte",
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#   .@ #",
                "# #$ $ #",
                "#      #",
                "## .   #",
                "########"
            },
            ParMoves: 14,
            ParPushes: 4,
            VerifiedSolution: "LLDDRRURUL"),
        new LevelDefinition(
            Number: 26,
            Id: "soko-026",
            Name: "Pasillo Estrecho",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#  .   #",
                "#  # # #",
                "# $  $ #",
                "# @  . #",
                "########"
            },
            ParMoves: 28,
            ParPushes: 6,
            VerifiedSolution: "RRRRULRUULLDDLDRLLUULUR"),
        new LevelDefinition(
            Number: 27,
            Id: "soko-027",
            Name: "Dos Esquinas",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "#.   .#",
                "# #$# #",
                "#  @  #",
                "#  $  #",
                "#     #",
                "#######"
            },
            ParMoves: 26,
            ParPushes: 8,
            VerifiedSolution: "UDLLUURRRLDDRDLLDLUUU"),
        new LevelDefinition(
            Number: 28,
            Id: "soko-028",
            Name: "Muelles Gemelos",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#   .  #",
                "# $ #$ #",
                "#   @  #",
                "#  .$  #",
                "#  .   #",
                "########"
            },
            ParMoves: 25,
            ParPushes: 7,
            VerifiedSolution: "RURULDDDLULUULDDDLDR"),
        new LevelDefinition(
            Number: 29,
            Id: "soko-029",
            Name: "Pilar Central",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#######",
                "# . . #",
                "#  #  #",
                "# $ $ #",
                "#  @  #",
                "#  $  #",
                "#  .  #",
                "#######"
            },
            ParMoves: 15,
            ParPushes: 5,
            VerifiedSolution: "DULUUDDRRUU"),
        new LevelDefinition(
            Number: 30,
            Id: "soko-030",
            Name: "Cambio de Lado",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "#  ..  #",
                "#      #",
                "# $##$ #",
                "#  @$  #",
                "#   .  #",
                "########"
            },
            ParMoves: 32,
            ParPushes: 13,
            VerifiedSolution: "LUULURRDRRDDRDLULLDLUUULUR"),
        new LevelDefinition(
            Number: 31,
            Id: "soko-031",
            Name: "Sector Fino",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#    . #",
                "# $ .$@#",
                "#   #$ #",
                "#  .   #",
                "########"
            },
            ParMoves: 25,
            ParPushes: 6,
            VerifiedSolution: "LRDDLUUDDLLLULURURDD"),
        new LevelDefinition(
            Number: 32,
            Id: "soko-032",
            Name: "Bahía Central",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#.     #",
                "#  #   #",
                "# #@$ .#",
                "#  $   #",
                "#      #",
                "########"
            },
            ParMoves: 15,
            ParPushes: 7,
            VerifiedSolution: "RRLDLLDLUUU"),
        new LevelDefinition(
            Number: 33,
            Id: "soko-033",
            Name: "Giro Abierto",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#########",
                "# .     #",
                "#    $@ #",
                "# . ### #",
                "#  $    #",
                "#       #",
                "#########"
            },
            ParMoves: 20,
            ParPushes: 6,
            VerifiedSolution: "LLLDLUDDDRRULDLU"),
        new LevelDefinition(
            Number: 34,
            Id: "soko-034",
            Name: "Anillo Clave",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#  .   #",
                "#@$    #",
                "# $  #.#",
                "#     ##",
                "########"
            },
            ParMoves: 21,
            ParPushes: 8,
            VerifiedSolution: "RLDRRUDDRULURRURD"),
        new LevelDefinition(
            Number: 35,
            Id: "soko-035",
            Name: "Bóveda Norte",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "#########",
                "##      #",
                "#    ## #",
                "#   $@  #",
                "#   #.$ #",
                "#      .#",
                "#########"
            },
            ParMoves: 22,
            ParPushes: 8,
            VerifiedSolution: "LULDDLDRRRRLUURRDL"),
        new LevelDefinition(
            Number: 36,
            Id: "soko-036",
            Name: "Galería Alto",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#     .#",
                "# #  $ #",
                "# #  $@#",
                "#    # #",
                "#    .##",
                "########"
            },
            ParMoves: 17,
            ParPushes: 6,
            VerifiedSolution: "LULDDLDRUUUUR"),
        new LevelDefinition(
            Number: 37,
            Id: "soko-037",
            Name: "Nudo Interior",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "# @    #",
                "# $#$# #",
                "#      #",
                "#  . . #",
                "########"
            },
            ParMoves: 21,
            ParPushes: 6,
            VerifiedSolution: "DDUURRDDLDRULLLDR"),
        new LevelDefinition(
            Number: 38,
            Id: "soko-038",
            Name: "Sala Táctico",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 2,
            AsciiLines: new[]
            {
                "########",
                "#     ##",
                "# #   .#",
                "#@$  # #",
                "# $    #",
                "#   . ##",
                "########"
            },
            ParMoves: 19,
            ParPushes: 8,
            VerifiedSolution: "RRLDLDRRURULURR"),
        new LevelDefinition(
            Number: 39,
            Id: "soko-039",
            Name: "Estiba Oeste",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "# .     #",
                "#   # $.#",
                "#  $ #  #",
                "# $     #",
                "# @  .  #",
                "#########"
            },
            ParMoves: 23,
            ParPushes: 8,
            VerifiedSolution: "UUURDDLDRRUULUURRDR"),
        new LevelDefinition(
            Number: 40,
            Id: "soko-040",
            Name: "Bloque Seguro",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#       #",
                "#     $ #",
                "# #  #. #",
                "#   # $.#",
                "# @$   .#",
                "#########"
            },
            ParMoves: 17,
            ParPushes: 6,
            VerifiedSolution: "RRRRLURURUULD"),
        new LevelDefinition(
            Number: 41,
            Id: "soko-041",
            Name: "Terminal Oculto",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#     #",
                "# $ #.#",
                "# #@$ #",
                "##.   #",
                "#######"
            },
            ParMoves: 22,
            ParPushes: 6,
            VerifiedSolution: "RLUULLDRURDDRDLRRU"),
        new LevelDefinition(
            Number: 42,
            Id: "soko-042",
            Name: "Puente Final",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#   $ .##",
                "#  $  $@#",
                "#  #. # #",
                "#    #  #",
                "#  .    #",
                "#########"
            },
            ParMoves: 36,
            ParPushes: 10,
            VerifiedSolution: "LLDLDLLUUURRDLULDDDLDRUUURURR"),
        new LevelDefinition(
            Number: 43,
            Id: "soko-043",
            Name: "Línea Angosto",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#     @ #",
                "# #.# $ #",
                "# $  #  #",
                "#   .   #",
                "#########"
            },
            ParMoves: 26,
            ParPushes: 6,
            VerifiedSolution: "DDRDLLRUULULLLLDDRDRU"),
        new LevelDefinition(
            Number: 44,
            Id: "soko-044",
            Name: "Dársena Lateral",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#. $@ #",
                "#.# # #",
                "#  #  #",
                "# $.$ #",
                "#     #",
                "#######"
            },
            ParMoves: 31,
            ParPushes: 6,
            VerifiedSolution: "LLRRRDDDDLLULDLUUDRRDRRUL"),
        new LevelDefinition(
            Number: 45,
            Id: "soko-045",
            Name: "Archivo Limpio",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#     #",
                "# $.# #",
                "# #$# #",
                "#  +$ #",
                "#    .#",
                "#######"
            },
            ParMoves: 32,
            ParPushes: 6,
            VerifiedSolution: "UDRLLLUUURRDDUULLDRURRRDDD"),
        new LevelDefinition(
            Number: 46,
            Id: "soko-046",
            Name: "Planta Este",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#  .  #",
                "#  .  #",
                "# $#$ #",
                "# @$. #",
                "#######"
            },
            ParMoves: 41,
            ParPushes: 8,
            VerifiedSolution: "RLULUURRRDRDDLURULULLLDDRDRLUULUR"),
        new LevelDefinition(
            Number: 47,
            Id: "soko-047",
            Name: "Muelle Rápido",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#    +#",
                "#   #$#",
                "#.### #",
                "# $   #",
                "# $ . #",
                "#######"
            },
            ParMoves: 26,
            ParPushes: 5,
            VerifiedSolution: "LLDLLDDDRRULDLURRRRUU"),
        new LevelDefinition(
            Number: 48,
            Id: "soko-048",
            Name: "Pasillo Gemelo",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "#.    ##",
                "# # # .#",
                "#$   $+#",
                "#  $   #",
                "##     #",
                "########"
            },
            ParMoves: 36,
            ParPushes: 8,
            VerifiedSolution: "DLLURLLLDRRDRURUDLLLLLUUDRRRR"),
        new LevelDefinition(
            Number: 49,
            Id: "soko-049",
            Name: "Rampa Maestro",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "#      #",
                "# .    #",
                "#    $ #",
                "# #@$ .#",
                "#      #",
                "########"
            },
            ParMoves: 12,
            ParPushes: 6,
            VerifiedSolution: "RRURULLL"),
        new LevelDefinition(
            Number: 50,
            Id: "soko-050",
            Name: "Pilar Doble",
            Chapter: ChapterId.PasillosEsquinas,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#######",
                "#   $+#",
                "#  # $#",
                "#     #",
                "#  $# #",
                "## . .#",
                "#######"
            },
            ParMoves: 17,
            ParPushes: 5,
            VerifiedSolution: "DDDULLDULUURR"),
        new LevelDefinition(
            Number: 51,
            Id: "soko-051",
            Name: "Bodega Norte",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "# ..   #",
                "# ##$# #",
                "#  $   #",
                "# @# $ #",
                "#   .  #",
                "########"
            },
            ParMoves: 44,
            ParPushes: 11,
            VerifiedSolution: "URRUDDDRRUUUULLLRRRDDLDRDLULUUDRRUULL"),
        new LevelDefinition(
            Number: 52,
            Id: "soko-052",
            Name: "Corredor en Z",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#  .    #",
                "#  # #$ #",
                "# $.@.  #",
                "#  # #  #",
                "#   $   #",
                "#       #",
                "#########"
            },
            ParMoves: 32,
            ParPushes: 10,
            VerifiedSolution: "UULLDLDRDDRRRDRUURULURULLL"),
        new LevelDefinition(
            Number: 53,
            Id: "soko-053",
            Name: "Cruce de Carga",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "#   .  #",
                "#  $#$ #",
                "# . @ .#",
                "#  $#$ #",
                "#   .  #",
                "########"
            },
            ParMoves: 44,
            ParPushes: 14,
            VerifiedSolution: "LLUURDLDRRRURULDDDRDLLLUDRRUULLDLLDRR"),
        new LevelDefinition(
            Number: 54,
            Id: "soko-054",
            Name: "Patio Dividido",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "# .   . #",
                "#  $$$  #",
                "# # @ # #",
                "#  $.   #",
                "#  .    #",
                "#########"
            },
            ParMoves: 26,
            ParPushes: 9,
            VerifiedSolution: "DDLLURUUDRRULURLLDDD"),
        new LevelDefinition(
            Number: 55,
            Id: "soko-055",
            Name: "Orden Secuencial",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "########",
                "# .  . #",
                "# #$$# #",
                "#  @$  #",
                "#  $   #",
                "# .  . #",
                "########"
            },
            ParMoves: 38,
            ParPushes: 11,
            VerifiedSolution: "UDDLDRRURULRRUULLLDDDRDLUURULUR"),
        new LevelDefinition(
            Number: 56,
            Id: "soko-056",
            Name: "Anillo Este",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#       #",
                "#  .    #",
                "# #@$  .#",
                "#       #",
                "# # $ $.#",
                "##     ##",
                "#########"
            },
            ParMoves: 20,
            ParPushes: 8,
            VerifiedSolution: "RRRLDDRLDLUUURUL"),
        new LevelDefinition(
            Number: 57,
            Id: "soko-057",
            Name: "Bóveda Rápido",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#       #",
                "#  $  ..#",
                "#  $@   #",
                "# $.    #",
                "# ##   $#",
                "#    .  #",
                "#########"
            },
            ParMoves: 43,
            ParPushes: 12,
            VerifiedSolution: "RRDDDRUUULLULULLDRRRLLLDLDRURRURDDD"),
        new LevelDefinition(
            Number: 58,
            Id: "soko-058",
            Name: "Galería Gemelo",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "##########",
                "#      . #",
                "# @$     #",
                "# $.# #  #",
                "#  #  #$ #",
                "#   .    #",
                "#        #",
                "##########"
            },
            ParMoves: 26,
            ParPushes: 8,
            VerifiedSolution: "DDLDRRDRRRRUUUULLLULD"),
        new LevelDefinition(
            Number: 59,
            Id: "soko-059",
            Name: "Nudo Maestro",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "##########",
                "#.  .  $+#",
                "#  #.#   #",
                "# $      #",
                "#     $  #",
                "# $   #  #",
                "#        #",
                "##########"
            },
            ParMoves: 52,
            ParPushes: 16,
            VerifiedSolution: "DLLURDDDLLDLUULLDLUUDDDRRDRUULURUDDRRULDLU"),
        new LevelDefinition(
            Number: 60,
            Id: "soko-060",
            Name: "Sala Doble",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "########",
                "#      #",
                "# ## $ #",
                "#.#+$ .#",
                "#$ #$# #",
                "#   .  #",
                "########"
            },
            ParMoves: 45,
            ParPushes: 11,
            VerifiedSolution: "RUURRDDLLUURDRDDDLLLLLUDRRRUURUULDDD"),
        new LevelDefinition(
            Number: 61,
            Id: "soko-061",
            Name: "Estiba Cerrado",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "#  @    #",
                "# #$. $ #",
                "# .   . #",
                "# $  #. #",
                "#  ###$ #",
                "#       #",
                "#########"
            },
            ParMoves: 41,
            ParPushes: 8,
            VerifiedSolution: "DRDLUULLDDRRLLDDRURRURUURDRDDDDLU"),
        new LevelDefinition(
            Number: 62,
            Id: "soko-062",
            Name: "Bloque Exacto",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "##########",
                "#       .#",
                "#  ## $ .#",
                "# #    $ #",
                "#     #@ #",
                "# .$  #$ #",
                "#     .  #",
                "##########"
            },
            ParMoves: 33,
            ParPushes: 8,
            VerifiedSolution: "DUULURLLURRDDDDRDLUUULLDLDL"),
        new LevelDefinition(
            Number: 63,
            Id: "soko-063",
            Name: "Terminal Sur",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 3,
            AsciiLines: new[]
            {
                "#########",
                "# .     #",
                "# # # $ #",
                "#     # #",
                "#  $ # .#",
                "#@$  .# #",
                "##      #",
                "#########"
            },
            ParMoves: 27,
            ParPushes: 10,
            VerifiedSolution: "RRRLUUUDRRURURDDUULLLL"),
        new LevelDefinition(
            Number: 64,
            Id: "soko-064",
            Name: "Puente Bajo",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#   @    #",
                "# $ $$...#",
                "# ## #   #",
                "#     ## #",
                "#        #",
                "##########"
            },
            ParMoves: 47,
            ParPushes: 12,
            VerifiedSolution: "DRRRDRDDLLLLUUDLLLUUURRDRRRLLLULLDRRRR"),
        new LevelDefinition(
            Number: 65,
            Id: "soko-065",
            Name: "Línea Exterior",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#    @   #",
                "#. # $   #",
                "# $#. ## #",
                "#   # $ .#",
                "#        #",
                "##########"
            },
            ParMoves: 38,
            ParPushes: 8,
            VerifiedSolution: "RDLULDULLDDLDDRRULDLUUDDRRRRURR"),
        new LevelDefinition(
            Number: 66,
            Id: "soko-066",
            Name: "Dársena Fino",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "#  .    #",
                "#  # .# #",
                "#.$@$   #",
                "# .$  $ #",
                "#       #",
                "#########"
            },
            ParMoves: 32,
            ParPushes: 10,
            VerifiedSolution: "LRRDLRDRRRULLDLUUURULDDDRU"),
        new LevelDefinition(
            Number: 67,
            Id: "soko-067",
            Name: "Archivo Central",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "# .     .#",
                "# $#   $ #",
                "# . #$#  #",
                "#    @   #",
                "##########"
            },
            ParMoves: 36,
            ParPushes: 10,
            VerifiedSolution: "UULURLLLDURRRDRRULLLLRDRRRDRU"),
        new LevelDefinition(
            Number: 68,
            Id: "soko-068",
            Name: "Planta Abierto",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#        #",
                "#        #",
                "#   .  # #",
                "# $#  #. #",
                "#  .#$$$.#",
                "##   @   #",
                "##########"
            },
            ParMoves: 40,
            ParPushes: 8,
            VerifiedSolution: "UUDDRRUDLLURRLLULUURRDLULLDLDLDR"),
        new LevelDefinition(
            Number: 69,
            Id: "soko-069",
            Name: "Muelle Clave",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#    .. ##",
                "#      # #",
                "#   #$$# #",
                "## .   $@#",
                "##########"
            },
            ParMoves: 16,
            ParPushes: 8,
            VerifiedSolution: "LLUUDDLUUDDL"),
        new LevelDefinition(
            Number: 70,
            Id: "soko-070",
            Name: "Pasillo Norte",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#      . #",
                "# $##  # #",
                "#@$  #$# #",
                "#. .     #",
                "##########"
            },
            ParMoves: 47,
            ParPushes: 10,
            VerifiedSolution: "RDRRRRUULURLLLLDDLDRUUURRRRDDDLLULLULD"),
        new LevelDefinition(
            Number: 71,
            Id: "soko-071",
            Name: "Rampa Alto",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#. .     #",
                "#.$ $ #  #",
                "# $ #@$ .#",
                "# ##  #  #",
                "#        #",
                "##       #",
                "##########"
            },
            ParMoves: 41,
            ParPushes: 8,
            VerifiedSolution: "RRLLUULLDDLURULRRRDLRDDDLLLLUURRU"),
        new LevelDefinition(
            Number: 72,
            Id: "soko-072",
            Name: "Pilar Interior",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#   .   .#",
                "#    @ . #",
                "#  $ $ # #",
                "# # $  #$#",
                "##  .    #",
                "##########"
            },
            ParMoves: 38,
            ParPushes: 14,
            VerifiedSolution: "DLDLULURRRRDDDRRUUUDDDLLLUUURUL"),
        new LevelDefinition(
            Number: 73,
            Id: "soko-073",
            Name: "Bodega Táctico",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#   $..  #",
                "# #@  .$ #",
                "# $$  #  #",
                "#      # #",
                "#.       #",
                "##########"
            },
            ParMoves: 45,
            ParPushes: 12,
            VerifiedSolution: "DDRDLLULURRRDRULLUURRLDDRUDDDRRRUUUL"),
        new LevelDefinition(
            Number: 74,
            Id: "soko-074",
            Name: "Esquina Oeste",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#   .    #",
                "# $ # #$$#",
                "# .    $+#",
                "##      .#",
                "##########"
            },
            ParMoves: 42,
            ParPushes: 12,
            VerifiedSolution: "LLLLDLUUDLLUURDURDDRRUURRDURDLDLDR"),
        new LevelDefinition(
            Number: 75,
            Id: "soko-075",
            Name: "Cruce Seguro",
            Chapter: ChapterId.LogisticaAvanzada,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "#   .   #",
                "# # # # #",
                "#.  $@# #",
                "# $ # $ #",
                "##     .#",
                "#########"
            },
            ParMoves: 43,
            ParPushes: 8,
            VerifiedSolution: "DRLULRUURRDDDLDLLLLURUUDDLLUUURRDDL"),
        new LevelDefinition(
            Number: 76,
            Id: "soko-076",
            Name: "Cuatro Esquinas",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "# .   . #",
                "# # $ # #",
                "#  $@$  #",
                "# # $ # #",
                "# .   . #",
                "#########"
            },
            ParMoves: 29,
            ParPushes: 14,
            VerifiedSolution: "ULDDUUURRDDDLDRLLUUURUL"),
        new LevelDefinition(
            Number: 77,
            Id: "soko-077",
            Name: "Laberinto Central",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "# .   . #",
                "#  $ $  #",
                "#  # #  #",
                "#  $@$  #",
                "#  . .  #",
                "#########"
            },
            ParMoves: 36,
            ParPushes: 14,
            VerifiedSolution: "LDLUUURURDRLDDRDLRRRUULUDDRDL"),
        new LevelDefinition(
            Number: 78,
            Id: "soko-078",
            Name: "Bóveda Interna",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "#  ...  #",
                "#  $$$  #",
                "# ## ## #",
                "#  @ $  #",
                "#   .   #",
                "#########"
            },
            ParMoves: 66,
            ParPushes: 17,
            VerifiedSolution: "RUULURRLDDDDRRULDLUUUDDRRRUULLULDDDLLLUURRLLDDRRRUURRRUL"),
        new LevelDefinition(
            Number: 79,
            Id: "soko-079",
            Name: "Doble Anillo",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "# . . . #",
                "#  # #  #",
                "# $ $ $ #",
                "#  @ $  #",
                "#   .   #",
                "#########"
            },
            ParMoves: 25,
            ParPushes: 8,
            VerifiedSolution: "LUUDDRRUUDRDRUUDDDL"),
        new LevelDefinition(
            Number: 80,
            Id: "soko-080",
            Name: "Gran Almacén",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "#.  .  .#",
                "# $ # $ #",
                "#  $@$  #",
                "#   $   #",
                "# .   . #",
                "#########"
            },
            ParMoves: 48,
            ParPushes: 15,
            VerifiedSolution: "RRUDLLDULULDDRDRRUUURRULLDDRDRUUDLLLLLLU"),
        new LevelDefinition(
            Number: 81,
            Id: "soko-081",
            Name: "Nudo Alto",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#  .     #",
                "#  $@ .  #",
                "# $      #",
                "#    $#$.#",
                "#  ## #  #",
                "#       .#",
                "##########"
            },
            ParMoves: 48,
            ParPushes: 18,
            VerifiedSolution: "DLULLDRRRRRRURDDDLUURULDDDDLLUULURRRURD"),
        new LevelDefinition(
            Number: 82,
            Id: "soko-082",
            Name: "Sala Interior",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "##  @    #",
                "# . $.#  #",
                "#  #.    #",
                "# $  $ $ #",
                "#        #",
                "#   .   ##",
                "##########"
            },
            ParMoves: 33,
            ParPushes: 10,
            VerifiedSolution: "DRDDDRRURULLDDDLULLLUUDRRRU"),
        new LevelDefinition(
            Number: 83,
            Id: "soko-083",
            Name: "Estiba Táctico",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "#    .  #",
                "# #   $ #",
                "#  # $  #",
                "# @$ #  #",
                "#   $.  #",
                "# . .   #",
                "#########"
            },
            ParMoves: 36,
            ParPushes: 10,
            VerifiedSolution: "DRRULRUURURRDLDLULDDDLLLUURDD"),
        new LevelDefinition(
            Number: 84,
            Id: "soko-084",
            Name: "Bloque Oeste",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#  .@$   #",
                "#  #$ .# #",
                "#  .. ## #",
                "# $    $ #",
                "#        #",
                "##########"
            },
            ParMoves: 43,
            ParPushes: 12,
            VerifiedSolution: "DRRULLRRRRDDDLLDLUULURDLDLDLLURRDRU"),
        new LevelDefinition(
            Number: 85,
            Id: "soko-085",
            Name: "Terminal Seguro",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#.   .  .#",
                "# $ #$ # #",
                "# # #    #",
                "#    #$# #",
                "# $   +  #",
                "##########"
            },
            ParMoves: 52,
            ParPushes: 12,
            VerifiedSolution: "UUUDDDLLULLLDRRRRLULUULRDDLLUURURRRRRLDDLU"),
        new LevelDefinition(
            Number: 86,
            Id: "soko-086",
            Name: "Puente Oculto",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "#########",
                "#    .  #",
                "# $ $ # #",
                "#.      #",
                "# $##.$ #",
                "##@   . #",
                "#########"
            },
            ParMoves: 26,
            ParPushes: 10,
            VerifiedSolution: "ULURRRULLULDURRRDRDRD"),
        new LevelDefinition(
            Number: 87,
            Id: "soko-087",
            Name: "Línea Final",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "## .  .  #",
                "#    $   #",
                "#     #  #",
                "#   .   .#",
                "# #$###$$#",
                "##     @ #",
                "##########"
            },
            ParMoves: 36,
            ParPushes: 13,
            VerifiedSolution: "UDRUULLLUURRRDLDDDLLLLUUUURUR"),
        new LevelDefinition(
            Number: 88,
            Id: "soko-088",
            Name: "Dársena Angosto",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 4,
            AsciiLines: new[]
            {
                "##########",
                "#        #",
                "#   $ $$ #",
                "#   .#.  #",
                "#    .   #",
                "#   #  $ #",
                "#      @.#",
                "##########"
            },
            ParMoves: 35,
            ParPushes: 10,
            VerifiedSolution: "URULLRRUUULDULDULLDRRRDDDLDR"),
        new LevelDefinition(
            Number: 89,
            Id: "soko-089",
            Name: "Archivo Lateral",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "#       #",
                "#  # #$ #",
                "#  . $. #",
                "#$###   #",
                "#+$ .  ##",
                "#########"
            },
            ParMoves: 37,
            ParPushes: 12,
            VerifiedSolution: "RRLLUURUULDDDURRRRDRRULLLUURRD"),
        new LevelDefinition(
            Number: 90,
            Id: "soko-090",
            Name: "Planta Limpio",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "########",
                "#     .#",
                "#    # #",
                "# #  # #",
                "# $@$  #",
                "# $#.$ #",
                "#..    #",
                "########"
            },
            ParMoves: 36,
            ParPushes: 10,
            VerifiedSolution: "RRLDDRRUUUUDDDLULLLDURUULLDDD"),
        new LevelDefinition(
            Number: 91,
            Id: "soko-091",
            Name: "Muelle Este",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "#  +    #",
                "# #$#$$ #",
                "# #   . #",
                "#  .$ . #",
                "#. $  # #",
                "#       #",
                "#########"
            },
            ParMoves: 31,
            ParPushes: 10,
            VerifiedSolution: "RRDURDLDDLDLLDRRRULURULLU"),
        new LevelDefinition(
            Number: 92,
            Id: "soko-092",
            Name: "Pasillo Rápido",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "#       #",
                "#   # $$#",
                "#  . $ .#",
                "#    # .#",
                "# $### .#",
                "##@$.   #",
                "#########"
            },
            ParMoves: 48,
            ParPushes: 12,
            VerifiedSolution: "UULURDDDRLUURRURUURRDDDUUULLDRURDDULLDR"),
        new LevelDefinition(
            Number: 93,
            Id: "soko-093",
            Name: "Rampa Gemelo",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "########",
                "#      #",
                "# $#.$ #",
                "# .$ $ #",
                "#. .   #",
                "# #  $@#",
                "#     .#",
                "########"
            },
            ParMoves: 41,
            ParPushes: 10,
            VerifiedSolution: "UUULDRDLDLDRUUULLLRRRDLURUULLLDLD"),
        new LevelDefinition(
            Number: 94,
            Id: "soko-094",
            Name: "Pilar Maestro",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "##########",
                "#.  .   ##",
                "# ## $$  #",
                "#.$      #",
                "#      $ #",
                "# $      #",
                "# @.    .#",
                "##########"
            },
            ParMoves: 50,
            ParPushes: 14,
            VerifiedSolution: "LURURDUULRRRUDRDRURDDUUULLLRULLLLRRRDDLU"),
        new LevelDefinition(
            Number: 95,
            Id: "soko-095",
            Name: "Bodega Doble",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "#########",
                "##   @  #",
                "# $  $. #",
                "#. ..   #",
                "# ##  # #",
                "# $ $   #",
                "#       #",
                "#########"
            },
            ParMoves: 33,
            ParPushes: 10,
            VerifiedSolution: "LDRLLULDLDRLDDRDRRUUDLLDLUU"),
        new LevelDefinition(
            Number: 96,
            Id: "soko-096",
            Name: "Esquina Cerrado",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "##########",
                "#        #",
                "# $  .   #",
                "# $ ###  #",
                "#   . .  #",
                "#   # $# #",
                "#   @$  .#",
                "##########"
            },
            ParMoves: 31,
            ParPushes: 10,
            VerifiedSolution: "RRRLULULLLLURLURRDURLLDDR"),
        new LevelDefinition(
            Number: 97,
            Id: "soko-097",
            Name: "Cruce Exacto",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "##########",
                "#   .    #",
                "#@$  #.$ #",
                "# .#    .#",
                "#  $ $#  #",
                "#  #     #",
                "#        #",
                "##########"
            },
            ParMoves: 48,
            ParPushes: 10,
            VerifiedSolution: "RRURRRRRDLDLLLUDDLRDRULURDDDLLLUURRRURR"),
        new LevelDefinition(
            Number: 98,
            Id: "soko-098",
            Name: "Corredor Sur",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "########",
                "#     .#",
                "#   @$ #",
                "#   $$ #",
                "# ## . #",
                "#  .   #",
                "# $ .  #",
                "########"
            },
            ParMoves: 33,
            ParPushes: 10,
            VerifiedSolution: "RDRULLDDULLLDDDRRURUURRDDLL"),
        new LevelDefinition(
            Number: 99,
            Id: "soko-099",
            Name: "Patio Bajo",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "##########",
                "#        #",
                "#    ##  #",
                "#   .  #.#",
                "#   # $$ #",
                "#  ##$ $ #",
                "#    +.  #",
                "##########"
            },
            ParMoves: 36,
            ParPushes: 10,
            VerifiedSolution: "LLLUURURRRDDULDRRDRUULLDLURUL"),
        new LevelDefinition(
            Number: 100,
            Id: "soko-100",
            Name: "Sector Exterior",
            Chapter: ChapterId.MaestroAlmacen,
            Difficulty: 5,
            AsciiLines: new[]
            {
                "##########",
                "#. @$  . #",
                "#  $ .$$ #",
                "#.#  #   #",
                "#        #",
                "#  $  #  #",
                "#   .    #",
                "##########"
            },
            ParMoves: 36,
            ParPushes: 12,
            VerifiedSolution: "RDLLULDRRDDDLDRURRURURULULLLL")
    };
}
