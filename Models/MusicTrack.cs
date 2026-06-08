namespace MusicQuest.Models
{
    public class MusicTrack
    {
        public string TrackKey { get; set; } = string.Empty;
        public string Source { get; set; } = TrackSources.ServerLibrary;
        public string Folder { get; set; } = "Root";
        public string FileName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Album { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public TimeSpan Duration { get; set; }
        public string AlbumArt { get; set; } = "/covers/default-cover.png";
        public bool IsAvailable { get; set; } = true;
    }

    public static class TrackSources
    {
        public const string ServerLibrary = "server-library";
        public const string LocalLibrary = "local-library";
    }
}
