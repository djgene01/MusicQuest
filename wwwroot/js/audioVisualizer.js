let audioContext;
let analyser;
let sourceNode;
let outputGain;
let engineAudioElement;
let canvas;
let canvasCtx;
let twoDimensionalCanvas;
let twoDimensionalCtx;
let milkdropCanvas;
let animationId;
let isVisualizerActive = false;
let isResizeBound = false;
let equalizerFilters = [];
let graphConnected = false;
let milkdropVisualizer;
let milkdropHostCanvas;
let milkdropPresetCollection = {};
let milkdropPresetKeys = [];
let milkdropPresetIndex = -1;
let milkdropReady = false;
let isMilkdropInitializing = false;
const MILKDROP_STARTER_PRESETS = [
    "Flexi, martin + geiss - dedicated to the sherwin maxawow",
    "martin - stormy sea (2010 update)",
    "Geiss - Spiral Artifact",
    "Zylot - Paint Spill (Music Reactive Paint Mix)",
    "Rovastar - Oozing Resistance"
];
const customMilkdropPresets = new Map();

const EQUALIZER_FREQUENCIES = [60, 170, 310, 600, 1000, 3000, 12000];
let equalizerGains = EQUALIZER_FREQUENCIES.map(() => 0);

const STORAGE_KEY = "musicquest.playerState";
const LOCAL_LIBRARY_DB = "musicquest.localLibrary";
const LOCAL_LIBRARY_STORE = "handles";
const LOCAL_LIBRARY_HANDLE_KEY = "music-folder";
const SUPPORTED_AUDIO_EXTENSIONS = new Set([".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac"]);
let localLibraryObjectUrls = [];
let localLibraryPickerDotNetRef = null;

const THEME_PALETTES = {
    amber: {
        primary: "#ffb000",
        secondary: "#00d4ff",
        tertiary: "#00ff88",
        text: "#f4efe0",
        muted: "#666666",
        bg: "#0a0a0a",
        surface: "#1a1a1a",
        clip: "#ff3344"
    },
    cyan: {
        primary: "#00d4ff",
        secondary: "#7af7ff",
        tertiary: "#7cffc4",
        text: "#e5feff",
        muted: "#5a6b73",
        bg: "#041017",
        surface: "#0b1c25",
        clip: "#ff5f7a"
    },
    matrix: {
        primary: "#7fff5b",
        secondary: "#32ff9c",
        tertiary: "#d2ff72",
        text: "#f1ffe8",
        muted: "#486048",
        bg: "#031006",
        surface: "#0a1d0d",
        clip: "#ff6a6a"
    }
};

let visualizerConfig = {
    mode: "terminal",
    theme: "amber",
    intensity: 0.8
};

function initializeAudioVisualizer(twoDimensionalCanvasElement, milkdropCanvasElement) {
    const previousMilkdropCanvas = milkdropCanvas;
    twoDimensionalCanvas = twoDimensionalCanvasElement || twoDimensionalCanvas;
    milkdropCanvas = milkdropCanvasElement || milkdropCanvas;

    if (twoDimensionalCanvas) {
        twoDimensionalCtx = twoDimensionalCanvas.getContext("2d");
    }

    if (!twoDimensionalCanvas && !milkdropCanvas) {
        return;
    }

    resizeCanvas();
    syncActiveCanvas();

    if (previousMilkdropCanvas && milkdropCanvas && previousMilkdropCanvas !== milkdropCanvas) {
        milkdropVisualizer = null;
        milkdropHostCanvas = null;
        milkdropReady = false;
    }

    if (!isResizeBound) {
        window.addEventListener("resize", resizeCanvas);
        isResizeBound = true;
    }

    if (visualizerConfig.mode === "milkdrop") {
        activateMilkdropForCurrentHost();
    }

    if (!animationId) {
        startVisualization();
    }
}

function resizeCanvas() {
    resizeCanvasElement(twoDimensionalCanvas);
    resizeCanvasElement(milkdropCanvas);
    resizeMilkdrop();
    syncActiveCanvas();
}

function resizeCanvasElement(canvasElement) {
    if (!canvasElement) {
        return;
    }

    const container = canvasElement.parentElement;
    if (!container) {
        return;
    }

    canvasElement.width = container.clientWidth;
    canvasElement.height = container.clientHeight;
}

function syncActiveCanvas() {
    if (visualizerConfig.mode === "milkdrop" && milkdropCanvas) {
        canvas = milkdropCanvas;
        canvasCtx = null;
        return;
    }

    canvas = twoDimensionalCanvas;
    canvasCtx = twoDimensionalCtx;
}

function getButterchurnApi() {
    if (window.butterchurn?.createVisualizer) {
        return window.butterchurn;
    }

    if (window.butterchurn?.default?.createVisualizer) {
        return window.butterchurn.default;
    }

    return null;
}

function getButterchurnPresetsApi() {
    if (window.butterchurnPresets?.getPresets) {
        return window.butterchurnPresets;
    }

    if (window.butterchurnPresets?.default?.getPresets) {
        return window.butterchurnPresets.default;
    }

    return null;
}

function getButterchurnPresetApis() {
    return [
        window.butterchurnPresets,
        window.butterchurnPresets?.default,
        window.butterchurnPresetsExtra,
        window.butterchurnPresetsExtra?.default,
        window.butterchurnPresetsMD1,
        window.butterchurnPresetsMD1?.default
    ].filter(api => typeof api?.getPresets === "function");
}

