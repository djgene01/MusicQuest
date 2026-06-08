using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MusicQuest.Models;
using MusicQuest.Services;

namespace MusicQuest.Components.Pages;

public partial class Home : IDisposable
{
    private const string AllServerFolders = "All";
    private const string RootServerFolder = "Root";

    [Inject] private MusicService MusicService { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private readonly Random random = new();
    private readonly List<(string Value, string Label)> visualizerModes =
    [
        (VisualizerModes.Terminal, "Terminal"),
        (VisualizerModes.Orbital, "Orbital"),
        (VisualizerModes.Wave, "Wave"),
        (VisualizerModes.Pulse, "Pulse"),
        (VisualizerModes.Milkdrop, "Milkdrop")
    ];
    private readonly List<(string Value, string Label)> visualizerThemes =
    [
        ("amber", "Amber"),
        ("cyan", "Cyan"),
        ("matrix", "Matrix")
    ];
    private readonly List<(string Value, string Label)> skins =
    [
        (UiSkins.Terminal, "Modern"),
        (UiSkins.Classic, "Classic")
    ];
    private readonly List<(string Value, string Label)> modernShades =
    [
        (ModernShades.Red, "Red"),
        (ModernShades.Green, "Green"),
        (ModernShades.Blue, "Blue"),
        (ModernShades.Purple, "Purple"),
        (ModernShades.DarkGrey, "Dark Grey")
    ];
    private readonly List<(double Frequency, string Label)> equalizerBands = new()
    {
        (60d, "60"),
        (170d, "170"),
        (310d, "310"),
        (600d, "600"),
        (1000d, "1K"),
        (3000d, "3K"),
        (12000d, "12K")
    };

    private List<MusicTrack> serverTracks = [];
    private List<MusicTrack> localTracks = [];
    private List<MusicTrack> playlist = [];
    private Dictionary<string, MusicTrack> trackLookup = [];
    private MusicTrack? currentTrack;
    private string playbackSource = PlaybackSources.Library;
    private string currentLibrarySource = LibrarySources.Server;
    private int currentTrackIndex;
    private bool isPlaying;
    private bool isShuffling;
    private bool isRepeating;
    private bool isClientReady;
    private double currentTime;
    private double duration;
    private string currentSkin = UiSkins.Terminal;
    private string currentModernShade = ModernShades.Purple;
    private string classicPanelView = ClassicPanelViews.Library;
    private ClassicDesktopLayoutState classicDesktopLayout = BuildDefaultClassicDesktopLayout();
    private string? currentVisualizerHost;
    private int? draggedPlaylistIndex;
    private string milkdropPresetName = "Starter Pack";
    private string localFolderName = string.Empty;
    private string selectedServerFolder = AllServerFolders;
    private string localLibraryMessage = "CHOOSE A LOCAL FOLDER TO LOAD MP3 FILES";
    private bool canRestoreLocalLibrary;
    private bool localLibraryRestorePending;
    private bool classicControlsExpanded;
    private bool classicDesktopInitialized;
    private bool modernEqualizerOpen;
    private int volume = 70;
    private VisualizerPreferences visualizer = new();
    private List<double> equalizerGains = EqualizerBands.Frequencies.Select(_ => 0d).ToList();
    private EqualizerDebugState equalizerDebug = new();
    private DotNetObjectReference<Home>? dotNetRef;
    private ElementReference audioRef;
    private ElementReference classicDesktopRef;
    private ElementReference terminalCanvasRef;
    private ElementReference terminalMilkdropCanvasRef;
    private ElementReference classicCanvasRef;
    private ElementReference classicMilkdropCanvasRef;
    private ElementReference classicVisualsCanvasRef;
    private ElementReference classicVisualsMilkdropCanvasRef;
    private ElementReference progressBarRef;

    protected override void OnInitialized()
    {
        LoadTracks();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            var savedState = await JS.InvokeAsync<PlayerStorageState?>("loadPlayerState");
            ApplySavedState(savedState);

            isClientReady = true;
            dotNetRef = DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("registerLocalLibraryPickerCallback", dotNetRef);

            var localLibraryState = await JS.InvokeAsync<LocalLibraryRestoreResult>("restoreLocalLibrary");
            ApplyRestoredLocalLibrary(localLibraryState);

            equalizerDebug = await JS.InvokeAsync<EqualizerDebugState>("initializeAudioEngine", audioRef);
            await ApplyVisualizerConfigAsync();
            await ApplyEqualizerStateAsync();
            await JS.InvokeVoidAsync("setVolume", audioRef, volume / 100.0);
            await SaveStateAsync();
            await InvokeAsync(StateHasChanged);
        }

        await SyncVisualizerHostAsync();
        await EnsureClassicDesktopAsync();
    }

    private void LoadTracks()
    {
        serverTracks = MusicService.GetTracks().ToList();
        NormalizeSelectedServerFolder();
        RebuildTrackLookup();
    }

