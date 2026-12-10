using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;

namespace LumnWin {
    public class TrackInfo {
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string CoverUrl { get; set; }
        public Bitmap CoverBitmap { get; set; }
        public BitmapImage CoverWpfImage { get; set; }
        public ColorPalette Palette { get; set; }
        public bool IsPlaying { get; set; }
        public string CoverStatus { get; set; }
        public double DurationSeconds { get; set; }

        public TrackInfo() {
            Title = "Sin reproducción";
            Artist = "Spotify no detectado";
            Album = "";
            IsPlaying = false;
            Palette = Presets.Synthwave;
            CoverStatus = "Esperando reproducción...";
            DurationSeconds = 180.0;
        }
    }

    public delegate void TimelineSyncHandler(double positionSeconds, double durationSeconds, bool isPlaying);

    public class SpotifyTracker {
        public event Action<TrackInfo> TrackChanged;
        public event Action<bool> PlaybackStatusChanged;
        public event TimelineSyncHandler TimelineSynced;

        private TrackInfo _currentTrack = new TrackInfo();
        public TrackInfo CurrentTrack { get { return _currentTrack; } }

        public bool HasPlayingSong {
            get {
                return _currentTrack != null && _currentTrack.IsPlaying && !string.IsNullOrEmpty(_currentTrack.Title) && (_lastRawTitle == null || !_lastRawTitle.StartsWith("DEMO:"));
            }
        }

        public void CheckNow() {
            CheckSpotifyState(null);
        }

        public bool HasActiveSession {
            get {
                return _currentSmtcSession != null || (_smtcManager != null && _smtcManager.GetCurrentSession() != null);
            }
        }

        private Timer _pollTimer;
        private string _lastRawTitle = "";
        private bool _isPolling = false;

        private GlobalSystemMediaTransportControlsSessionManager _smtcManager;
        private GlobalSystemMediaTransportControlsSession _currentSmtcSession;
        private bool _isSmtcActive = false;
        public bool IsSmtcActive { get { return _isSmtcActive; } }

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        private const byte VK_MEDIA_PREV_TRACK = 0xB1;
        private const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        static SpotifyTracker() {
            try {
                // Enable modern TLS protocols (TLS 1.2, TLS 1.3, TLS 1.1)
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 /* Tls12 */ | 
                                                       (SecurityProtocolType)12288 /* Tls13 */ | 
                                                       SecurityProtocolType.Tls11 | 
                                                       SecurityProtocolType.Tls;
                ServicePointManager.ServerCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) => true;
            } catch { }
        }

        public SpotifyTracker() {
            // Fast poll every 100ms for zero latency and instant sync
            _pollTimer = new Timer(CheckSpotifyState, null, 100, 100);
            ThreadPool.QueueUserWorkItem(_ => InitSMTC());
        }

        private void InitSMTC() {
            try {
                var op = GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                op.Completed = new AsyncOperationCompletedHandler<GlobalSystemMediaTransportControlsSessionManager>((info, status) => {
                    try {
                        if (status == AsyncStatus.Completed) {
                            _smtcManager = info.GetResults();
                            CheckSpotifyState(null);
                        }
                    } catch { }
                });
            } catch { }
        }

        private bool IsSpotifySession(GlobalSystemMediaTransportControlsSession s) {
            if (s == null) return false;
            try {
                string id = s.SourceAppUserModelId ?? "";
                return id.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0;
            } catch {
                return false;
            }
        }

        private GlobalSystemMediaTransportControlsSession FindActiveSession() {
            if (_smtcManager == null) return null;
            try {
                // 1. Check if current active session is Spotify
                var curr = _smtcManager.GetCurrentSession();
                if (curr != null && IsSpotifySession(curr)) {
                    return curr;
                }

                // 2. Check all sessions in case Spotify is running in background
                var all = _smtcManager.GetSessions();
                if (all != null) {
                    foreach (var s in all) {
                        if (IsSpotifySession(s)) {
                            return s;
                        }
                    }
                }

                // 3. Fallback to current session (e.g. browser music, edge, chrome)
                return curr;
            } catch {
                return null;
            }
        }

        private bool _isFetchingMedia = false;
        private DateTime _lastMediaFetch = DateTime.MinValue;