function isMilkdropSupported() {
    try {
        if (typeof window.isSupported === "function") {
            return Boolean(window.isSupported());
        }

        if (typeof window.isSupported?.default === "function") {
            return Boolean(window.isSupported.default());
        }
    } catch (error) {
        console.warn("Butterchurn support detection failed:", error);
    }

    return Boolean(getButterchurnApi() && milkdropCanvas);
}

function ensureMilkdropPresetsLoaded() {
    if (milkdropPresetKeys.length > 0) {
        return true;
    }

    milkdropPresetCollection = {};

    getButterchurnPresetApis().forEach(api => {
        Object.assign(milkdropPresetCollection, api.getPresets());
    });

    customMilkdropPresets.forEach((preset, name) => {
        milkdropPresetCollection[name] = preset;
    });

    milkdropPresetKeys = Object.keys(milkdropPresetCollection);
    return milkdropPresetKeys.length > 0;
}

function ensureMilkdropAudioConnected() {
    if (!milkdropVisualizer || !sourceNode) {
        return;
    }

    try {
        milkdropVisualizer.connectAudio(sourceNode);
    } catch (error) {
        console.warn("Failed to connect Milkdrop audio:", error);
    }
}

function initializeMilkdrop() {
    if (isMilkdropInitializing) {
        return false;
    }

    if (!audioContext || !milkdropCanvas || !isMilkdropSupported()) {
        milkdropReady = false;
        return false;
    }

    const butterchurnApi = getButterchurnApi();
    if (!butterchurnApi?.createVisualizer) {
        milkdropReady = false;
        return false;
    }

    if (milkdropVisualizer && milkdropHostCanvas === milkdropCanvas) {
        milkdropReady = true;
        return true;
    }

    isMilkdropInitializing = true;

    try {
        syncActiveCanvas();
        milkdropVisualizer = butterchurnApi.createVisualizer(audioContext, milkdropCanvas, {
            width: milkdropCanvas.width || milkdropCanvas.parentElement?.clientWidth || 640,
            height: milkdropCanvas.height || milkdropCanvas.parentElement?.clientHeight || 360
        });
        milkdropHostCanvas = milkdropCanvas;
        ensureMilkdropAudioConnected();
        resizeMilkdrop();
        milkdropReady = true;
        if (ensureMilkdropPresetsLoaded()) {
            if (milkdropPresetIndex < 0) {
                loadStarterMilkdropPreset();
            } else {
                loadMilkdropPresetByIndex(milkdropPresetIndex, 0);
            }
        }

        return true;
    } catch (error) {
        console.error("Failed to initialize Milkdrop:", error);
        milkdropVisualizer = null;
        milkdropHostCanvas = null;
        milkdropReady = false;
        return false;
    } finally {
        isMilkdropInitializing = false;
    }
}

function loadMilkdropPresetByIndex(index, blendSeconds = 1.8) {
    if (!milkdropVisualizer && !initializeMilkdrop()) {
        return false;
    }

    if (!milkdropVisualizer || milkdropPresetKeys.length === 0) {
        return false;
    }

    milkdropPresetIndex = ((index % milkdropPresetKeys.length) + milkdropPresetKeys.length) % milkdropPresetKeys.length;
    const presetName = milkdropPresetKeys[milkdropPresetIndex];
    const preset = milkdropPresetCollection[presetName];

    if (!preset) {
        return false;
    }

    milkdropVisualizer.loadPreset(preset, blendSeconds);
    return getMilkdropPresetState();
}

function loadStarterMilkdropPreset() {
    if (!ensureMilkdropPresetsLoaded()) {
        return false;
    }

    for (const presetName of MILKDROP_STARTER_PRESETS) {
        const presetIndex = milkdropPresetKeys.indexOf(presetName);
        if (presetIndex >= 0) {
            return loadMilkdropPresetByIndex(presetIndex, 0);
        }
    }

    return loadMilkdropPresetByIndex(0, 0);
}

function setMilkdropActive(isActive) {
    if (!isActive) {
        syncActiveCanvas();
        return false;
    }

    syncActiveCanvas();
    return initializeMilkdrop();
}

function activateMilkdropForCurrentHost() {
    if (visualizerConfig.mode !== "milkdrop") {
        return false;
    }

    return setMilkdropActive(true);
}

function resizeMilkdrop() {
    if (!milkdropVisualizer || !milkdropCanvas) {
        return;
    }

    milkdropVisualizer.setRendererSize(
        milkdropCanvas.width || milkdropCanvas.parentElement?.clientWidth || 640,
        milkdropCanvas.height || milkdropCanvas.parentElement?.clientHeight || 360
    );
}

function nextMilkdropPreset() {
    if (!ensureMilkdropPresetsLoaded()) {
        return getMilkdropPresetState();
    }

    return loadMilkdropPresetByIndex(milkdropPresetIndex + 1);
}

function randomMilkdropPreset() {
    if (!ensureMilkdropPresetsLoaded()) {
        return getMilkdropPresetState();
    }

    return loadMilkdropPresetByIndex(Math.floor(Math.random() * milkdropPresetKeys.length));
}

