using MusicQuest.Models;
using System.Text;
using TagLib;
using IOFile = System.IO.File;

namespace MusicQuest.Services
{
    public class MusicService
    {
        private readonly List<MusicTrack> _tracks = new();
        private readonly IWebHostEnvironment _environment;
        private readonly string _coversPath;

        public MusicService(IWebHostEnvironment environment)
        {
            _environment = environment;
            _coversPath = Path.Combine(_environment.WebRootPath, "covers");
            
            // Ensure covers directory exists
            if (!Directory.Exists(_coversPath))
            {
                Directory.CreateDirectory(_coversPath);
            }
            
            ScanForMusic();
        }

        public IReadOnlyList<MusicTrack> GetTracks()
        {
            return _tracks.AsReadOnly();
        }

        private void ScanForMusic()
        {
            var musicPath = Path.Combine(_environment.WebRootPath, "music");
            
            if (!Directory.Exists(musicPath))
            {
                Directory.CreateDirectory(musicPath);
                return;
            }

            var mp3Files = Directory.GetFiles(musicPath, "*.mp3", SearchOption.AllDirectories);
            
            foreach (var file in mp3Files)
            {
                try
                {
                    var relativePath = Path.GetRelativePath(musicPath, file)
                        .Replace(Path.DirectorySeparatorChar, '/')
                        .Replace(Path.AltDirectorySeparatorChar, '/');
                    var track = ExtractTrackMetadata(file, relativePath);
                    if (track != null)
                    {
                        _tracks.Add(track);
                    }
                }
                catch (Exception ex)
                {
                    // Log error but continue processing other files
                    Console.WriteLine($"Error processing {file}: {ex.Message}");
                }
            }
        }

        private MusicTrack? ExtractTrackMetadata(string filePath, string relativePath)
        {
            var fileName = Path.GetFileName(filePath);
            var fileNameWithoutExt = Path.GetFileNameWithoutExtension(filePath);
            var folder = GetFolderFromRelativePath(relativePath);
            
            var track = new MusicTrack
            {
                TrackKey = BuildServerTrackKey(relativePath),
                Source = TrackSources.ServerLibrary,
                Folder = folder,
                FileName = fileName,
                FilePath = BuildMusicWebPath(relativePath)
            };

            try
            {
                // Use TagLib to read metadata
                using (var tagFile = global::TagLib.File.Create(filePath))
                {
                    // Get title
                    if (!string.IsNullOrWhiteSpace(tagFile.Tag.Title))
                    {
                        track.Title = tagFile.Tag.Title;
                    }
                    else
                    {
                        track.Title = fileNameWithoutExt.Replace("_", " ").Replace("-", " ");
                    }

                    // Get artist
                    if (tagFile.Tag.Performers != null && tagFile.Tag.Performers.Length > 0 && !string.IsNullOrWhiteSpace(tagFile.Tag.Performers[0]))
                    {
                        track.Artist = string.Join(", ", tagFile.Tag.Performers);
                    }
                    else if (!string.IsNullOrWhiteSpace(tagFile.Tag.FirstPerformer))
                    {
                        track.Artist = tagFile.Tag.FirstPerformer;
                    }
                    else
                    {
                        track.Artist = "Unknown Artist";
                    }

                    // Get album
                    if (!string.IsNullOrWhiteSpace(tagFile.Tag.Album))
                    {
                        track.Album = tagFile.Tag.Album;
                    }
                    else
                    {
                        track.Album = "Unknown Album";
                    }

                    // Get duration
                    track.Duration = TimeSpan.FromSeconds(tagFile.Properties.Duration.TotalSeconds);

                    // Extract album art
                    var albumArtPath = ExtractAlbumArt(tagFile, fileNameWithoutExt);
                    if (!string.IsNullOrEmpty(albumArtPath))
                    {
                        track.AlbumArt = albumArtPath;
                    }
                    else
                    {
                        track.AlbumArt = "/covers/default-cover.png";
                    }
                }
            }
            catch
            {
                // Fallback if TagLib fails
                track.Title = fileNameWithoutExt.Replace("_", " ").Replace("-", " ");
                track.Artist = "Unknown Artist";
                track.AlbumArt = "/covers/default-cover.png";
            }

            return track;
        }

        private string? ExtractAlbumArt(global::TagLib.File tagFile, string fileNameBase)
        {
            try
            {
                // Check for embedded pictures
                if (tagFile.Tag.Pictures != null && tagFile.Tag.Pictures.Length > 0)
                {
                    var picture = tagFile.Tag.Pictures[0];
                    var mimeType = picture.MimeType ?? "image/jpeg";
                    var extension = GetExtensionFromMimeType(mimeType);
                    
                    // Create a safe filename for the cover
                    var safeFileName = $"{SanitizeFileName(fileNameBase)}_cover{extension}";
                    var coverPath = Path.Combine(_coversPath, safeFileName);
                    var coverWebPath = $"/covers/{System.Web.HttpUtility.UrlEncode(safeFileName).Replace("+", "%20")}";
                    
                    // Only save if not already exists
                    if (!IOFile.Exists(coverPath))
                    {
                        IOFile.WriteAllBytes(coverPath, picture.Data.Data);
                    }
                    
                    return coverWebPath;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error extracting album art: {ex.Message}");
            }

            return null;
        }

        private string GetExtensionFromMimeType(string mimeType)
        {
            return mimeType.ToLower() switch
            {
                "image/png" => ".png",
                "image/gif" => ".gif",
                "image/bmp" => ".bmp",
                "image/webp" => ".webp",
                _ => ".jpg"
            };
        }

        private string SanitizeFileName(string fileName)
        {
            // Remove invalid characters and limit length
            var invalidChars = Path.GetInvalidFileNameChars();
            var safe = new string(fileName.Where(c => !invalidChars.Contains(c)).ToArray());
            if (safe.Length > 50)
            {
                safe = safe.Substring(0, 50);
            }
            return safe;
        }

        private static string BuildServerTrackKey(string relativePath)
        {
            var normalized = relativePath
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/')
                .Trim('/')
                .ToLowerInvariant();
            return $"server:{normalized}";
        }

        private static string GetFolderFromRelativePath(string relativePath)
        {
            var normalized = relativePath
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/');
            var lastSlash = normalized.LastIndexOf('/');
            if (lastSlash < 0)
            {
                return "Root";
            }

            return normalized[..lastSlash];
        }

        private static string BuildMusicWebPath(string relativePath)
        {
            var normalized = relativePath
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/')
                .Trim('/');
            var encodedSegments = normalized
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(segment => System.Web.HttpUtility.UrlEncode(segment).Replace("+", "%20"));
            return $"/music/{string.Join('/', encodedSegments)}";
        }

        public static string BuildLegacyTrackKey(string fileName)
        {
            var builder = new StringBuilder(fileName.Length);
            foreach (var character in fileName.ToLowerInvariant())
            {
                builder.Append(char.IsLetterOrDigit(character) ? character : '-');
            }

            return builder.ToString().Trim('-');
        }

        public void RefreshTracks()
        {
            _tracks.Clear();
            ScanForMusic();
        }
    }
}