    private void ApplySavedState(PlayerStorageState? state)
    {
        if (state is null)
        {
            return;
        }

        volume = Math.Clamp(state.Volume, 0, 100);
        isShuffling = state.IsShuffling;
        isRepeating = state.IsRepeating;
        playbackSource = state.PlaybackSource switch
        {
            PlaybackSources.Playlist => PlaybackSources.Playlist,
            PlaybackSources.LocalLibrary => PlaybackSources.LocalLibrary,
            _ => PlaybackSources.Library
        };
        currentLibrarySource = state.LibrarySource == LibrarySources.Local ? LibrarySources.Local : LibrarySources.Server;
        currentSkin = state.Skin == UiSkins.Classic ? UiSkins.Classic : UiSkins.Terminal;
        currentModernShade = modernShades.Any(shade => shade.Value == state.ModernShade) ? state.ModernShade : ModernShades.Purple;
        classicPanelView = state.ClassicPanelView switch
        {
            ClassicPanelViews.Playlist => ClassicPanelViews.Playlist,
            ClassicPanelViews.Visuals => ClassicPanelViews.Visuals,
            _ => ClassicPanelViews.Library
        };
        classicDesktopLayout = NormalizeClassicDesktopLayout(state.ClassicDesktopLayout);
        visualizer = state.Visualizer ?? new VisualizerPreferences();
        equalizerGains = NormalizeEqualizerGains(state.Equalizer?.Gains);
        visualizer.Mode = visualizerModes.Any(mode => mode.Value == visualizer.Mode) ? visualizer.Mode : VisualizerModes.Terminal;
        visualizer.Theme = visualizerThemes.Any(theme => theme.Value == visualizer.Theme) ? visualizer.Theme : "amber";
        visualizer.Intensity = Math.Clamp(visualizer.Intensity, 0.3, 1.5);
        ApplyStoredLocalLibraryState(state.LocalLibrary);
        playlist = BuildPlaylistFromKeys(state.PlaylistTrackKeys);

        if (playbackSource == PlaybackSources.Playlist && playlist.Count == 0)
        {
            playbackSource = PlaybackSources.Library;
        }

        if (playbackSource == PlaybackSources.LocalLibrary && localTracks.Count == 0)
        {
            playbackSource = PlaybackSources.Library;
        }
    }

    private List<MusicTrack> BuildPlaylistFromKeys(IEnumerable<string>? trackKeys)
    {
        var orderedTracks = new List<MusicTrack>();
        if (trackKeys is null)
        {
            return orderedTracks;
        }

        var legacyServerLookup = BuildLegacyServerTrackLookup();
        foreach (var trackKey in trackKeys)
        {
            if (trackLookup.TryGetValue(trackKey, out var track))
            {
                orderedTracks.Add(track);
                continue;
            }

            if (legacyServerLookup.TryGetValue(trackKey, out var legacyTrack))
            {
                orderedTracks.Add(legacyTrack);
            }
        }

        return orderedTracks;
    }

    private Dictionary<string, MusicTrack> BuildLegacyServerTrackLookup()
    {
        return serverTracks
            .GroupBy(track => MusicService.BuildLegacyTrackKey(track.FileName))
            .ToDictionary(group => group.Key, group => group.First());
    }

    private void RebuildTrackLookup()
    {
        trackLookup = serverTracks
            .Concat(localTracks)
            .GroupBy(track => track.TrackKey)
            .ToDictionary(group => group.Key, group => group.Last());
    }

    private void ApplyStoredLocalLibraryState(LocalLibraryStorageState? state)
    {
        localTracks = BuildLocalTracks(state?.Tracks);
        localFolderName = state?.FolderName ?? string.Empty;
        canRestoreLocalLibrary = state?.HandleRestoreSupported ?? false;
        localLibraryRestorePending = state?.HandleRestorePending ?? false;

        if (localTracks.Count > 0)
        {
            foreach (var track in localTracks)
            {
                track.FilePath = string.Empty;
                track.IsAvailable = false;
            }
        }

        localLibraryMessage = localTracks.Count > 0
            ? "RE-PICK THE LOCAL FOLDER TO RESTORE ACCESS"
            : localLibraryRestorePending
                ? "RESTORING LOCAL FOLDER ACCESS"
                : "CHOOSE A LOCAL FOLDER TO LOAD MP3 FILES";
        RebuildTrackLookup();
    }

    private void ApplyRestoredLocalLibrary(LocalLibraryRestoreResult? state)
    {
        if (state is null)
        {
            return;
        }

        localTracks = BuildLocalTracks(state.Tracks);
        localFolderName = state.FolderName ?? string.Empty;
        canRestoreLocalLibrary = state.HandleRestoreSupported;
        localLibraryRestorePending = state.HandleRestorePending;
        localLibraryMessage = state.Message ?? localLibraryMessage;
        RebuildTrackLookup();
        playlist = BuildPlaylistFromKeys(playlist.Select(track => track.TrackKey).ToList());

        if (playbackSource == PlaybackSources.LocalLibrary && localTracks.Count == 0)
        {
            playbackSource = PlaybackSources.Library;
        }
    }

    private static List<MusicTrack> BuildLocalTracks(IEnumerable<LocalLibraryTrackState>? states)
    {
        var tracks = new List<MusicTrack>();
        if (states is null)
        {
            return tracks;
        }

        foreach (var state in states)
        {
            tracks.Add(new MusicTrack
            {
                TrackKey = state.TrackKey,
                Source = TrackSources.LocalLibrary,
                FileName = state.FileName,
                Title = state.Title,
                Artist = state.Artist,
                Album = state.Album,
                FilePath = state.FilePath,
                Duration = TimeSpan.FromSeconds(Math.Max(0, state.DurationSeconds)),
                AlbumArt = string.IsNullOrWhiteSpace(state.AlbumArt) ? "/covers/default-cover.png" : state.AlbumArt,
                IsAvailable = state.IsAvailable
            });
        }

        return tracks;
    }