function getMilkdropPresetState() {
    return {
        currentPresetName: milkdropPresetIndex >= 0 ? milkdropPresetKeys[milkdropPresetIndex] : "",
        isCustom: milkdropPresetIndex >= 0 ? customMilkdropPresets.has(milkdropPresetKeys[milkdropPresetIndex]) : false,
        presetCount: milkdropPresetKeys.length
    };
}

function loadMilkdropPresetFromJson(jsonText, fileName) {
    try {
        const parsed = JSON.parse(jsonText);
        const resolved = resolveUploadedMilkdropPreset(parsed, fileName);
        if (!resolved) {
            return getMilkdropPresetState();
        }

        customMilkdropPresets.set(resolved.name, resolved.preset);
        milkdropPresetCollection[resolved.name] = resolved.preset;
        if (!milkdropPresetKeys.includes(resolved.name)) {
            milkdropPresetKeys.push(resolved.name);
        }

        milkdropPresetIndex = milkdropPresetKeys.indexOf(resolved.name);
        if (milkdropVisualizer) {
            milkdropVisualizer.loadPreset(resolved.preset, 0);
        }

        return getMilkdropPresetState();
    } catch (error) {
        console.error("Failed to load custom Milkdrop preset:", error);
        return getMilkdropPresetState();
    }
}

function resolveUploadedMilkdropPreset(parsed, fileName) {
    if (!parsed || typeof parsed !== "object") {
        return null;
    }

    if (parsed.baseVals && parsed.waves && parsed.shapes) {
        return {
            name: sanitizeMilkdropPresetName(fileName),
            preset: parsed
        };
    }

    if (parsed.name && parsed.preset && parsed.preset.baseVals) {
        return {
            name: String(parsed.name),
            preset: parsed.preset
        };
    }

    const entries = Object.entries(parsed);
    const firstPreset = entries.find(([, value]) => value && typeof value === "object" && value.baseVals && value.waves && value.shapes);
    if (firstPreset) {
        return {
            name: firstPreset[0],
            preset: firstPreset[1]
        };
    }

    return null;
}

function sanitizeMilkdropPresetName(fileName) {
    return String(fileName || "Custom Preset").replace(/\.[^.]+$/, "").trim() || "Custom Preset";
}

function initAudioContext(audioElement) {
    if (!audioElement) {
        return getEqualizerDebugState();
    }

    if (!audioContext) {
        audioContext = new (window.AudioContext || window.webkitAudioContext)();
        analyser = audioContext.createAnalyser();
        outputGain = audioContext.createGain();
        outputGain.gain.value = 1;
        analyser.fftSize = 256;
        analyser.smoothingTimeConstant = 0.8;
        initializeEqualizerFilters();
    }

    if (!sourceNode || engineAudioElement !== audioElement) {
        sourceNode = audioContext.createMediaElementSource(audioElement);
        engineAudioElement = audioElement;
        graphConnected = false;
    }

    ensureAudioGraphConnected();
    applyEqualizerGains(equalizerGains);
    ensureMilkdropAudioConnected();
    if (visualizerConfig.mode === "milkdrop" && !milkdropReady) {
        activateMilkdropForCurrentHost();
    }

    isVisualizerActive = true;
    return getEqualizerDebugState();
}

function initializeAudioEngine(audioElement) {
    return initAudioContext(audioElement);
}

function initializeEqualizerFilters() {
    if (!audioContext || equalizerFilters.length > 0) {
        return;
    }

    equalizerFilters = EQUALIZER_FREQUENCIES.map((frequency, index) => {
        const filter = audioContext.createBiquadFilter();
        filter.type = index === 0 ? "lowshelf" : index === EQUALIZER_FREQUENCIES.length - 1 ? "highshelf" : "peaking";
        filter.frequency.value = frequency;
        filter.gain.value = 0;
        filter.Q.value = filter.type === "peaking" ? 1.4 : 0.9;
        return filter;
    });
}

function connectAudioGraph() {
    if (!sourceNode || !analyser || !outputGain || equalizerFilters.length === 0) {
        return;
    }

    disconnectNode(sourceNode);
    equalizerFilters.forEach(disconnectNode);
    disconnectNode(analyser);
    disconnectNode(outputGain);

    let previousNode = sourceNode;
    equalizerFilters.forEach(filter => {
        previousNode.connect(filter);
        previousNode = filter;
    });

    previousNode.connect(analyser);
    analyser.connect(outputGain);
    outputGain.connect(audioContext.destination);
    graphConnected = true;
}

function ensureAudioGraphConnected() {
    if (!graphConnected) {
        connectAudioGraph();
    }
}

function disconnectNode(node) {
    if (!node) {
        return;
    }

    try {
        node.disconnect();
    } catch {
    }
}

async function ensureAudioContextRunning() {
    if (!audioContext) {
        return "missing";
    }

    if (audioContext.state !== "running") {
        try {
            await audioContext.resume();
        } catch (error) {
            console.error("Failed to resume audio context:", error);
        }
    }

    return audioContext.state;
}

async function loadAndPlayAudio(audioElement, src, volume) {
    audioElement.src = src;
    audioElement.volume = volume;
    audioElement.load();

    initAudioContext(audioElement);
    await ensureAudioContextRunning();

    const playPromise = audioElement.play();
    if (playPromise !== undefined) {
        try {
            await playPromise;
            isVisualizerActive = true;
        } catch (error) {
            console.error("Audio playback failed:", error);
        }
    }

    return getEqualizerDebugState();
}

