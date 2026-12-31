// DesktopBunny: every text shown to the user. French when Windows is in French, English everywhere else.
using System.Globalization;

namespace DesktopBunny
{
    internal static class Texts
    {
        public static bool French = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";

        static string Pick(string english, string french) { return French ? french : english; }

        public static string Size { get { return Pick("Size", "Taille"); } }
        public static string Small { get { return Pick("Small", "Petit"); } }
        public static string Medium { get { return Pick("Medium", "Moyen"); } }
        public static string Large { get { return Pick("Large", "Grand"); } }
        public static string Pause { get { return Pick("Pause (the bunny stays put)", "Pause (le lapin reste assis)"); } }
        public static string StartWithWindows { get { return Pick("Start with Windows", "Lancer avec Windows"); } }
        public static string Quit { get { return Pick("Quit", "Quitter"); } }
        public static string TrayTip { get { return Pick("DesktopBunny (right-click for the menu)", "DesktopBunny (clic droit pour le menu)"); } }
        public static string StartupDenied { get { return Pick("Windows refused to change the Startup folder.", "Windows a refusé de modifier le dossier Démarrage."); } }
        public static string DisplayFailed { get { return Pick("The bunny can no longer be displayed and will close.", "Le lapin n'arrive plus à s'afficher et va se fermer."); } }
    }
}