    private async Task PlayTrack(int index, string source)
    {
        var sourceTracks = GetTrackList(source);
        if (index < 0 || index >= sourceTracks.Count)
        {
            return;
        }

        playbackSource = source;
        currentTrackIndex = index;
        currentTrack = sourceTracks[index];
        if (!currentTrack.IsAvailable || string.IsNullOrWhiteSpace(currentTrack.FilePath))
        {
            isPlaying = false;
            await SaveStateAsync();
            return;
        }

        currentLibrarySource = currentTrack.Source == TrackSources.LocalLibrary ? LibrarySources.Local : LibrarySources.Server;
        currentTime = 0;

        equalizerDebug = await JS.InvokeAsync<EqualizerDebugState>("loadAndPlayAudio", audioRef, currentTrack.FilePath, volume / 100.0);
        isPlaying = true;
        await SaveStateAsync();
    }

    private async Task TogglePlay()
    {
        if (currentTrack is null)
        {
            var preferredSource = playlist.Count > 0
                ? PlaybackSources.Playlist
                : GetSelectedLibraryPlaybackSource();

            if (GetTrackList(preferredSource).Count > 0)
            {
                await PlayTrack(0, preferredSource);
            }

            return;
        }

        if (isPlaying)
        {
            await JS.InvokeVoidAsync("pauseAudio", audioRef);
            await JS.InvokeVoidAsync("pauseVisualizer");
        }
        else
        {
            equalizerDebug = await JS.InvokeAsync<EqualizerDebugState>("playAudio", audioRef);
            await JS.InvokeVoidAsync("resumeVisualizer");
        }

        isPlaying = !isPlaying;
        await SaveStateAsync();
    }

    private async Task NextTrack()
    {
        var sourceTracks = GetTrackList(playbackSource);
        if (sourceTracks.Count == 0)
        {
            return;
        }

        var nextIndex = isShuffling
            ? random.Next(sourceTracks.Count)
            : (GetCurrentIndexWithinSource(sourceTracks) + 1) % sourceTracks.Count;

        await PlayTrack(nextIndex, playbackSource);
    }

    private async Task PreviousTrack()
    {
        var sourceTracks = GetTrackList(playbackSource);
        if (sourceTracks.Count == 0)
        {
            return;
        }

        var currentIndex = GetCurrentIndexWithinSource(sourceTracks);
        var previousIndex = currentIndex == 0 ? sourceTracks.Count - 1 : currentIndex - 1;
        await PlayTrack(previousIndex, playbackSource);
    }

    private async Task StopPlayback()
    {
        await JS.InvokeVoidAsync("pauseAudio", audioRef);
        await JS.InvokeVoidAsync("pauseVisualizer");
        await JS.InvokeVoidAsync("setCurrentTime", audioRef, 0);
        isPlaying = false;
        currentTime = 0;
        await SaveStateAsync();
    }

    private async Task ToggleShuffle()
    {
        isShuffling = !isShuffling;
        await SaveStateAsync();
    }

    private async Task ToggleRepeat()
    {
        isRepeating = !isRepeating;
        await SaveStateAsync();
    }

    private async Task AddToPlaylist(MusicTrack track)
    {
        if (playlist.Any(item => item.TrackKey == track.TrackKey))
        {
            return;
        }

        playlist.Add(track);
        await SaveStateAsync();
    }

    private async Task SetLibrarySource(string source)
    {
        currentLibrarySource = source == LibrarySources.Local ? LibrarySources.Local : LibrarySources.Server;
        await SaveStateAsync();
    }

    private async Task PlayDisplayedLibraryTrack(MusicTrack track)
    {
        var source = GetSelectedLibraryPlaybackSource();
        var sourceTracks = GetTrackList(source);
        var index = sourceTracks.FindIndex(item => item.TrackKey == track.TrackKey);
        if (index < 0)
        {
            return;
        }

        await PlayTrack(index, source);
    }

    private async Task PlayModernQueueTrack(int index, MusicTrack track, bool queueUsesPlaylist)
    {
        if (queueUsesPlaylist)
        {
            await PlayTrack(index, PlaybackSources.Playlist);
            return;
        }

        await PlayDisplayedLibraryTrack(track);
    }

    private async Task SetServerFolder(ChangeEventArgs args)
    {
        selectedServerFolder = args.Value?.ToString() ?? AllServerFolders;
        NormalizeSelectedServerFolder();
        await SaveStateAsync();
    }