async function playAudio(audioElement) {
    initAudioContext(audioElement);
    await ensureAudioContextRunning();

    await audioElement.play();
    isVisualizerActive = true;
    return getEqualizerDebugState();
}

function pauseAudio(audioElement) {
    audioElement.pause();
}

function pauseVisualizer() {
    isVisualizerActive = false;
}

function resumeVisualizer() {
    isVisualizerActive = true;
}

function getCurrentTime(audioElement) {
    return audioElement.currentTime;
}

function getDuration(audioElement) {
    return audioElement.duration || 0;
}

function setCurrentTime(audioElement, time) {
    audioElement.currentTime = time;
}

function setVolume(audioElement, volume) {
    audioElement.volume = volume;
}

function getBoundingClientRect(element) {
    const rect = element.getBoundingClientRect();
    return {
        left: rect.left,
        width: rect.width
    };
}

function loadPlayerState() {
    try {
        const raw = localStorage.getItem(STORAGE_KEY);
        return raw ? JSON.parse(raw) : null;
    } catch (error) {
        console.error("Failed to load player state:", error);
        return null;
    }
}

function isDirectoryPickerSupported() {
    return typeof window.showDirectoryPicker === "function" && typeof window.indexedDB !== "undefined";
}

async function openLocalLibraryDb() {
    return await new Promise((resolve, reject) => {
        const request = indexedDB.open(LOCAL_LIBRARY_DB, 1);
        request.onupgradeneeded = () => {
            const db = request.result;
            if (!db.objectStoreNames.contains(LOCAL_LIBRARY_STORE)) {
                db.createObjectStore(LOCAL_LIBRARY_STORE);
            }
        };
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });
}

async function saveDirectoryHandle(handle) {
    if (!isDirectoryPickerSupported()) {
        return;
    }

    const db = await openLocalLibraryDb();
    await new Promise((resolve, reject) => {
        const transaction = db.transaction(LOCAL_LIBRARY_STORE, "readwrite");
        transaction.objectStore(LOCAL_LIBRARY_STORE).put(handle, LOCAL_LIBRARY_HANDLE_KEY);
        transaction.oncomplete = () => resolve();
        transaction.onerror = () => reject(transaction.error);
    });
    db.close();
}

async function loadStoredDirectoryHandle() {
    if (!isDirectoryPickerSupported()) {
        return null;
    }

    const db = await openLocalLibraryDb();
    const handle = await new Promise((resolve, reject) => {
        const transaction = db.transaction(LOCAL_LIBRARY_STORE, "readonly");
        const request = transaction.objectStore(LOCAL_LIBRARY_STORE).get(LOCAL_LIBRARY_HANDLE_KEY);
        request.onsuccess = () => resolve(request.result || null);
        request.onerror = () => reject(request.error);
    });
    db.close();
    return handle;
}

function clearLocalLibraryObjectUrls() {
    for (const url of localLibraryObjectUrls) {
        URL.revokeObjectURL(url);
    }

    localLibraryObjectUrls = [];
}

function sanitizeLocalTrackKey(value) {
    return `local-${String(value || "")
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, "-")
        .replace(/^-+|-+$/g, "")}`;
}

function getExtension(name) {
    const index = String(name).lastIndexOf(".");
    return index >= 0 ? String(name).slice(index).toLowerCase() : "";
}

function toTitleFromFileName(fileName) {
    return String(fileName || "")
        .replace(/\.[^.]+$/, "")
        .replace(/[_-]+/g, " ")
        .trim() || "Unknown Title";
}

async function walkDirectory(handle, prefix = "") {
    const fileEntries = [];
    for await (const entry of handle.values()) {
        if (entry.kind === "directory") {
            fileEntries.push(...await walkDirectory(entry, `${prefix}${entry.name}/`));
            continue;
        }

        const extension = getExtension(entry.name);
        if (!SUPPORTED_AUDIO_EXTENSIONS.has(extension)) {
            continue;
        }

        fileEntries.push({
            relativePath: `${prefix}${entry.name}`,
            handle: entry
        });
    }

    return fileEntries.sort((left, right) => left.relativePath.localeCompare(right.relativePath));
}

async function buildLocalLibraryTracks(directoryHandle) {
    clearLocalLibraryObjectUrls();

    const entries = await walkDirectory(directoryHandle);
    const tracks = [];

    for (const entry of entries) {
        const file = await entry.handle.getFile();
        const objectUrl = URL.createObjectURL(file);
        localLibraryObjectUrls.push(objectUrl);

        tracks.push({
            trackKey: sanitizeLocalTrackKey(entry.relativePath),
            fileName: file.name,
            filePath: objectUrl,
            title: toTitleFromFileName(file.name),
            artist: "Unknown Artist",
            album: "Unknown Album",
            durationSeconds: 0,
            albumArt: "/covers/default-cover.png",
            isAvailable: true
        });
    }

    return tracks;
}

