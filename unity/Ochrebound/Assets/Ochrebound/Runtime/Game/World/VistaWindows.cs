namespace Ochrebound.Game.World
{
    /// <summary>
    /// The town's lit windows in the High Parapet vista, read off the painting itself (10 Dec 2026). The first list
    /// (night_vista_windows.json, 55 windows) missed: five of its lights hung in the sky through the painting's cut-out
    /// skyline and about twenty more sat on blank plaster, roof tiles or cypresses, so from the parapet the lights did not
    /// match the houses. This list was picked window by window: dark openings found in the painting, every one checked by
    /// eye at full size, doors and arches added by hand where the painting has them, and every centre on an opaque
    /// pixel of the painting (EditMode: VistaWindowTests). Because the lights are children of the painting, positioned in
    /// its own pixels, they stay on their windows whatever the camera does.
    /// Units are the painting's pixels (the 7923 x 1781 painting, x from the left, y from the top): Panes are window
    /// centres and sizes (x, y, w, h); Haze is the warm air over each lit cluster of houses (centre and extent).
    /// NightOfTheBasin builds the lights from this table when the scene starts.
    /// </summary>
    public static class VistaWindows
    {
        public const int PaintW = 7923, PaintH = 1781;

        /// <summary>Below this width (painting pixels) a window counts as far: its light is a little fainter.</summary>
        public const int FarBelow = 14;

        /// <summary>The smallest lit pane drawn (painting pixels), so a far window still reads as a point of light.</summary>
        public const int MinW = 8, MinH = 12;

        public static readonly short[] Panes =
        {
            314, 96, 5, 10,   320, 146, 12, 37,   406, 568, 140, 230,   716, 148, 7, 21,
            762, 148, 11, 28,   920, 862, 52, 102,   1330, 940, 44, 72,   1452, 514, 17, 40,
            1534, 374, 13, 15,   1594, 379, 9, 10,   1622, 377, 6, 14,   2436, 678, 17, 42,
            2450, 410, 5, 9,   2536, 526, 17, 34,   2568, 566, 18, 42,   2598, 498, 5, 11,
            2622, 535, 22, 40,   2712, 590, 13, 31,   3530, 360, 5, 8,   3609, 594, 5, 14,
            3615, 727, 14, 38,   3662, 727, 15, 36,   3760, 694, 17, 46,   3788, 522, 5, 11,
            3850, 520, 5, 11,   3867, 521, 6, 14,   3885, 520, 5, 14,   3902, 523, 5, 14,
            4022, 362, 5, 9,   4399, 368, 6, 10,   4572, 382, 5, 10,   4585, 622, 5, 9,
            4592, 354, 7, 8,   4594, 378, 7, 11,   4610, 625, 11, 28,   4629, 554, 6, 18,
            4629, 922, 20, 41,   4649, 750, 16, 17,   4668, 744, 10, 16,   4700, 817, 11, 14,
            4721, 899, 16, 24,   4805, 886, 28, 64,   4840, 676, 5, 14,   4852, 838, 13, 27,
            4860, 686, 8, 12,   4884, 676, 9, 11,   4928, 686, 9, 11,   4940, 853, 20, 48,
            4952, 664, 10, 13,   4970, 853, 22, 48,   5000, 744, 19, 35,   5022, 596, 7, 30,
            5023, 444, 6, 10,   5049, 443, 6, 14,   5069, 595, 8, 26,   5078, 760, 11, 15,
            5080, 444, 9, 17,   5104, 444, 8, 15,   5126, 445, 7, 16,   5146, 445, 7, 14,
            5881, 522, 5, 9,   5924, 525, 7, 10,   6010, 560, 17, 30,   6016, 677, 27, 74,
            6166, 470, 6, 8,   6282, 473, 20, 66,   6404, 470, 32, 68,   6503, 732, 32, 71,
            6522, 475, 26, 68,   6960, 563, 7, 12,   6967, 433, 5, 12,   7006, 566, 9, 15,
            7010, 482, 15, 40,   7046, 574, 5, 11,   7214, 284, 5, 14,   7236, 568, 7, 15,
            7275, 568, 8, 17,   7276, 278, 8, 22,   7344, 505, 22, 44,   7412, 484, 5, 9,
            7432, 374, 9, 14,   7448, 507, 21, 42,   7482, 373, 9, 12,   7498, 371, 5, 12,
            7515, 372, 5, 11,   7556, 475, 11, 20,   7574, 431, 11, 20,
        };

        public static readonly short[] Haze =
        {
            1537, 444, 410, 310,
            2574, 544, 516, 438,
            3816, 544, 653, 535,
            4496, 368, 435, 198,
            4866, 682, 801, 649,
            6202, 574, 881, 377,
            7267, 426, 854, 466,
        };

        public static int Count => Panes.Length / 4;
    }
}
