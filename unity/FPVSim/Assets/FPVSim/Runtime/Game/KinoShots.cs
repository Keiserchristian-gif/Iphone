namespace FPVSim.Game
{
    /// <summary>
    /// The camera shots of the short film "FPV KOBLENZ" (docs/film/STORYBOARD.md) as data, in the text format of Core/KinoPath.cs.
    /// Coordinates are the game's world in metres: x east, z north, y up; the Deutsches Eck lies near (0, 0), the monument at
    /// (-55.5, -56), the Altstadt to the south-west, the Festung Ehrenbreitstein east of the Rhine. With "agl 1" the y of a key
    /// is the height above the terrain (not above roofs or trees). Times are seconds of the clip proper; the renderer adds
    /// 0.5 s of handle before and after and carries the path on in a straight line there.
    /// </summary>
    public static class KinoShots
    {
        public const string Text = @"
# ---- S01: the meadow in the morning, the whoop stands in the grass, props spin up, it lifts off a little -------------
shot S01_wiese
note Testwiese im Morgenlicht, Whoop im Gras, Propeller laufen an
dur 5.5 ; scene wiese ; ease 0.5 ; sub 8 ; dof 2.0 ; shake 0.05 0.002
opt sun 16 -40 1.5 1.0 0.80 0.58
opt drone meteor75pro 0 4 0
opt spin 2.0 3.4 26000
opt lift 4.2 5.6 0.35
key 0.0  -1.4 0.30 -0.6   look 0 0.06 4.0   fov 70
key 2.8  -0.55 0.20 1.9   look 0 0.05 4.0   fov 60
key 5.5  -0.35 0.28 2.9   look 0 0.25 4.2   fov 55
end
";
    }
}