function buildLocalLibraryTracksFromFileList(files) {
    clearLocalLibraryObjectUrls();

    const tracks = [];
    const sortedFiles = Array.from(files || [])
        .filter(file => SUPPORTED_AUDIO_EXTENSIONS.has(getExtension(file.name)))
        .sort((left, right) => {
            const leftPath = left.webkitRelativePath || left.name;
            const rightPath = right.webkitRelativePath || right.name;
            return leftPath.localeCompare(rightPath);
        });

    for (const file of sortedFiles) {
        const relativePath = file.webkitRelativePath || file.name;
        const objectUrl = URL.createObjectURL(file);
        localLibraryObjectUrls.push(objectUrl);

        tracks.push({
            trackKey: sanitizeLocalTrackKey(relativePath),
            fileName: file.name,
            filePath: objectUrl,
            title: toTitleFromFileName(file.name),
            artist: "Unknown Artist",
            album: "Unknown Album",
            durationSeconds: 0,
            albumArt: "/covers/default-cover.png",
            isAvailable: true
        });
    }

    return tracks;
}

async function pickFolderFromInput() {
    return await new Promise(resolve => {
        const input = document.createElement("input");
        input.type = "file";
        input.multiple = true;
        input.setAttribute("webkitdirectory", "");
        input.setAttribute("directory", "");
        input.accept = Array.from(SUPPORTED_AUDIO_EXTENSIONS).join(",");
        input.style.position = "fixed";
        input.style.left = "-9999px";
        document.body.appendChild(input);

        const cleanup = () => {
            input.remove();
        };

        input.addEventListener("change", () => {
            const files = input.files;
            if (!files || files.length === 0) {
                cleanup();
                resolve(buildLocalRestoreResult({
                    handleRestoreSupported: isDirectoryPickerSupported(),
                    handleRestorePending: true,
                    message: "LOCAL FOLDER SELECTION CANCELLED"
                }));
                return;
            }

            const tracks = buildLocalLibraryTracksFromFileList(files);
            const firstPath = files[0].webkitRelativePath || "";
            const folderName = firstPath.includes("/") ? firstPath.split("/")[0] : "Selected Folder";
            cleanup();
            resolve(buildLocalRestoreResult({
                tracks,
                folderName,
                handleRestoreSupported: false,
                handleRestorePending: true,
                message: tracks.length > 0
                    ? `LOCAL FOLDER READY [${String(tracks.length).padStart(3, "0")} FILES]`
                    : "NO SUPPORTED AUDIO FILES FOUND IN THE SELECTED FOLDER"
            }));
        }, { once: true });

        input.click();
    });
}

function buildLocalRestoreResult({ tracks = [], folderName = "", handleRestoreSupported = false, handleRestorePending = false, message = "" } = {}) {
    return {
        tracks,
        folderName,
        handleRestoreSupported,
        handleRestorePending,
        message
    };
}

async function pickLocalMusicFolder() {
    if (isDirectoryPickerSupported()) {
        try {
            const handle = await window.showDirectoryPicker({ mode: "read" });
            const tracks = await buildLocalLibraryTracks(handle);
            await saveDirectoryHandle(handle);

            return buildLocalRestoreResult({
                tracks,
                folderName: handle.name || "",
                handleRestoreSupported: true,
                handleRestorePending: false,
                message: tracks.length > 0
                    ? `LOCAL FOLDER READY [${String(tracks.length).padStart(3, "0")} FILES]`
                    : "NO SUPPORTED AUDIO FILES FOUND IN THE SELECTED FOLDER"
            });
        } catch (error) {
            if (error?.name !== "AbortError") {
                console.warn("Directory picker failed, falling back to file input:", error);
            }
        }
    }

    return await pickFolderFromInput();
}

function registerLocalLibraryPickerCallback(dotNetRef) {
    localLibraryPickerDotNetRef = dotNetRef;
}

async function beginLocalMusicFolderPick() {
    const result = await pickLocalMusicFolder();

    if (!localLibraryPickerDotNetRef) {
        return result;
    }

    try {
        await localLibraryPickerDotNetRef.invokeMethodAsync("ApplyLocalLibrarySelection", result);
    } catch (error) {
        console.error("Failed to send local library selection to Blazor:", error);
    }

    return result;
}

async function restoreLocalLibrary() {
    if (!isDirectoryPickerSupported()) {
        return buildLocalRestoreResult({
            handleRestoreSupported: false,
            message: "LOCAL FOLDER ACCESS REQUIRES A CHROMIUM-BASED BROWSER"
        });
    }

    try {
        const handle = await loadStoredDirectoryHandle();
        if (!handle) {
            return buildLocalRestoreResult({
                handleRestoreSupported: true,
                message: "CHOOSE A LOCAL FOLDER TO LOAD MP3 FILES"
            });
        }

        const permission = typeof handle.queryPermission === "function"
            ? await handle.queryPermission({ mode: "read" })
            : "granted";

        if (permission !== "granted") {
            clearLocalLibraryObjectUrls();
            return buildLocalRestoreResult({
                handleRestoreSupported: true,
                handleRestorePending: true,
                folderName: handle.name || "",
                message: "RE-PICK THE LOCAL FOLDER TO RESTORE ACCESS"
            });
        }

        const tracks = await buildLocalLibraryTracks(handle);
        return buildLocalRestoreResult({
            tracks,
            folderName: handle.name || "",
            handleRestoreSupported: true,
            handleRestorePending: false,
            message: tracks.length > 0
                ? `LOCAL FOLDER READY [${String(tracks.length).padStart(3, "0")} FILES]`
                : "THE SAVED LOCAL FOLDER HAS NO SUPPORTED AUDIO FILES"
        });
    } catch (error) {
        console.error("Failed to restore local library:", error);
        clearLocalLibraryObjectUrls();
        return buildLocalRestoreResult({
            handleRestoreSupported: true,
            handleRestorePending: true,
            message: "RE-PICK THE LOCAL FOLDER TO RESTORE ACCESS"
        });
    }
}

