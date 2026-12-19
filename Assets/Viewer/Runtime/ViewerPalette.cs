using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// One meaning per color: the robot blue; its panel orange, also the robot's mark on the minimap; workers vermilion;
    /// obstacles the robot's map lacks, and lidar points on any of the scenario's obstacles, yellow; the site gray; the route
    /// dark gray; the medium planner's plan green; the MPC's sky blue; a hold reddish purple.
    /// </summary>
    public static class ViewerPalette
    {
        public static readonly Color Robot = Hex(0x0072B2);
        public static readonly Color Payload = Hex(0xE69F00);
        public static readonly Color Worker = Hex(0xD55E00);
        public static readonly Color Unmapped = Hex(0xF0E442);
        public static readonly Color Medium = Hex(0x009E73);
        public static readonly Color Mpc = Hex(0x56B4E9);
        public static readonly Color Safety = Hex(0xCC79A7);
        public static readonly Color Route = new Color(0.2f, 0.2f, 0.2f);
        public static readonly Color Map = new Color(0.55f, 0.55f, 0.55f);
        /// <summary>The color with another alpha.</summary>
        public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