    [JSInvokable]
    public async Task ApplyLocalLibrarySelection(LocalLibraryRestoreResult? result)
    {
        ApplyRestoredLocalLibrary(result);
        if (result?.Tracks.Count > 0 || !string.IsNullOrWhiteSpace(result?.FolderName))
        {
            currentLibrarySource = LibrarySources.Local;
        }

        await SaveStateAsync();
        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public async Task UpdateClassicDesktopLayout(List<ClassicWindowState>? windows)
    {
        classicDesktopLayout = NormalizeClassicDesktopLayout(new ClassicDesktopLayoutState
        {
            Windows = windows ?? []
        });

        await SaveStateAsync();
    }

    private async Task RemoveFromPlaylist(int index)
    {
        if (index < 0 || index >= playlist.Count)
        {
            return;
        }

        var removedTrack = playlist[index];
        playlist.RemoveAt(index);

        if (playbackSource == PlaybackSources.Playlist)
        {
            if (playlist.Count == 0)
            {
                playbackSource = PlaybackSources.Library;
                currentTrackIndex = 0;
            }
            else if (currentTrack?.TrackKey == removedTrack.TrackKey)
            {
                currentTrackIndex = Math.Min(index, playlist.Count - 1);
            }
            else
            {
                currentTrackIndex = GetCurrentIndexWithinSource(playlist);
            }
        }

        await SaveStateAsync();
    }

    private async Task MovePlaylistTrack(int index, int direction)
    {
        var newIndex = index + direction;
        if (index < 0 || index >= playlist.Count || newIndex < 0 || newIndex >= playlist.Count)
        {
            return;
        }

        var track = playlist[index];
        playlist.RemoveAt(index);
        playlist.Insert(newIndex, track);

        if (playbackSource == PlaybackSources.Playlist && currentTrack?.TrackKey == track.TrackKey)
        {
            currentTrackIndex = newIndex;
        }

        await SaveStateAsync();
    }

    private void StartPlaylistDrag(int index)
    {
        draggedPlaylistIndex = index;
    }

    private async Task DropPlaylistTrack(int targetIndex)
    {
        if (!draggedPlaylistIndex.HasValue)
        {
            return;
        }

        var sourceIndex = draggedPlaylistIndex.Value;
        draggedPlaylistIndex = null;

        if (sourceIndex == targetIndex ||
            sourceIndex < 0 ||
            sourceIndex >= playlist.Count ||
            targetIndex < 0 ||
            targetIndex >= playlist.Count)
        {
            return;
        }

        var track = playlist[sourceIndex];
        playlist.RemoveAt(sourceIndex);

        if (sourceIndex < targetIndex)
        {
            targetIndex--;
        }

        playlist.Insert(targetIndex, track);

        if (playbackSource == PlaybackSources.Playlist && currentTrack?.TrackKey == track.TrackKey)
        {
            currentTrackIndex = targetIndex;
        }

        await SaveStateAsync();
    }

    private async Task SetVisualizerMode(string mode)
    {
        visualizer.Mode = mode;
        await ApplyVisualizerConfigAsync();
        await SaveStateAsync();
    }

    private async Task SetVisualizerTheme(string theme)
    {
        visualizer.Theme = theme;
        await ApplyVisualizerConfigAsync();
        await SaveStateAsync();
    }

    private async Task SetSkin(string skin)
    {
        currentSkin = skin == UiSkins.Classic ? UiSkins.Classic : UiSkins.Terminal;
        await SaveStateAsync();
    }

    private async Task SetModernShade(string shade)
    {
        currentModernShade = modernShades.Any(item => item.Value == shade) ? shade : ModernShades.Purple;
        await SaveStateAsync();
    }

    private void OpenModernEqualizer()
    {
        modernEqualizerOpen = true;
    }

    private void CloseModernEqualizer()
    {
        modernEqualizerOpen = false;
    }

    private async Task ToggleClassicControls()
    {
        classicControlsExpanded = !classicControlsExpanded;

        if (isClientReady && IsClassicSkin)
        {
            await InvokeAsync(StateHasChanged);
            await JS.InvokeVoidAsync("fitClassicDesktopWindow", ClassicWindowIds.Player);
            await SaveStateAsync();
        }
    }

    private async Task SetClassicPanelView(string panelView)
    {
        classicPanelView = panelView switch
        {
            ClassicPanelViews.Playlist => ClassicPanelViews.Playlist,
            ClassicPanelViews.Visuals => ClassicPanelViews.Visuals,
            _ => ClassicPanelViews.Library
        };
        await SaveStateAsync();
    }

    private async Task SetVisualizerIntensity(ChangeEventArgs args)
    {
        if (!double.TryParse(args.Value?.ToString(), out var intensityPercent))
        {
            return;
        }

        visualizer.Intensity = Math.Clamp(intensityPercent / 100d, 0.3, 1.5);
        await ApplyVisualizerConfigAsync();
        await SaveStateAsync();
    }

    private async Task SetEqualizerBand(int index, ChangeEventArgs args)
    {
        if (!double.TryParse(args.Value?.ToString(), out var gain) ||
            index < 0 ||
            index >= equalizerGains.Count)
        {
            return;
        }

        equalizerGains[index] = Math.Clamp(gain, -12d, 12d);
        await ApplyEqualizerStateAsync();
        await SaveStateAsync();
    }

    private async Task ResetEqualizer()
    {
        equalizerDebug = await JS.InvokeAsync<EqualizerDebugState>("resetEqualizer");
        equalizerGains = NormalizeEqualizerGains(equalizerDebug.Gains);
        await SaveStateAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task NextMilkdropPreset()
    {
        var state = await JS.InvokeAsync<MilkdropPresetState>("nextMilkdropPreset");
        ApplyMilkdropPresetState(state);
    }

    private async Task RandomMilkdropPreset()
    {
        var state = await JS.InvokeAsync<MilkdropPresetState>("randomMilkdropPreset");
        ApplyMilkdropPresetState(state);
    }

    private async Task UploadMilkdropPreset(InputFileChangeEventArgs args)
    {
        var file = args.File;
        if (file is null)
        {
            return;
        }

        await using var stream = file.OpenReadStream(1024 * 1024);
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();

        var state = await JS.InvokeAsync<MilkdropPresetState>("loadMilkdropPresetFromJson", json, file.Name);
        ApplyMilkdropPresetState(state);
    }

    private async Task ApplyVisualizerConfigAsync()
    {
        await JS.InvokeVoidAsync("updateVisualizerConfig", visualizer);
    }

    private async Task ApplyEqualizerStateAsync()
    {
        equalizerDebug = await JS.InvokeAsync<EqualizerDebugState>("applyEqualizerState", equalizerGains);
        equalizerGains = NormalizeEqualizerGains(equalizerDebug.Gains);
    }

    private async Task OnTimeUpdate()
    {
        currentTime = await JS.InvokeAsync<double>("getCurrentTime", audioRef);
        await InvokeAsync(StateHasChanged);
    }

    private async Task OnLoadedMetadata()
    {
        duration = await JS.InvokeAsync<double>("getDuration", audioRef);
        await InvokeAsync(StateHasChanged);
    }

    private async Task OnTrackEnded()
    {
        if (isRepeating)
        {
            await PlayTrack(GetCurrentIndexWithinSource(GetTrackList(playbackSource)), playbackSource);
            return;
        }

        await NextTrack();
    }

    private async Task SeekToPosition(MouseEventArgs args)
    {
        if (duration <= 0)
        {
            return;
        }

        var rect = await JS.InvokeAsync<BoundingClientRect>("getBoundingClientRect", progressBarRef);
        var clickPosition = (args.ClientX - rect.Left) / rect.Width;
        var newTime = Math.Max(0, Math.Min(1, clickPosition)) * duration;

        await JS.InvokeVoidAsync("setCurrentTime", audioRef, newTime);
    }

    private async Task SetVolume(ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), out var newVolume))
        {
            return;
        }