function savePlayerState(state) {
    try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (error) {
        console.error("Failed to save player state:", error);
    }
}

function updateVisualizerConfig(config) {
    const previousMode = visualizerConfig.mode;
    visualizerConfig = {
        ...visualizerConfig,
        ...config
    };

    syncActiveCanvas();

    if (visualizerConfig.mode === "milkdrop" &&
        (previousMode !== "milkdrop" || milkdropHostCanvas !== milkdropCanvas || !milkdropReady)) {
        activateMilkdropForCurrentHost();
    }
}

function setEqualizerBand(index, gain) {
    if (index < 0 || index >= equalizerGains.length) {
        return getEqualizerDebugState();
    }

    const normalizedGain = Math.max(-12, Math.min(12, Number(gain) || 0));
    equalizerGains[index] = normalizedGain;
    applyEqualizerGains(equalizerGains);
    return getEqualizerDebugState();
}

function applyEqualizerState(gains) {
    if (!Array.isArray(gains)) {
        return getEqualizerDebugState();
    }

    equalizerGains = EQUALIZER_FREQUENCIES.map((_, index) => Number(gains[index]) || 0);
    applyEqualizerGains(equalizerGains);
    return getEqualizerDebugState();
}

function applyEqualizerGains(gains) {
    equalizerGains = EQUALIZER_FREQUENCIES.map((_, index) => {
        const input = Array.isArray(gains) ? gains[index] : 0;
        return Math.max(-12, Math.min(12, Number(input) || 0));
    });

    equalizerFilters.forEach((filter, index) => {
        filter.gain.value = equalizerGains[index];
    });
}

function resetEqualizer() {
    equalizerGains = EQUALIZER_FREQUENCIES.map(() => 0);
    applyEqualizerGains(equalizerGains);
    return getEqualizerDebugState();
}

function getEqualizerDebugState() {
    return {
        audioContextState: audioContext ? audioContext.state : "missing",
        graphConnected,
        sourceExists: Boolean(sourceNode),
        filterCount: equalizerFilters.length,
        gains: [...equalizerGains],
        isPlaying: Boolean(engineAudioElement && !engineAudioElement.paused),
        currentSrc: engineAudioElement?.currentSrc || ""
    };
}

function getPalette() {
    return THEME_PALETTES[visualizerConfig.theme] || THEME_PALETTES.amber;
}

function amplify(value) {
    const intensity = Math.max(0.25, Math.min(1.5, Number(visualizerConfig.intensity) || 0.8));
    return Math.min(255, value * (0.65 + intensity));
}

function updateFrequencyBars(dataArray, bufferLength, palette) {
    for (let i = 0; i < 16; i++) {
        const bar = document.getElementById(`freq-${i}`);
        if (!bar) {
            continue;
        }

        const dataIndex = Math.floor((i / 16) * bufferLength);
        const value = amplify(dataArray[dataIndex] || 0);
        const height = Math.max(5, (value / 255) * 100);

        bar.style.height = `${height}%`;
        bar.style.background = value > 170 ? palette.primary : value > 90 ? palette.secondary : palette.tertiary;
        bar.style.opacity = value > 170 ? "1" : value > 90 ? "0.85" : "0.65";
        bar.style.boxShadow = value > 190 ? `0 0 12px ${palette.primary}` : "none";
    }
}

function startVisualization() {
    function draw() {
        animationId = requestAnimationFrame(draw);

        syncActiveCanvas();

        if (!canvas) {
            return;
        }

        const width = canvas.width;
        const height = canvas.height;
        const palette = getPalette();

        if (!analyser || !isVisualizerActive) {
            if (visualizerConfig.mode === "milkdrop") {
                drawMilkdropFallback(width, height, palette, "MILKDROP_READY");
                return;
            }

            canvasCtx.fillStyle = palette.bg;
            canvasCtx.fillRect(0, 0, width, height);
            drawGrid(width, height, palette);
            drawIdleVisualization(width, height, palette);
            return;
        }

        const bufferLength = analyser.frequencyBinCount;
        const frequencyData = new Uint8Array(bufferLength);
        const waveformData = new Uint8Array(bufferLength);
        analyser.getByteFrequencyData(frequencyData);
        analyser.getByteTimeDomainData(waveformData);

        updateFrequencyBars(frequencyData, bufferLength, palette);

        if (visualizerConfig.mode === "milkdrop") {
            if (milkdropVisualizer && milkdropReady) {
                try {
                    milkdropVisualizer.render();
                    return;
                } catch (error) {
                    console.error("Milkdrop render failed:", error);
                }
            }

            drawMilkdropFallback(width, height, palette, "MILKDROP_UNAVAILABLE");
            return;
        }

        canvasCtx.fillStyle = palette.bg;
        canvasCtx.fillRect(0, 0, width, height);

        drawGrid(width, height, palette);

        switch (visualizerConfig.mode) {
            case "orbital":
                drawOrbital(width, height, frequencyData, palette);
                break;
            case "wave":
                drawWave(width, height, waveformData, palette);
                break;
            case "pulse":
                drawPulse(width, height, frequencyData, waveformData, palette);
                break;
            default:
                drawTerminal(width, height, frequencyData, waveformData, palette);
                break;
        }
    }

    draw();
}

