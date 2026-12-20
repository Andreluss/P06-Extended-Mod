using UnityEngine;

namespace P06X
{
    public struct XUIConfig
    {
        // The canvas is 1280 x 720 units, whatever the resolution of the game
        public static Vector2 menu_pos = new Vector2(20f, 20f);
        public static Vector2 menu_size = new Vector2(400f, 620f);

        public static Vector2 help_size = new Vector2(430f, 620f);

        public static float header_height = 46f;
        public static float item_height = 30f;
        public static float title_item_height = 34f;

        public static float section_spacing = 2f;
        public static float menu_spacing = 6f;
        public static int menu_padding = 10;
        public static float scrollbar_width = 6f;

        /// <summary>How much of a row belongs to its name, the rest is for the switch or the number.</summary>
        public static float label_share = 0.62f;

        public static float item_width => menu_size.x - 2 * menu_padding - scrollbar_width;
    }
}
