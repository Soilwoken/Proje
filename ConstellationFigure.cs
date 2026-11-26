using System.Windows;
using System.Windows.Media;

namespace Nyx;

internal sealed partial record ConstellationFigure(
    string Caption, Point[] Stars, (int From, int To)[] Edges, Geometry Illustration)
{
    // Simplified bright-star figures based on IAU/Sky & Telescope charts.
    // Illustration paths are drawn in the same coordinates as their stars.
    public static readonly ConstellationFigure[] Figures =
    [
        new("Orion · The Hunter",
            // Betelgeuse, Bellatrix, Mintaka, Alnilam, Alnitak, Rigel, Saiph
            [new(66, 24), new(35, 29), new(45, 49), new(50, 52),
             new(55, 55), new(32, 80), new(59, 83)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (0, 4), (2, 5), (4, 6)],
            Art("""
                M 49,23 C 44,21 43,16 46,12 C 49,8 55,10 56,14
                L 56,19 53,22 54,25 Q 61,23 66,24
                Q 70,23 74,19 L 79,10 82,12 79,24 Q 75,31 66,33
                L 59,53 Q 63,58 62,67 L 59,82 65,87 Q 63,90 55,87
                L 53,82 54,68 50,59 L 43,66 34,81 37,84 Q 33,88 25,85
                L 28,80 34,64 43,50 38,34 Q 32,37 28,34 L 20,29
                19,48 16,48 16,26 21,24 32,29 Q 40,25 49,23 Z
                M 43,47 L 59,51 M 43,51 L 58,55
                M 49,54 L 43,72 45,78 49,73 53,57
                M 17,14 Q 1,30 17,51 M 17,14 L 17,51
                """)),
        new("Cygnus · The Swan",
            // Deneb, Sadr, Delta Cygni, Epsilon Cygni, Albireo
            [new(69, 23), new(53, 42), new(36, 29), new(64, 65), new(28, 75)],
            [(0, 1), (1, 2), (1, 3), (1, 4)],
            Art("""
                M 69,23 Q 62,25 55,35 Q 46,34 36,29 Q 26,19 9,17
                L 16,24 14,25 21,31 19,32 27,38 25,39 33,44
                Q 38,46 44,46 Q 41,55 33,61 C 26,65 21,69 24,74
                Q 25,77 28,75 L 34,77 32,74 Q 27,71 30,69 Q 42,64 50,56
                Q 54,61 64,65 L 84,74 80,68 85,69 80,63 88,64 82,57
                Q 73,54 60,46 Q 67,38 69,23 Z
                M 17,24 Q 35,36 47,42 M 27,37 Q 38,43 45,44
                M 57,48 Q 67,60 80,68 M 61,49 Q 69,55 79,60
                """)),
        new("Lyra · The Lyre",
            // Vega, Zeta Lyrae, Delta Lyrae, Sulafat, Sheliak
            [new(29, 19), new(40, 35), new(67, 40), new(73, 74), new(47, 69)],
            [(0, 1), (1, 2), (2, 3), (3, 4), (4, 1)],
            Art("""
                M 16,14 Q 32,12 43,24 Q 55,35 71,33 Q 78,31 81,35
                Q 85,41 78,45 Q 75,47 72,43 Q 81,59 78,72
                Q 77,85 61,88 Q 44,90 36,77 Q 29,67 33,49 Q 35,37 24,28
                Q 16,26 13,21 Q 10,17 16,14 Z
                M 32,24 Q 48,33 71,39
                M 40,33 L 46,72 M 45,36 L 51,74 M 51,37 L 56,75
                M 57,39 L 61,76 M 63,40 L 66,76 M 68,41 L 70,76
                M 44,71 Q 57,78 73,75
                """)),
        .. CreateAdditionalFigures()
    ];

    private static Geometry Art(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}