function drawMilkdropFallback(width, height, palette, label) {
    if (!twoDimensionalCtx || !twoDimensionalCanvas) {
        return;
    }

    twoDimensionalCanvas.width = width;
    twoDimensionalCanvas.height = height;
    twoDimensionalCtx.fillStyle = "#000000";
    twoDimensionalCtx.fillRect(0, 0, width, height);
    twoDimensionalCtx.strokeStyle = `${palette.secondary}55`;
    twoDimensionalCtx.strokeRect(8, 8, Math.max(width - 16, 0), Math.max(height - 16, 0));
    twoDimensionalCtx.font = '14px "Courier New", monospace';
    twoDimensionalCtx.fillStyle = palette.tertiary;
    twoDimensionalCtx.textAlign = "center";
    twoDimensionalCtx.fillText(label, width / 2, Math.max(height / 2, 18));
}

function drawGrid(width, height, palette) {
    const gridSize = 24;
    canvasCtx.strokeStyle = `${palette.muted}55`;
    canvasCtx.lineWidth = 1;

    for (let x = 0; x < width; x += gridSize) {
        canvasCtx.beginPath();
        canvasCtx.moveTo(x, 0);
        canvasCtx.lineTo(x, height);
        canvasCtx.stroke();
    }

    for (let y = 0; y < height; y += gridSize) {
        canvasCtx.beginPath();
        canvasCtx.moveTo(0, y);
        canvasCtx.lineTo(width, y);
        canvasCtx.stroke();
    }
}

function drawIdleVisualization(width, height, palette) {
    const centerX = width / 2;
    const centerY = height / 2;
    const time = Date.now() * 0.001;

    canvasCtx.font = '14px "Courier New", monospace';
    canvasCtx.fillStyle = palette.muted;
    canvasCtx.textAlign = "center";
    canvasCtx.fillText("STANDBY_MODE", centerX, centerY - 22);

    const pulseSize = 4 + Math.sin(time * 2) * 2;
    canvasCtx.beginPath();
    canvasCtx.arc(centerX, centerY + 12, pulseSize, 0, Math.PI * 2);
    canvasCtx.fillStyle = palette.primary;
    canvasCtx.shadowColor = palette.primary;
    canvasCtx.shadowBlur = 12;
    canvasCtx.fill();
    canvasCtx.shadowBlur = 0;
}

function drawTerminal(width, height, frequencyData, waveformData, palette) {
    drawWave(width, height, waveformData, palette, true);
    drawBars(width, height, frequencyData, palette, 28, 0.42);
    drawPeakMeter(width, height, frequencyData, palette);
}

function drawWave(width, height, waveformData, palette, includeCenterLine = false) {
    const centerY = height / 2;
    const sliceWidth = width / waveformData.length;

    canvasCtx.beginPath();
    canvasCtx.strokeStyle = palette.secondary;
    canvasCtx.lineWidth = 2;
    canvasCtx.shadowColor = palette.secondary;
    canvasCtx.shadowBlur = 8;

    let x = 0;
    for (let i = 0; i < waveformData.length; i++) {
        const value = (waveformData[i] - 128) / 128;
        const amplified = value * (height * (0.16 + Number(visualizerConfig.intensity) * 0.12));
        const y = centerY + amplified;

        if (i === 0) {
            canvasCtx.moveTo(x, y);
        } else {
            canvasCtx.lineTo(x, y);
        }

        x += sliceWidth;
    }

    canvasCtx.stroke();
    canvasCtx.shadowBlur = 0;

    if (includeCenterLine) {
        canvasCtx.beginPath();
        canvasCtx.strokeStyle = `${palette.secondary}44`;
        canvasCtx.lineWidth = 1;
        canvasCtx.moveTo(0, centerY);
        canvasCtx.lineTo(width, centerY);
        canvasCtx.stroke();
    }
}

function drawBars(width, height, frequencyData, palette, barCount, heightRatio) {
    const barWidth = (width / barCount) - 4;
    const maxBarHeight = height * heightRatio;

    for (let i = 0; i < barCount; i++) {
        const dataIndex = Math.floor((i / barCount) * frequencyData.length);
        const value = amplify(frequencyData[dataIndex] || 0);
        const barHeight = (value / 255) * maxBarHeight;
        const x = i * (barWidth + 4);
        const y = height - barHeight - 6;

        const fill = value > 175 ? palette.primary : value > 90 ? palette.secondary : palette.tertiary;
        canvasCtx.fillStyle = fill;
        canvasCtx.fillRect(x, y, barWidth, barHeight);

        if (value > 190) {
            canvasCtx.shadowColor = fill;
            canvasCtx.shadowBlur = 10;
            canvasCtx.fillRect(x, y, barWidth, 6);
            canvasCtx.shadowBlur = 0;
        }
    }
}