        private void CheckSmtcMedia(GlobalSystemMediaTransportControlsSession session) {
            if (session == null || _isFetchingMedia) return;
            if ((DateTime.Now - _lastMediaFetch).TotalMilliseconds < 200) return;

            _isFetchingMedia = true;
            _lastMediaFetch = DateTime.Now;

            try {
                var mediaOp = session.TryGetMediaPropertiesAsync();
                mediaOp.Completed = new AsyncOperationCompletedHandler<GlobalSystemMediaTransportControlsSessionMediaProperties>((info, status) => {
                    try {
                        if (status == AsyncStatus.Completed) {
                            var media = info.GetResults();
                            if (media != null && !string.IsNullOrEmpty(media.Title)) {
                                string title = media.Title.Trim();
                                string artist = string.IsNullOrEmpty(media.Artist) ? "Spotify" : media.Artist.Trim();
                                string album = media.AlbumTitle ?? "";

                                string key = artist + " - " + title;
                                if (key != _lastRawTitle) {
                                    _lastRawTitle = key;
                                    ParseAndLoadTrack(title, artist, album);
                                }
                            }
                        }
                    } catch { }
                    finally {
                        _isFetchingMedia = false;
                    }
                });
            } catch {
                _isFetchingMedia = false;
            }
        }

