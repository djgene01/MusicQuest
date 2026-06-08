namespace MusicQuest.Models
{
    public class PlayerStorageState
    {
        public List<string> PlaylistTrackKeys { get; set; } = new();
        public string PlaybackSource { get; set; } = PlaybackSources.Library;
        public string LibrarySource { get; set; } = LibrarySources.Server;
        public string Skin { get; set; } = UiSkins.Terminal;
        public string ModernShade { get; set; } = ModernShades.Purple;
        public string ClassicPanelView { get; set; } = ClassicPanelViews.Library;
        public ClassicDesktopLayoutState ClassicDesktopLayout { get; set; } = new();
        public int Volume { get; set; } = 70;
        public bool IsShuffling { get; set; }
        public bool IsRepeating { get; set; }
        public VisualizerPreferences Visualizer { get; set; } = new();
        public EqualizerPreferences Equalizer { get; set; } = new();
        public LocalLibraryStorageState LocalLibrary { get; set; } = new();
    }

    public static class PlaybackSources
    {
        public const string Library = "library";
        public const string LocalLibrary = "local-library";
        public const string Playlist = "playlist";
    }

    public static class LibrarySources
    {
        public const string Server = "server";
        public const string Local = "local";
    }

    public static class UiSkins
    {
        public const string Terminal = "terminal";
        public const string Classic = "classic";
    }

    public static class ModernShades
    {
        public const string Red = "red";
        public const string Green = "green";
        public const string Blue = "blue";
        public const string Purple = "purple";
        public const string DarkGrey = "dark-grey";
    }

    public static class ClassicPanelViews
    {
        public const string Library = "library";
        public const string Playlist = "playlist";
        public const string Visuals = "visuals";
    }

    public static class ClassicWindowIds
    {
        public const string Player = "player";
        public const string Equaliser = "equaliser";
        public const string Library = "library";
    }

    public class VisualizerPreferences
    {
        public string Mode { get; set; } = VisualizerModes.Terminal;
        public string Theme { get; set; } = "amber";
        public double Intensity { get; set; } = 0.8;
    }

    public class ClassicDesktopLayoutState
    {
        public List<ClassicWindowState> Windows { get; set; } = new();
    }

    public class ClassicWindowState
    {
        public string WindowId { get; set; } = string.Empty;
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public int ZIndex { get; set; }
    }

    public class EqualizerPreferences
    {
        public List<double> Gains { get; set; } = EqualizerBands.Frequencies.Select(_ => 0d).ToList();
    }

    public static class EqualizerBands
    {
        public static readonly double[] Frequencies = [60d, 170d, 310d, 600d, 1000d, 3000d, 12000d];
    }

    public static class VisualizerModes
    {
        public const string Terminal = "terminal";
        public const string Orbital = "orbital";
        public const string Wave = "wave";
        public const string Pulse = "pulse";
        public const string Milkdrop = "milkdrop";
    }

    public class LocalLibraryStorageState
    {
        public List<LocalLibraryTrackState> Tracks { get; set; } = new();
        public bool HandleRestoreSupported { get; set; }
        public bool HandleRestorePending { get; set; }
        public string FolderName { get; set; } = string.Empty;
    }

    public class LocalLibraryTrackState
    {
        public string TrackKey { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = "Unknown Artist";
        public string Album { get; set; } = "Unknown Album";
        public double DurationSeconds { get; set; }
        public string AlbumArt { get; set; } = "/covers/default-cover.png";
        public bool IsAvailable { get; set; } = true;
    }
}