function drawPeakMeter(width, height, frequencyData, palette) {
    const avgAmplitude = frequencyData.reduce((a, b) => a + b, 0) / frequencyData.length;
    const peakLevel = Math.min(1, amplify(avgAmplitude) / 255);
    const meterWidth = 110;
    const meterHeight = 8;
    const x = width - meterWidth - 12;
    const y = 12;

    canvasCtx.fillStyle = palette.surface;
    canvasCtx.fillRect(x, y, meterWidth, meterHeight);

    let fill = palette.tertiary;
    if (peakLevel > 0.7) {
        fill = palette.primary;
    }
    if (peakLevel > 0.9) {
        fill = palette.clip;
    }

    canvasCtx.fillStyle = fill;
    canvasCtx.fillRect(x, y, meterWidth * peakLevel, meterHeight);

    canvasCtx.strokeStyle = palette.muted;
    canvasCtx.strokeRect(x, y, meterWidth, meterHeight);

    canvasCtx.font = '10px "Courier New", monospace';
    canvasCtx.fillStyle = palette.text;
    canvasCtx.textAlign = "right";
    canvasCtx.fillText("LVL", x - 5, y + 7);
}

function drawOrbital(width, height, frequencyData, palette) {
    const centerX = width / 2;
    const centerY = height / 2;
    const baseRadius = Math.min(width, height) * 0.18;
    const barCount = 56;

    canvasCtx.save();
    canvasCtx.translate(centerX, centerY);

    for (let i = 0; i < barCount; i++) {
        const angle = (Math.PI * 2 * i) / barCount;
        const dataIndex = Math.floor((i / barCount) * frequencyData.length);
        const value = amplify(frequencyData[dataIndex] || 0);
        const barLength = 20 + (value / 255) * (height * 0.18);
        const color = value > 170 ? palette.primary : value > 90 ? palette.secondary : palette.tertiary;

        canvasCtx.save();
        canvasCtx.rotate(angle);
        canvasCtx.strokeStyle = color;
        canvasCtx.lineWidth = 3;
        canvasCtx.shadowColor = color;
        canvasCtx.shadowBlur = value > 170 ? 10 : 0;
        canvasCtx.beginPath();
        canvasCtx.moveTo(baseRadius, 0);
        canvasCtx.lineTo(baseRadius + barLength, 0);
        canvasCtx.stroke();
        canvasCtx.restore();
    }

    canvasCtx.beginPath();
    canvasCtx.arc(0, 0, baseRadius - 14, 0, Math.PI * 2);
    canvasCtx.strokeStyle = `${palette.secondary}88`;
    canvasCtx.lineWidth = 2;
    canvasCtx.stroke();

    canvasCtx.beginPath();
    canvasCtx.arc(0, 0, 8 + Math.sin(Date.now() * 0.005) * 2, 0, Math.PI * 2);
    canvasCtx.fillStyle = palette.primary;
    canvasCtx.shadowColor = palette.primary;
    canvasCtx.shadowBlur = 16;
    canvasCtx.fill();
    canvasCtx.shadowBlur = 0;
    canvasCtx.restore();
}

function drawPulse(width, height, frequencyData, waveformData, palette) {
    const avgAmplitude = frequencyData.reduce((a, b) => a + b, 0) / frequencyData.length;
    const radius = 40 + (amplify(avgAmplitude) / 255) * Math.min(width, height) * 0.18;
    const centerX = width / 2;
    const centerY = height / 2;

    const gradient = canvasCtx.createRadialGradient(centerX, centerY, 10, centerX, centerY, radius);
    gradient.addColorStop(0, `${palette.primary}cc`);
    gradient.addColorStop(0.5, `${palette.secondary}88`);
    gradient.addColorStop(1, `${palette.bg}00`);

    canvasCtx.fillStyle = gradient;
    canvasCtx.beginPath();
    canvasCtx.arc(centerX, centerY, radius, 0, Math.PI * 2);
    canvasCtx.fill();

    drawWave(width, height, waveformData, palette);
    drawPeakMeter(width, height, frequencyData, palette);
}

window.initializeAudioVisualizer = initializeAudioVisualizer;
window.initializeAudioEngine = initializeAudioEngine;
window.initializeMilkdrop = initializeMilkdrop;
window.loadAndPlayAudio = loadAndPlayAudio;
window.playAudio = playAudio;
window.pauseAudio = pauseAudio;
window.pauseVisualizer = pauseVisualizer;
window.resumeVisualizer = resumeVisualizer;
window.getCurrentTime = getCurrentTime;
window.getDuration = getDuration;
window.setCurrentTime = setCurrentTime;
window.setVolume = setVolume;
window.getBoundingClientRect = getBoundingClientRect;
window.loadPlayerState = loadPlayerState;
window.savePlayerState = savePlayerState;
window.registerLocalLibraryPickerCallback = registerLocalLibraryPickerCallback;
window.beginLocalMusicFolderPick = beginLocalMusicFolderPick;
window.pickLocalMusicFolder = pickLocalMusicFolder;
window.restoreLocalLibrary = restoreLocalLibrary;
window.updateVisualizerConfig = updateVisualizerConfig;
window.setMilkdropActive = setMilkdropActive;
window.resizeMilkdrop = resizeMilkdrop;
window.nextMilkdropPreset = nextMilkdropPreset;
window.randomMilkdropPreset = randomMilkdropPreset;
window.loadMilkdropPresetFromJson = loadMilkdropPresetFromJson;
window.getMilkdropPresetState = getMilkdropPresetState;
window.setEqualizerBand = setEqualizerBand;
window.applyEqualizerState = applyEqualizerState;
window.resetEqualizer = resetEqualizer;
window.getEqualizerDebugState = getEqualizerDebugState;