        volume = Math.Clamp(newVolume, 0, 100);
        await JS.InvokeVoidAsync("setVolume", audioRef, volume / 100.0);
        await SaveStateAsync();
    }

    private async Task RefreshTracks()
    {
        var existingPlaylistKeys = playlist.Select(track => track.TrackKey).ToList();
        var currentTrackKey = currentTrack?.TrackKey;
        var selectedFolderBeforeRefresh = selectedServerFolder;

        MusicService.RefreshTracks();
        LoadTracks();
        selectedServerFolder = selectedFolderBeforeRefresh;
        NormalizeSelectedServerFolder();
        playlist = BuildPlaylistFromKeys(existingPlaylistKeys);

        if (!string.IsNullOrWhiteSpace(currentTrackKey) && trackLookup.TryGetValue(currentTrackKey, out var refreshedTrack))
        {
            currentTrack = refreshedTrack;
            currentTrackIndex = GetCurrentIndexWithinSource(GetTrackList(playbackSource));
        }
        else
        {
            currentTrack = null;
            currentTrackIndex = 0;
            currentTime = 0;
            duration = 0;
            isPlaying = false;
            await JS.InvokeVoidAsync("pauseAudio", audioRef);
            await JS.InvokeVoidAsync("pauseVisualizer");
        }

        if (playbackSource == PlaybackSources.Playlist && playlist.Count == 0)
        {
            playbackSource = PlaybackSources.Library;
        }

        await SaveStateAsync();
    }

    private async Task SaveStateAsync()
    {
        if (!isClientReady)
        {
            return;
        }

        await JS.InvokeVoidAsync("savePlayerState", new PlayerStorageState
        {
            PlaylistTrackKeys = playlist.Select(track => track.TrackKey).ToList(),
            PlaybackSource = playbackSource,
            LibrarySource = currentLibrarySource,
            Skin = currentSkin,
            ModernShade = currentModernShade,
            ClassicPanelView = classicPanelView,
            ClassicDesktopLayout = classicDesktopLayout,
            Volume = volume,
            IsShuffling = isShuffling,
            IsRepeating = isRepeating,
            Visualizer = visualizer,
            Equalizer = new EqualizerPreferences
            {
                Gains = equalizerGains.ToList()
            },
            LocalLibrary = new LocalLibraryStorageState
            {
                FolderName = localFolderName,
                HandleRestorePending = localLibraryRestorePending,
                HandleRestoreSupported = canRestoreLocalLibrary,
                Tracks = localTracks.Select(track => new LocalLibraryTrackState
                {
                    TrackKey = track.TrackKey,
                    FileName = track.FileName,
                    FilePath = track.FilePath,
                    Title = track.Title,
                    Artist = track.Artist,
                    Album = track.Album,
                    DurationSeconds = track.Duration.TotalSeconds,
                    AlbumArt = track.AlbumArt,
                    IsAvailable = track.IsAvailable
                }).ToList()
            }
        });
    }

    private async Task EnsureClassicDesktopAsync()
    {
        if (!isClientReady)
        {
            return;
        }

        if (!IsClassicSkin)
        {
            if (classicDesktopInitialized)
            {
                await JS.InvokeVoidAsync("disposeClassicDesktop");
                classicDesktopInitialized = false;
            }

            return;
        }

        if (classicDesktopInitialized)
        {
            return;
        }

        await JS.InvokeVoidAsync("initializeClassicDesktop", classicDesktopRef, dotNetRef, classicDesktopLayout.Windows);
        classicDesktopInitialized = true;
    }

    private async Task SyncVisualizerHostAsync()
    {
        var targetHost = GetVisualizerHostKey();
        if (targetHost == currentVisualizerHost)
        {
            return;
        }

        currentVisualizerHost = targetHost;

        switch (targetHost)
        {
            case "terminal":
                await JS.InvokeVoidAsync("initializeAudioVisualizer", terminalCanvasRef, terminalMilkdropCanvasRef);
                break;
            case "classic-visuals":
                await JS.InvokeVoidAsync("initializeAudioVisualizer", classicVisualsCanvasRef, classicVisualsMilkdropCanvasRef);
                break;
            default:
                await JS.InvokeVoidAsync("initializeAudioVisualizer", classicCanvasRef, classicMilkdropCanvasRef);
                break;
        }
    }

    private string GetVisualizerHostKey()
    {
        if (IsClassicSkin)
        {
            return classicPanelView == ClassicPanelViews.Visuals ? "classic-visuals" : "classic-main";
        }

        return "terminal";
    }

    private List<MusicTrack> GetTrackList(string source)
    {
        if (source == PlaybackSources.LocalLibrary)
        {
            return localTracks;
        }

        if (source == PlaybackSources.Playlist && playlist.Count > 0)
        {
            return playlist;
        }

        return serverTracks;
    }

    private string GetSelectedLibraryPlaybackSource() => currentLibrarySource == LibrarySources.Local ? PlaybackSources.LocalLibrary : PlaybackSources.Library;
    private List<MusicTrack> GetDisplayedLibraryTracks() => currentLibrarySource == LibrarySources.Local ? localTracks : GetFilteredServerTracks();
    private string GetDisplayedLibraryTitle() => currentLibrarySource == LibrarySources.Local ? "LOCAL FOLDER LIBRARY" : "AUDIO DIRECTORY";
    private string GetDisplayedLibraryHint() => currentLibrarySource == LibrarySources.Local ? localLibraryMessage : "PLACE .MP3 FILES IN /WWWROOT/MUSIC/";
    private List<MusicTrack> GetFilteredServerTracks()
    {
        if (selectedServerFolder == AllServerFolders)
        {
            return serverTracks;
        }

        return serverTracks.Where(track => track.Folder == selectedServerFolder).ToList();
    }

    private List<string> GetServerFolders()
    {
        return serverTracks
            .Select(track => string.IsNullOrWhiteSpace(track.Folder) ? RootServerFolder : track.Folder)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(folder => folder, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string GetServerFolderLabel(string folder) => folder == RootServerFolder ? "Root" : folder;

    private void NormalizeSelectedServerFolder()
    {
        if (selectedServerFolder == AllServerFolders)
        {
            return;
        }

        var folders = GetServerFolders();
        if (!folders.Any(folder => string.Equals(folder, selectedServerFolder, StringComparison.OrdinalIgnoreCase)))
        {
            selectedServerFolder = AllServerFolders;
        }
    }

    private int GetCurrentIndexWithinSource(List<MusicTrack> sourceTracks)
    {
        if (currentTrack is null)
        {
            return Math.Clamp(currentTrackIndex, 0, Math.Max(sourceTracks.Count - 1, 0));
        }

        var index = sourceTracks.FindIndex(track => track.TrackKey == currentTrack.TrackKey);
        return index >= 0 ? index : Math.Clamp(currentTrackIndex, 0, Math.Max(sourceTracks.Count - 1, 0));
    }

    private bool IsInPlaylist(string trackKey) => playlist.Any(track => track.TrackKey == trackKey);
    private bool IsClassicSkin => currentSkin == UiSkins.Classic;
    private bool IsClassicLibraryView => classicPanelView == ClassicPanelViews.Library;
    private bool IsClassicPlaylistView => classicPanelView == ClassicPanelViews.Playlist;
    private bool IsClassicVisualsView => classicPanelView == ClassicPanelViews.Visuals;
    private bool IsMilkdropMode => visualizer.Mode == VisualizerModes.Milkdrop;
    private bool IsLocalLibrarySelected => currentLibrarySource == LibrarySources.Local;
    private bool HasLocalTracks => localTracks.Count > 0;
    private bool IsActiveLibraryTrack(MusicTrack track) => currentTrack?.TrackKey == track.TrackKey &&
        ((track.Source == TrackSources.LocalLibrary && playbackSource == PlaybackSources.LocalLibrary) ||
         (track.Source == TrackSources.ServerLibrary && playbackSource == PlaybackSources.Library));
    private bool IsActivePlaylistTrack(MusicTrack track) => currentTrack?.TrackKey == track.TrackKey && playbackSource == PlaybackSources.Playlist;
    private string GetPlaybackModeLabel() => playbackSource switch
    {
        PlaybackSources.Playlist => "PLAYLIST",
        PlaybackSources.LocalLibrary => isShuffling ? "RANDOM" : "LOCAL",
        _ => isShuffling ? "RANDOM" : "LIBRARY"
    };
    private string GetCurrentSourceLabel() => playbackSource switch
    {
        PlaybackSources.Playlist => "PLAYLIST",
        PlaybackSources.LocalLibrary => "LOCAL",
        _ => "LIBRARY"
    };
    private string GetClassicTrackLine() => currentTrack is null ? "NO TRACK LOADED" : $"{currentTrack.Artist} - {currentTrack.Title}".ToUpperInvariant();
    private string GetPlayIcon() => isPlaying ? "||" : "|>";
    private string GetPlayLabel() => isPlaying ? "PAUSE" : "PLAY";
    private string GetPlayClass() => isPlaying ? "active" : "";
    private string GetShuffleClass() => isShuffling ? "active" : "";
    private string GetRepeatClass() => isRepeating ? "active" : "";
    private string GetMilkdropPresetDisplayName() => string.IsNullOrWhiteSpace(milkdropPresetName) ? "Starter Pack" : milkdropPresetName;
    private string GetCustomVisualizerVisibilityClass() => IsMilkdropMode ? "is-hidden" : string.Empty;
    private string GetMilkdropVisualizerVisibilityClass() => IsMilkdropMode ? string.Empty : "is-hidden";
    private static string GetVisualizerModeIcon(string mode) => mode switch
    {
        VisualizerModes.Orbital => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="3.2" fill="currentColor"/><ellipse cx="12" cy="12" rx="9" ry="4.2" transform="rotate(-25 12 12)"/></svg>""",
        VisualizerModes.Wave => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 13c3.2-6 6.5 6 9.7 0S19.2 7 22 13"/></svg>""",
        VisualizerModes.Pulse => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 12h3l2-6 4 13 3-8 2 4h4"/></svg>""",
        VisualizerModes.Milkdrop => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3c4 3.2 7 6.7 7 10.5a7 7 0 0 1-14 0C5 9.7 8 6.2 12 3Z" fill="currentColor" opacity="0.72"/><path d="M8.5 14.2c2 1.2 5 1.2 7 0"/></svg>""",
        _ => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h16M7 12h10M10 17h4"/></svg>"""
    };
    private static string GetVisualizerThemeIcon(string theme) => theme switch
    {
        "cyan" => """<svg class="modern-svg-icon filled" viewBox="0 0 24 24" width="20" height="20" fill="currentColor" stroke="currentColor" stroke-width="1.3" stroke-linejoin="round" aria-hidden="true"><path d="M12 3 21 12 12 21 3 12 12 3Z"/></svg>""",
        "matrix" => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 4v16M12 4v16M17 4v16"/><path d="M6 7h2M11 11h2M16 15h2M6 18h2M16 6h2"/></svg>""",
        _ => """<svg class="modern-svg-icon filled" viewBox="0 0 24 24" width="20" height="20" fill="currentColor" stroke="currentColor" stroke-width="1.3" stroke-linejoin="round" aria-hidden="true"><path d="M12 4 20 20H4L12 4Z"/></svg>"""
    };
    private static string GetVisualizerActionIcon(string action) => action switch
    {
        "next" => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 6 7 6-7 6V6Z" fill="currentColor" opacity="0.72"/><path d="m13 6 7 6-7 6V6Z" fill="currentColor" opacity="0.72"/></svg>""",
        "random" => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h3c5 0 5 10 10 10h3"/><path d="M17 14l3 3-3 3"/><path d="M4 17h3c1.7 0 2.8-1.1 3.7-2.6"/><path d="M17 4l3 3-3 3"/><path d="M14 7h6"/></svg>""",
        _ => """<svg class="modern-svg-icon" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 8h16M4 16h16"/><circle cx="9" cy="8" r="2" fill="currentColor"/><circle cx="15" cy="16" r="2" fill="currentColor"/></svg>"""
    };
    private string GetModernShadeClass() => currentModernShade switch
    {
        ModernShades.Red => "modern-shade-red",
        ModernShades.Green => "modern-shade-green",
        ModernShades.Blue => "modern-shade-blue",
        ModernShades.DarkGrey => "modern-shade-dark-grey",
        _ => "modern-shade-purple"
    };
    private static string GetAlbumArt(MusicTrack track) =>
        string.IsNullOrWhiteSpace(track.AlbumArt) || track.AlbumArt.EndsWith("/default-cover.png", StringComparison.OrdinalIgnoreCase)
            ? "/rbg.png"
            : track.AlbumArt;
    private int GetIntensityPercent() => (int)Math.Round(visualizer.Intensity * 100);
    private double GetProgressPercent() => duration <= 0 ? 0 : (currentTime / duration) * 100;
    private static string FormatGain(double gain) => gain > 0 ? $"+{gain:0}" : $"{gain:0}";
    private static string FormatPlaylistDuration(IEnumerable<MusicTrack> tracks)
    {
        var totalSeconds = tracks.Sum(track => Math.Max(0, track.Duration.TotalSeconds));
        var duration = TimeSpan.FromSeconds(totalSeconds);
        return duration.TotalHours >= 1
            ? $"{(int)duration.TotalHours}:{duration.Minutes:D2}:{duration.Seconds:D2}"
            : $"{duration.Minutes:D2}:{duration.Seconds:D2}";
    }

    private string GetClassicPanelTitle() => classicPanelView switch
    {
        ClassicPanelViews.Playlist => "WINAMP PLAYLIST",
        ClassicPanelViews.Visuals => "WINAMP VISUALS",
        _ => "WINAMP LIBRARY"
    };

    private string GetClassicPanelMetaLeft() => classicPanelView switch
    {
        ClassicPanelViews.Playlist => $"{playlist.Count:D3} TRACKS",
        ClassicPanelViews.Visuals => $"{visualizer.Mode.ToUpperInvariant()} / {visualizer.Theme.ToUpperInvariant()}",
        _ => currentLibrarySource == LibrarySources.Local
            ? $@"Local Folder\{(string.IsNullOrWhiteSpace(localFolderName) ? "Not Selected" : localFolderName)}"
            : @"Local Media\Audio\MusicQuest"
    };

    private string GetClassicPanelMetaRight() => classicPanelView switch
    {
        ClassicPanelViews.Playlist => playbackSource == PlaybackSources.Playlist ? "ACTIVE_SOURCE" : "READY",
        ClassicPanelViews.Visuals => "FULL SCREEN VISUALIZER",
        _ => $"{GetDisplayedLibraryTracks().Count:D3} FILES"
    };

    private static List<double> NormalizeEqualizerGains(List<double>? gains)
    {
        var normalized = EqualizerBands.Frequencies.Select(_ => 0d).ToList();
        if (gains is null)
        {
            return normalized;
        }

        for (var i = 0; i < Math.Min(normalized.Count, gains.Count); i++)
        {
            normalized[i] = Math.Clamp(gains[i], -12d, 12d);
        }

        return normalized;
    }

    private static ClassicDesktopLayoutState NormalizeClassicDesktopLayout(ClassicDesktopLayoutState? state)
    {
        var defaults = BuildDefaultClassicDesktopLayout().Windows
            .ToDictionary(window => window.WindowId, CloneClassicWindowState);
        var stored = state?.Windows?
            .Where(window => !string.IsNullOrWhiteSpace(window.WindowId))
            .GroupBy(window => window.WindowId)
            .ToDictionary(group => group.Key, group => group.Last());

        if (stored is not null)
        {
            foreach (var entry in stored)
            {
                if (!defaults.TryGetValue(entry.Key, out var fallback))
                {
                    continue;
                }

                fallback.Left = Math.Max(0, entry.Value.Left);
                fallback.Top = Math.Max(0, entry.Value.Top);
                fallback.Width = Math.Max(320, entry.Value.Width);
                fallback.Height = Math.Max(220, entry.Value.Height);
                fallback.ZIndex = Math.Max(1, entry.Value.ZIndex);
            }
        }

        return new ClassicDesktopLayoutState
        {
            Windows =
            [
                defaults[ClassicWindowIds.Player],
                defaults[ClassicWindowIds.Equaliser],
                defaults[ClassicWindowIds.Library]
            ]
        };
    }

    private static ClassicDesktopLayoutState BuildDefaultClassicDesktopLayout() =>
        new()
        {
            Windows =
            [
                new ClassicWindowState
                {
                    WindowId = ClassicWindowIds.Player,
                    Left = 12,
                    Top = 12,
                    Width = 560,
                    Height = 420,
                    ZIndex = 10
                },
                new ClassicWindowState
                {
                    WindowId = ClassicWindowIds.Equaliser,
                    Left = 12,
                    Top = 444,
                    Width = 560,
                    Height = 320,
                    ZIndex = 11
                },
                new ClassicWindowState
                {
                    WindowId = ClassicWindowIds.Library,
                    Left = 590,
                    Top = 12,
                    Width = 1120,
                    Height = 752,
                    ZIndex = 12
                }
            ]
        };

    private static ClassicWindowState CloneClassicWindowState(ClassicWindowState source) =>
        new()
        {
            WindowId = source.WindowId,
            Left = source.Left,
            Top = source.Top,
            Width = source.Width,
            Height = source.Height,
            ZIndex = source.ZIndex
        };

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        return $"{time.Minutes:D2}:{time.Seconds:D2}";
    }

    private static string GetClassicEqualizerStyle(double gain)
    {
        var normalized = (Math.Clamp(gain, -12d, 12d) + 12d) / 24d;
        var activeHeight = 18d + (normalized * 92d);
        var glowOpacity = 0.24d + (normalized * 0.52d);
        var handleTop = 6d + ((1d - normalized) * 90d);
        return FormattableString.Invariant($"--eq-active-height:{activeHeight:0.##}px; --eq-glow-opacity:{glowOpacity:0.##}; --eq-handle-top:{handleTop:0.##}px;");
    }

    private string GetClassicEqualizerPolyline()
    {
        if (equalizerGains.Count == 0)
        {
            return "6,18 174,18";
        }

        const double minX = 6d;
        const double maxX = 174d;
        const double minY = 4d;
        const double maxY = 28d;
        var step = (maxX - minX) / Math.Max(equalizerGains.Count - 1, 1);
        var points = new List<string>(equalizerGains.Count);

        for (var i = 0; i < equalizerGains.Count; i++)
        {
            var normalized = (Math.Clamp(equalizerGains[i], -12d, 12d) + 12d) / 24d;
            var x = minX + (step * i);
            var y = maxY - (normalized * (maxY - minY));
            points.Add(FormattableString.Invariant($"{x:0.##},{y:0.##}"));
        }

        return string.Join(' ', points);
    }

    private string GetEqualizerDebugSummary()
    {
        var state = string.IsNullOrWhiteSpace(equalizerDebug.AudioContextState) ? "missing" : equalizerDebug.AudioContextState;
        var graph = equalizerDebug.GraphConnected ? "graph:on" : "graph:off";
        var source = equalizerDebug.SourceExists ? "src:on" : "src:off";
        var playing = equalizerDebug.IsPlaying ? "play:on" : "play:off";
        return $"EQ {state} | {graph} | {source} | {playing} | filters:{equalizerDebug.FilterCount}";
    }

    private void ApplyMilkdropPresetState(MilkdropPresetState? state)
    {
        if (state is null)
        {
            return;
        }

        milkdropPresetName = state.CurrentPresetName;
    }

    private void OnAlbumArtError(Microsoft.AspNetCore.Components.Web.ErrorEventArgs args)
    {
        Console.WriteLine($"Album art failed to load: {args.Message}");
    }

    public void Dispose()
    {
        dotNetRef?.Dispose();
    }

    private sealed class BoundingClientRect
    {
        public double Left { get; set; }
        public double Width { get; set; }
    }

    private sealed class EqualizerDebugState
    {
        public string AudioContextState { get; set; } = "missing";
        public bool GraphConnected { get; set; }
        public bool SourceExists { get; set; }
        public int FilterCount { get; set; }
        public List<double> Gains { get; set; } = [];
        public bool IsPlaying { get; set; }
        public string CurrentSrc { get; set; } = string.Empty;
    }

    private sealed class MilkdropPresetState
    {
        public string CurrentPresetName { get; set; } = string.Empty;
        public bool IsCustom { get; set; }
        public int PresetCount { get; set; }
    }

    public sealed class LocalLibraryRestoreResult
    {
        public List<LocalLibraryTrackState> Tracks { get; set; } = [];
        public bool HandleRestoreSupported { get; set; }
        public bool HandleRestorePending { get; set; }
        public string FolderName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
