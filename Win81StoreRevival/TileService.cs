using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Win81StoreRevival.Services
{
    public static class TileService
    {
        // Update tile when app launches
        public static void UpdateOnLaunch()
        {
            try
            {
                var tileUpdater = TileUpdateManager.CreateTileUpdaterForApplication();

                // Create tile XML
                var tileXml = CreateLiveTileXml();

                // Create notification
                var notification = new TileNotification(tileXml)
                {
                    ExpirationTime = DateTimeOffset.Now.AddDays(1)
                };

                // Update tile
                tileUpdater.Update(notification);

                Debug.WriteLine("Live Tile updated on launch");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"TileService Error: {ex.Message}");
            }
        }

        // Create XML for Live Tile
        private static XmlDocument CreateLiveTileXml()
        {
            // Wide tile (310x150)
            var tileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);

            // Set text for wide tile
            var tileTextAttributes = tileXml.GetElementsByTagName("text");
            tileTextAttributes[0].AppendChild(tileXml.CreateTextNode("8Store"));
            tileTextAttributes[1].AppendChild(tileXml.CreateTextNode($"Updated: {DateTime.Now:hh:mm tt}"));

            // Medium tile (150x150)
            var squareTileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text04);
            var squareTileTextAttributes = squareTileXml.GetElementsByTagName("text");
            squareTileTextAttributes[0].AppendChild(squareTileXml.CreateTextNode("8Store"));
            squareTileTextAttributes[1].AppendChild(squareTileXml.CreateTextNode(DateTime.Now.ToString("MMM d")));

            // Combine both templates
            var node = tileXml.ImportNode(squareTileXml.GetElementsByTagName("binding").Item(0), true);
            tileXml.GetElementsByTagName("visual").Item(0).AppendChild(node);

            // Large tile (310x310) - optional
            var largeTileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare310x310Text09);
            var largeTileTextAttributes = largeTileXml.GetElementsByTagName("text");
            largeTileTextAttributes[0].AppendChild(largeTileXml.CreateTextNode("8Store"));
            largeTileTextAttributes[1].AppendChild(largeTileXml.CreateTextNode("Windows 8.1 Store"));
            largeTileTextAttributes[2].AppendChild(largeTileXml.CreateTextNode("Classic Apps"));
            largeTileTextAttributes[3].AppendChild(largeTileXml.CreateTextNode($"Updated: {DateTime.Now:g}"));

            // Add large tile to visual
            var largeNode = tileXml.ImportNode(largeTileXml.GetElementsByTagName("binding").Item(0), true);
            tileXml.GetElementsByTagName("visual").Item(0).AppendChild(largeNode);

            return tileXml;
        }

        // Update badge with app count
        public static void UpdateBadge(int count)
        {
            try
            {
                var badgeXml = BadgeUpdateManager.GetTemplateContent(BadgeTemplateType.BadgeNumber);
                var badgeAttributes = badgeXml.GetElementsByTagName("badge");
                var element = (XmlElement)badgeAttributes[0];
                element.SetAttribute("value", count.ToString());

                var badgeNotification = new BadgeNotification(badgeXml);
                BadgeUpdateManager.CreateBadgeUpdaterForApplication().Update(badgeNotification);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Badge update error: {ex.Message}");
            }
        }

        // Clear tile notifications
        public static void Clear()
        {
            TileUpdateManager.CreateTileUpdaterForApplication().Clear();
            BadgeUpdateManager.CreateBadgeUpdaterForApplication().Clear();
        }
    }
}