        private void RefreshSmtcTimeline(GlobalSystemMediaTransportControlsSession session) {
            try {
                if (session == null) return;
                var timeline = session.GetTimelineProperties();
                var pb = session.GetPlaybackInfo();

                if (timeline != null && pb != null) {
                    bool isPlaying = (pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
                    double pos = timeline.Position.TotalSeconds;
                    double dur = timeline.EndTime.TotalSeconds;

                    double elapsed = 0.0;
                    if (isPlaying) {
                        elapsed = (DateTime.Now - timeline.LastUpdatedTime.LocalDateTime).TotalSeconds;
                        if (elapsed < 0.0 || elapsed > 30.0) elapsed = 0.0;
                    }
                    double exactPos = pos + elapsed;

                    if (dur > 1.0) {
                        _currentTrack.DurationSeconds = dur;
                    }

                    if (TimelineSynced != null) {
                        TimelineSynced(exactPos, dur, isPlaying);
                    }

                    if (_currentTrack.IsPlaying != isPlaying) {
                        _currentTrack.IsPlaying = isPlaying;
                        _currentTrack.CoverStatus = isPlaying ? "Reproduciendo" : "Pausado";
                        if (PlaybackStatusChanged != null) {
                            PlaybackStatusChanged(isPlaying);
                        }
                    }
                }
            } catch { }
        }

        public void PlayPause() {
            keybd_event(VK_MEDIA_PLAY_PAUSE, 0, 0, UIntPtr.Zero);
            keybd_event(VK_MEDIA_PLAY_PAUSE, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public void NextTrack() {
            keybd_event(VK_MEDIA_NEXT_TRACK, 0, 0, UIntPtr.Zero);
            keybd_event(VK_MEDIA_NEXT_TRACK, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public void PreviousTrack() {
            keybd_event(VK_MEDIA_PREV_TRACK, 0, 0, UIntPtr.Zero);
            keybd_event(VK_MEDIA_PREV_TRACK, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public void SetDemoTrack(string title, string artist, string album, ColorPalette palette, string coverUrl = null) {
            var demo = new TrackInfo {
                Title = title,
                Artist = artist,
                Album = album,
                CoverUrl = coverUrl,
                Palette = palette,
                IsPlaying = true,
                CoverStatus = "Cargando demo..."
            };

            // Immediate procedural cover
            using (var bmp = ColorExtractor.GenerateProceduralCover(title, artist, palette)) {
                demo.CoverBitmap = (Bitmap)bmp.Clone();
                demo.CoverWpfImage = BitmapToBitmapImage(bmp);
            }

            _currentTrack = demo;
            _lastRawTitle = "DEMO:" + title + artist;

            if (TrackChanged != null) {
                TrackChanged(demo);
            }

            if (!string.IsNullOrEmpty(coverUrl)) {
                ThreadPool.QueueUserWorkItem(_ => FetchCoverAndNotify(demo, coverUrl));
            }
        }

        private void CheckSpotifyState(object state) {
            if (_isPolling) return;
            _isPolling = true;

            try {
                var session = FindActiveSession();
                if (session != null) {
                    _currentSmtcSession = session;
                    _isSmtcActive = true;
                    RefreshSmtcTimeline(session);
                    CheckSmtcMedia(session);
                    return;
                }

                _isSmtcActive = false;
                _currentSmtcSession = null;

                string foundTitle = null;

                // 1. Check native Spotify desktop processes directly
                try {
                    var spotifyProcs = Process.GetProcessesByName("spotify");
                    if (spotifyProcs != null && spotifyProcs.Length > 0) {
                        foreach (var p in spotifyProcs) {
                            try {
                                string t = p.MainWindowTitle;
                                if (!string.IsNullOrEmpty(t)) {
                                    string trimmed = t.Trim();
                                    if (trimmed != "Spotify" && trimmed != "Spotify Premium" && trimmed != "Spotify Free" &&
                                        !trimmed.StartsWith("Default IME") && !trimmed.StartsWith("MSCTFIME UI")) {
                                        foundTitle = trimmed;
                                        break;
                                    }
                                }
                            } catch { }
                        }
                    }
                } catch { }

                // 2. Scan all visible windows for Spotify Desktop & Web Players
                if (string.IsNullOrEmpty(foundTitle)) {
                    EnumWindows((hWnd, lParam) => {
                        if (!IsWindowVisible(hWnd)) return true;

                        StringBuilder sb = new StringBuilder(512);
                        GetWindowText(hWnd, sb, sb.Capacity);
                        string title = sb.ToString().Trim();

                        if (string.IsNullOrEmpty(title)) return true;

                        uint procId;
                        GetWindowThreadProcessId(hWnd, out procId);

                        try {
                            var proc = Process.GetProcessById((int)procId);
                            string procName = proc.ProcessName.ToLower();

                            if (procName == "spotify") {
                                if (title != "Spotify" && title != "Spotify Premium" && title != "Spotify Free" && 
                                    !title.StartsWith("Default IME") && !title.StartsWith("MSCTFIME UI")) {
                                    foundTitle = title;
                                    return false; // Found playing song
                                }
                            } else if (procName == "chrome" || procName == "msedge" || procName == "firefox" || procName == "brave") {
                                if (title.EndsWith(" - Spotify") || title.Contains(" • Spotify")) {
                                    foundTitle = title.Replace(" - Spotify", "").Replace(" • Spotify", "").Trim();
                                    return false;
                                } else if (title.EndsWith(" - YouTube Music")) {
                                    foundTitle = title.Replace(" - YouTube Music", "").Trim();
                                    return false;
                                } else if (title.EndsWith(" - YouTube") && !title.StartsWith("YouTube")) {
                                    foundTitle = title.Replace(" - YouTube", "").Trim();
                                    return false;
                                }
                            }
                        } catch { }

                        return true;
                    }, IntPtr.Zero);
                }

                if (string.IsNullOrEmpty(foundTitle)) {
                    // If in Demo mode and Spotify is not active, keep playing demo!
                    if (_lastRawTitle != null && _lastRawTitle.StartsWith("DEMO:")) {
                        return;
                    }

                    if (_currentTrack.IsPlaying) {
                        _currentTrack.IsPlaying = false;
                        _currentTrack.CoverStatus = "Pausado / Detenido";
                        if (PlaybackStatusChanged != null) PlaybackStatusChanged(false);
                    }
                    return;
                }

                if (foundTitle != _lastRawTitle) {
                    _lastRawTitle = foundTitle;
                    ParseAndLoadTrack(foundTitle);
                } else {
                    if (!_currentTrack.IsPlaying) {
                        _currentTrack.IsPlaying = true;
                        _currentTrack.CoverStatus = "Reproduciendo";
                        if (PlaybackStatusChanged != null) PlaybackStatusChanged(true);
                    }
                }
            } catch { }
            finally {
                _isPolling = false;
            }
        }

        public void ParseAndLoadTrack(string title, string artist, string album) {
            var palette = ColorExtractor.FromStringHash(artist + " - " + title);

            double duration = 180.0;
            if (_currentSmtcSession != null) {
                try {
                    var timeline = _currentSmtcSession.GetTimelineProperties();
                    if (timeline != null && timeline.EndTime.TotalSeconds > 10.0) {
                        duration = timeline.EndTime.TotalSeconds;
                    }
                } catch { }
            }

            var newTrack = new TrackInfo {
                Title = title,
                Artist = artist,
                Album = album,
                DurationSeconds = duration,
                IsPlaying = true,
                Palette = palette,
                CoverStatus = "Buscando carátula oficial..."
            };

            // 1. Generate immediate high-res procedural cover so UI is NEVER empty
            using (var procBmp = ColorExtractor.GenerateProceduralCover(title, artist, palette)) {
                newTrack.CoverBitmap = (Bitmap)procBmp.Clone();
                newTrack.CoverWpfImage = BitmapToBitmapImage(procBmp);
            }

            _currentTrack = newTrack;
            if (TrackChanged != null) {
                TrackChanged(newTrack);
            }

            // Immediately emit SMTC timeline right after track loads for 0 delay!
            if (_currentSmtcSession != null) {
                RefreshSmtcTimeline(_currentSmtcSession);
            }

            // 2. Fetch real artwork in background
            ThreadPool.QueueUserWorkItem(_ => SearchArtwork(newTrack));
        }

        private void ParseAndLoadTrack(string rawTitle) {
            string artist = "Spotify";
            string title = rawTitle;

            // Handle "Artist - Track" or "Track • Artist"
            if (rawTitle.Contains(" - ")) {
                var parts = rawTitle.Split(new string[] { " - " }, 2, StringSplitOptions.None);
                artist = parts[0].Trim();
                title = parts[1].Trim();
            } else if (rawTitle.Contains(" • ")) {
                var parts = rawTitle.Split(new string[] { " • " }, 2, StringSplitOptions.None);
                title = parts[0].Trim();
                artist = parts[1].Trim();
            }

            ParseAndLoadTrack(title, artist, "");
        }

        private string CleanSearchTerm(string text) {
            if (string.IsNullOrEmpty(text)) return "";
            // Remove features, remasters, deluxe, live tags
            string cleaned = Regex.Replace(text, @"\s*[\(\[](feat|ft|with|remaster|deluxe|live|official|audio|video|bonus)[\.\s\w\d-]*[\)\]]", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\s*-\s*(remaster|live|radio edit|deluxe|bonus track).*", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"[^\w\s\d]", " ");
            return Regex.Replace(cleaned, @"\s+", " ").Trim();
        }

        private void SearchArtwork(TrackInfo track) {
            string cleanTitle = CleanSearchTerm(track.Title);
            string cleanArtist = CleanSearchTerm(track.Artist);

            // Attempt 1: Deezer API with Clean Artist + Clean Title
            if (TrySearchDeezer(track, cleanArtist + " " + cleanTitle)) return;

            // Attempt 2: Deezer API with Title only
            if (!string.IsNullOrEmpty(cleanTitle) && TrySearchDeezer(track, cleanTitle)) return;

            // Attempt 3: iTunes Search API with Artist + Title
            if (TrySearchITunes(track, cleanArtist + " " + cleanTitle)) return;

            // Attempt 4: iTunes Search API with Title only
            if (!string.IsNullOrEmpty(cleanTitle) && TrySearchITunes(track, cleanTitle)) return;

            track.CoverStatus = "Carátula estilizada activa";
        }

        private bool TrySearchDeezer(TrackInfo track, string query) {
            try {
                string apiUrl = "https://api.deezer.com/search?q=" + Uri.EscapeDataString(query) + "&limit=1";
                string json = HttpGet(apiUrl);
                if (string.IsNullOrEmpty(json)) return false;

                string coverUrl = ExtractJsonValue(json, "cover_xl");
                if (string.IsNullOrEmpty(coverUrl)) coverUrl = ExtractJsonValue(json, "cover_big");
                if (string.IsNullOrEmpty(coverUrl)) coverUrl = ExtractJsonValue(json, "cover_medium");
                string albumName = ExtractJsonValue(json, "title");
                string durStr = ExtractJsonNumeric(json, "duration");
                if (!string.IsNullOrEmpty(durStr)) {
                    double d;
                    if (double.TryParse(durStr, out d) && d > 10) track.DurationSeconds = d;
                }

                if (!string.IsNullOrEmpty(coverUrl)) {
                    track.CoverUrl = coverUrl;
                    if (!string.IsNullOrEmpty(albumName)) track.Album = albumName;
                    FetchCoverAndNotify(track, coverUrl);
                    return true;
                }
            } catch { }
            return false;
        }

        private bool TrySearchITunes(TrackInfo track, string query) {
            try {
                string apiUrl = "https://itunes.apple.com/search?term=" + Uri.EscapeDataString(query) + "&media=music&entity=song&limit=1";
                string json = HttpGet(apiUrl);
                if (string.IsNullOrEmpty(json)) return false;

                string coverUrl = ExtractJsonValue(json, "artworkUrl100");
                string albumName = ExtractJsonValue(json, "collectionName");

                if (!string.IsNullOrEmpty(coverUrl)) {
                    // Upgrade resolution to 600x600
                    coverUrl = coverUrl.Replace("100x100bb.jpg", "600x600bb.jpg");
                    track.CoverUrl = coverUrl;
                    if (!string.IsNullOrEmpty(albumName)) track.Album = albumName;
                    FetchCoverAndNotify(track, coverUrl);
                    return true;
                }
            } catch { }
            return false;
        }

        private string HttpGet(string url) {
            try {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Lumn/1.0";
                request.Timeout = 4000;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                using (var response = (HttpWebResponse)request.GetResponse()) {
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) {
                        return reader.ReadToEnd();
                    }
                }
            } catch {
                return null;
            }
        }

        private void FetchCoverAndNotify(TrackInfo track, string coverUrl) {
            try {
                var request = (HttpWebRequest)WebRequest.Create(coverUrl);
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Lumn/1.0";
                request.Timeout = 5000;

                byte[] imgBytes;
                using (var response = request.GetResponse()) {
                    using (var stream = response.GetResponseStream()) {
                        using (var ms = new MemoryStream()) {
                            stream.CopyTo(ms);
                            imgBytes = ms.ToArray();
                        }
                    }
                }

                if (imgBytes != null && imgBytes.Length > 0) {
                    using (var bmpStream = new MemoryStream(imgBytes)) {
                        var bmp = new Bitmap(bmpStream);
                        track.CoverBitmap = (Bitmap)bmp.Clone();
                        track.Palette = ColorExtractor.ExtractFromBitmap(track.CoverBitmap);
                    }

                    // Create frozen BitmapImage for WPF
                    var wpfImg = new BitmapImage();
                    wpfImg.BeginInit();
                    wpfImg.CacheOption = BitmapCacheOption.OnLoad;
                    wpfImg.StreamSource = new MemoryStream(imgBytes);
                    wpfImg.EndInit();
                    wpfImg.Freeze();

                    track.CoverWpfImage = wpfImg;
                    track.CoverStatus = "🟢 Carátula oficial HD";

                    if (_currentTrack.Title == track.Title && TrackChanged != null) {
                        TrackChanged(track);
                    }
                }
            } catch (Exception ex) {
                track.CoverStatus = "Carátula estilizada (" + ex.Message + ")";
            }
        }

        private static BitmapImage BitmapToBitmapImage(Bitmap bmp) {
            using (var memory = new MemoryStream()) {
                bmp.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                memory.Position = 0;

                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.StreamSource = memory;
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                return bitmapImage;
            }
        }

        private static string ExtractJsonNumeric(string json, string key) {
            if (string.IsNullOrEmpty(json)) return null;
            var pattern = "\"" + key + "\"\\s*:\\s*([0-9.]+)";
            var match = Regex.Match(json, pattern);
            if (match.Success) return match.Groups[1].Value;
            return null;
        }

        private static string ExtractJsonValue(string json, string key) {
            if (string.IsNullOrEmpty(json)) return null;
            var pattern = "\"" + key + "\"\\s*:\\s*\"([^\"]+)\"";
            var match = Regex.Match(json, pattern);
            if (match.Success) {
                return match.Groups[1].Value.Replace("\\/", "/");
            }
            return null;
        }
    }
}
