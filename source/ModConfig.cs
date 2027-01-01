using BepInEx.Configuration;

namespace CustomItems
{
    internal static class ModConfig
    {
        public static ConfigEntry<bool> ShowSurfacesInInterior;
        public static ConfigEntry<bool> ShowDecorInFurniture;
        public static ConfigEntry<bool> ShowCapsulesInGacha;
        public static ConfigEntry<bool> MergeItemsInBaseTabs;
        public static ConfigEntry<bool> ShowCustomTab;

        public static void Bind(ConfigFile file)
        {
            ShowSurfacesInInterior = file.Bind("General", "ShowSurfacesInInterior", true,
                "Show custom walls and floors in the Interior app, instead of in the Custom tab's Floors and walls page.");
            ShowDecorInFurniture = file.Bind("General", "ShowDecorInFurniture", true,
                "Show custom decorations in Furniture > Decoration. Adds Vanilla and Custom checkboxes at the top of the list.");
            ShowCapsulesInGacha = file.Bind("General", "ShowCapsulesInGacha", true,
                "Show custom capsule toy series in the Gacha app. Adds Vanilla and Custom checkboxes at the top of the list.");
            MergeItemsInBaseTabs = file.Bind("General", "MergeItemsInBaseTabs", true,
                "Show custom goods and cards in the four base game manufacturer tabs, sorted by type and rating.");
            ShowCustomTab = file.Bind("General", "ShowCustomTab", true,
                "Show the Custom tab next to the base game manufacturers, with all custom goods in one place.");
        }
    }
}
