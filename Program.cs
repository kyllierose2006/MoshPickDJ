using System;
using System.Collections.Generic;
using System.Data.SqlClient; // REQUIREMENT: Run 'Install-Package System.Data.SqlClient'
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TagLib; // REQUIREMENT: Run 'Install-Package TagLib.Sharp'
using NAudio.Wave; // REQUIREMENT: Run 'Install-Package NAudio'

namespace MoshPickDJ
{
    // ==========================================
    // 1. MODERN AUDIO ENGINE (NAudio)
    // ==========================================
    public class NAudioPlayer : IDisposable
    {
        private IWavePlayer _outputDevice;
        private AudioFileReader _audioFile;

        public void Open(string filePath)
        {
            try
            {
                Close(); // Clean up previous file

                _audioFile = new AudioFileReader(filePath);
                _outputDevice = new WaveOutEvent();
                _outputDevice.Init(_audioFile);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not play file.\nError: {ex.Message}", "Audio Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void Play()
        {
            if (_outputDevice != null && _outputDevice.PlaybackState != PlaybackState.Playing)
            {
                _outputDevice.Play();
            }
        }

        public void Pause()
        {
            if (_outputDevice != null && _outputDevice.PlaybackState == PlaybackState.Playing)
            {
                _outputDevice.Pause();
            }
        }

        public PlaybackState GetState()
        {
            return _outputDevice != null ? _outputDevice.PlaybackState : PlaybackState.Stopped;
        }

        public void Stop()
        {
            _outputDevice?.Stop();
            if (_audioFile != null) _audioFile.Position = 0; // Reset to start
        }

        public void Close()
        {
            _outputDevice?.Dispose();
            _outputDevice = null;
            _audioFile?.Dispose();
            _audioFile = null;
        }

        public int GetDuration()
        {
            return _audioFile != null ? (int)_audioFile.TotalTime.TotalSeconds : 0;
        }

        public int GetPosition()
        {
            return _audioFile != null ? (int)_audioFile.CurrentTime.TotalSeconds : 0;
        }

        public void Dispose()
        {
            Close();
        }
    }

    // ==========================================
    // 2. DATA MODELS
    // ==========================================
    public class SongMetadata
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string FilePath { get; set; }
        public int DurationSeconds { get; set; }

        public override string ToString() => $"{Title} - {Artist} ({FormatTime(DurationSeconds)})";

        public static string FormatTime(int seconds)
        {
            TimeSpan t = TimeSpan.FromSeconds(seconds);
            return t.ToString(@"m\:ss");
        }
    }

    public class SongRequest
    {
        public Guid RequestId { get; set; } = Guid.NewGuid();
        public SongMetadata Song { get; set; }
        public string RequesterName { get; set; }
    }

    // ==========================================
    // 3. DATABASE MANAGER
    // ==========================================
    public class SongDatabaseSQL
    {
        private string _connectionString = "";

        public SongDatabaseSQL()
        {
            string connString = "Server=DUTT;Database=MoshPickDB;Trusted_Connection=True;TrustServerCertificate=True;";

            if (TryConnection(connString))
            {
                _connectionString = connString;
            }
            else
            {
                _connectionString = "Server=(localdb)\\MSSQLLocalDB;Database=MoshPickDB;Trusted_Connection=True;TrustServerCertificate=True;";
            }

            try { InitializeTable(); } catch { }
        }

        private bool TryConnection(string connString)
        {
            try
            {
                var checkStr = connString.Replace("Database=MoshPickDB;", "Database=master;");
                using (var conn = new SqlConnection(checkStr))
                {
                    conn.Open();
                    return true;
                }
            }
            catch { return false; }
        }

        private void InitializeTable()
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                string sql = @"
                    IF NOT EXISTS (SELECT * FROM sysobjects WHERE name='Songs' AND xtype='U')
                    CREATE TABLE Songs (
                        Id UNIQUEIDENTIFIER PRIMARY KEY, 
                        Title NVARCHAR(100) NOT NULL, 
                        Artist NVARCHAR(100) NOT NULL, 
                        Album NVARCHAR(100), 
                        FilePath NVARCHAR(500),
                        DurationSeconds INT DEFAULT 0
                    )";
                using (var cmd = new SqlCommand(sql, conn)) cmd.ExecuteNonQuery();
            }
        }

        public void AddSong(SongMetadata song)
        {
            using (var conn = new SqlConnection(_connectionString))
            {
                conn.Open();
                string sql = "INSERT INTO Songs (Id, Title, Artist, Album, FilePath, DurationSeconds) VALUES (@Id, @Title, @Artist, @Album, @Path, @Dur)";
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", song.Id);
                    cmd.Parameters.AddWithValue("@Title", song.Title);
                    cmd.Parameters.AddWithValue("@Artist", song.Artist);
                    cmd.Parameters.AddWithValue("@Album", song.Album ?? "");
                    cmd.Parameters.AddWithValue("@Path", song.FilePath ?? "");
                    cmd.Parameters.AddWithValue("@Dur", song.DurationSeconds);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public List<SongMetadata> Search(string query)
        {
            var results = new List<SongMetadata>();
            try
            {
                using (var conn = new SqlConnection(_connectionString))
                {
                    conn.Open();
                    string sql = "SELECT * FROM Songs WHERE Title LIKE @q OR Artist LIKE @q";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@q", "%" + query + "%");
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                results.Add(new SongMetadata
                                {
                                    Id = (Guid)reader["Id"],
                                    Title = reader["Title"].ToString(),
                                    Artist = reader["Artist"].ToString(),
                                    Album = reader["Album"].ToString(),
                                    FilePath = reader["FilePath"].ToString(),
                                    DurationSeconds = reader["DurationSeconds"] != DBNull.Value ? (int)reader["DurationSeconds"] : 0
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { MessageBox.Show("Search Error: " + ex.Message); }
            return results;
        }
    }

    // ==========================================
    // 4. MAIN FORM
    // ==========================================
    public class MoshPickDJForm : Form
    {
        private SongDatabaseSQL songDb;
        private NAudioPlayer audioPlayer;
        private List<SongRequest> requestList = new List<SongRequest>();
        private SongRequest currentTrack = null;

        private System.Windows.Forms.Timer playbackTimer;

        // UI Components
        private Panel pnlNowPlaying, pnlQueue, pnlRequest;
        private FlowLayoutPanel flowQueueList;
        private Label lblNowPlayingTitle, lblNowPlayingArtist, lblNowPlayingRequester, lblNowPlayingTime;
        private ProgressBar progBar;
        private PictureBox pbAlbumArt;
        private Button btnPause, btnSkip;
        private System.Windows.Forms.TextBox txtSearch, txtInputName;
        private ListBox lstSearchResults;
        private Label lblSelectedSong;
        private SongMetadata selectedSongMetadata = null;

        public MoshPickDJForm()
        {
            this.Text = "MoshPickDJ Pro";
            this.Size = new Size(1150, 750);
            this.BackColor = Color.FromArgb(30, 30, 30);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ForeColor = Color.White;

            songDb = new SongDatabaseSQL();
            audioPlayer = new NAudioPlayer();

            playbackTimer = new System.Windows.Forms.Timer();
            playbackTimer.Interval = 1000;
            playbackTimer.Tick += PlaybackTimer_Tick;

            InitializeCustomUI();
        }

        private void PlaybackTimer_Tick(object sender, EventArgs e)
        {
            if (currentTrack == null) return;
            int currentSec = audioPlayer.GetPosition();
            int totalSec = currentTrack.Song.DurationSeconds;

            lblNowPlayingTime.Text = $"{SongMetadata.FormatTime(currentSec)} / {SongMetadata.FormatTime(totalSec)}";

            if (totalSec > 0)
            {
                int pct = (int)((double)currentSec / totalSec * 100);
                progBar.Value = Math.Min(100, Math.Max(0, pct));
            }

            if (currentSec >= totalSec && totalSec > 0)
            {
                playbackTimer.Stop();
                // Optional: Auto-play next could be triggered here
            }
        }

        private void InitializeCustomUI()
        {
            Label lblMainTitle = new Label { Text = "MoshPickDJ Pro", Font = new Font("Segoe UI", 28, FontStyle.Bold), AutoSize = true, ForeColor = Color.White };
            lblMainTitle.Location = new Point((this.ClientSize.Width - lblMainTitle.PreferredWidth) / 2, 20);
            this.Controls.Add(lblMainTitle);

            int pW = 340, pH = 550, space = 20, startY = 100;
            int startX = (this.ClientSize.Width - (pW * 3 + space * 2)) / 2;

            pnlNowPlaying = CreatePanel(startX, startY, pW, pH, "Now Playing");
            InitializeNowPlayingUI(pnlNowPlaying);
            this.Controls.Add(pnlNowPlaying);

            pnlQueue = CreatePanel(startX + pW + space, startY, pW, pH, "Request Queue");
            InitializeQueueUI(pnlQueue);
            this.Controls.Add(pnlQueue);

            pnlRequest = CreatePanel(startX + (pW + space) * 2, startY, pW, pH, "Library & Request");
            InitializeRequestUI(pnlRequest);
            this.Controls.Add(pnlRequest);
        }

        private Panel CreatePanel(int x, int y, int w, int h, string title)
        {
            Panel p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = Color.FromArgb(50, 50, 50) };
            Label l = new Label { Text = title, Font = new Font("Segoe UI", 14, FontStyle.Bold), Size = new Size(w, 40), TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 10), ForeColor = Color.LightGray };
            p.Controls.Add(l);
            return p;
        }

        private void InitializeNowPlayingUI(Panel p)
        {
            pbAlbumArt = new PictureBox { Size = new Size(200, 200), Location = new Point((p.Width - 200) / 2, 60), BackColor = Color.Black, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
            p.Controls.Add(pbAlbumArt);

            lblNowPlayingTitle = new Label { Text = "No Track Playing", Font = new Font("Segoe UI", 12, FontStyle.Bold), Size = new Size(p.Width, 30), Location = new Point(0, 270), TextAlign = ContentAlignment.MiddleCenter };
            lblNowPlayingArtist = new Label { Text = "Queue is empty", Font = new Font("Segoe UI", 10), Size = new Size(p.Width, 25), Location = new Point(0, 300), TextAlign = ContentAlignment.MiddleCenter };

            // NEW: Requester Label
            lblNowPlayingRequester = new Label { Text = "", Font = new Font("Segoe UI", 9, FontStyle.Italic), Size = new Size(p.Width, 20), Location = new Point(0, 325), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Cyan };

            lblNowPlayingTime = new Label { Text = "0:00 / 0:00", Font = new Font("Consolas", 12), Size = new Size(p.Width, 25), Location = new Point(0, 350), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.LightGray };
            progBar = new ProgressBar { Size = new Size(260, 10), Location = new Point((p.Width - 260) / 2, 380) };

            // NEW: Pause and Skip Buttons
            btnPause = new Button { Text = "PAUSE", Size = new Size(125, 45), Location = new Point(40, 410), BackColor = Color.Goldenrod, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            btnPause.Click += BtnPause_Click;

            btnSkip = new Button { Text = "NEXT >>", Size = new Size(125, 45), Location = new Point(175, 410), BackColor = Color.SeaGreen, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            btnSkip.Click += BtnSkip_Click;

            p.Controls.AddRange(new Control[] { lblNowPlayingTitle, lblNowPlayingArtist, lblNowPlayingRequester, lblNowPlayingTime, progBar, btnPause, btnSkip });
        }

        private void InitializeQueueUI(Panel p)
        {
            flowQueueList = new FlowLayoutPanel { Location = new Point(10, 60), Size = new Size(p.Width - 20, p.Height - 70), AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.FromArgb(60, 60, 60) };
            p.Controls.Add(flowQueueList);
        }

        private void InitializeRequestUI(Panel p)
        {
            int m = 15, w = p.Width - 30;
            Label l1 = new Label { Text = "Search Library:", Location = new Point(m, 60), AutoSize = true };

            txtSearch = new System.Windows.Forms.TextBox { Location = new Point(m, 80), Size = new Size(w, 25) };
            txtSearch.TextChanged += (s, e) => {
                lstSearchResults.Items.Clear();
                foreach (var song in songDb.Search(txtSearch.Text)) lstSearchResults.Items.Add(song);
            };

            lstSearchResults = new ListBox { Location = new Point(m, 110), Size = new Size(w, 100), BackColor = Color.FromArgb(70, 70, 70), ForeColor = Color.White };
            lstSearchResults.SelectedIndexChanged += (s, e) => {
                if (lstSearchResults.SelectedItem is SongMetadata sm)
                {
                    selectedSongMetadata = sm;
                    lblSelectedSong.Text = sm.ToString();
                }
            };

            Label l2 = new Label { Text = "Selected:", Location = new Point(m, 220), AutoSize = true, ForeColor = Color.Gray };
            lblSelectedSong = new Label { Text = "(None)", Location = new Point(m, 240), Size = new Size(w, 25), ForeColor = Color.Cyan, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            Label l3 = new Label { Text = "Your Name:", Location = new Point(m, 280), AutoSize = true };

            txtInputName = new System.Windows.Forms.TextBox { Location = new Point(m, 300), Size = new Size(w, 25) };

            Button btnReq = new Button { Text = "ADD TO QUEUE", Size = new Size(w, 40), Location = new Point(m, 340), BackColor = Color.SteelBlue, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            btnReq.Click += BtnRequest_Click;

            Button btnImport = new Button { Text = "+ Import MP3", Size = new Size(100, 25), Location = new Point(p.Width - 115, 15), BackColor = Color.DimGray, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8) };
            btnImport.Click += BtnImport_Click;

            p.Controls.AddRange(new Control[] { l1, txtSearch, lstSearchResults, l2, lblSelectedSong, l3, txtInputName, btnReq, btnImport });
        }

        // --- EVENTS ---

        private void BtnPause_Click(object sender, EventArgs e)
        {
            if (currentTrack == null) return;

            var state = audioPlayer.GetState();
            if (state == PlaybackState.Playing)
            {
                audioPlayer.Pause();
                btnPause.Text = "RESUME";
                playbackTimer.Stop();
            }
            else
            {
                audioPlayer.Play();
                btnPause.Text = "PAUSE";
                playbackTimer.Start();
            }
        }

        private void BtnSkip_Click(object sender, EventArgs e)
        {
            PlayNextTrack();
        }

        private void PlayNextTrack()
        {
            if (requestList.Count == 0)
            {
                MessageBox.Show("Queue is empty.");
                return;
            }

            playbackTimer.Stop();
            audioPlayer.Stop();

            currentTrack = requestList[0];
            requestList.RemoveAt(0);

            // Update UI
            lblNowPlayingTitle.Text = currentTrack.Song.Title;
            lblNowPlayingArtist.Text = currentTrack.Song.Artist;
            lblNowPlayingRequester.Text = "Requested by: " + currentTrack.RequesterName; // NEW
            lblNowPlayingTime.Text = $"0:00 / {SongMetadata.FormatTime(currentTrack.Song.DurationSeconds)}";
            progBar.Value = 0;
            btnPause.Text = "PAUSE"; // Reset Pause button

            // Load Album Art
            try
            {
                if (pbAlbumArt.Image != null) { var old = pbAlbumArt.Image; pbAlbumArt.Image = null; old.Dispose(); }

                var tfile = TagLib.File.Create(currentTrack.Song.FilePath);
                if (tfile.Tag.Pictures.Length > 0)
                {
                    using (var ms = new MemoryStream(tfile.Tag.Pictures[0].Data.Data)) pbAlbumArt.Image = Image.FromStream(ms);
                }
                else pbAlbumArt.Image = CreateDiscImage();
            }
            catch { pbAlbumArt.Image = CreateDiscImage(); }

            // Play
            if (System.IO.File.Exists(currentTrack.Song.FilePath))
            {
                audioPlayer.Open(currentTrack.Song.FilePath);
                audioPlayer.Play();
                playbackTimer.Start();
            }
            else MessageBox.Show("File not found: " + currentTrack.Song.FilePath);

            RenderQueue();
        }

        private void BtnImport_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "Audio Files|*.mp3;*.wav;*.aiff;*.wma";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        var tfile = TagLib.File.Create(ofd.FileName);
                        string title = tfile.Tag.Title;
                        if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileNameWithoutExtension(ofd.FileName);
                        string artist = tfile.Tag.FirstPerformer ?? "Unknown";

                        var newSong = new SongMetadata { Title = title, Artist = artist, FilePath = ofd.FileName, DurationSeconds = (int)tfile.Properties.Duration.TotalSeconds, Album = tfile.Tag.Album ?? "Imported" };
                        songDb.AddSong(newSong);
                        MessageBox.Show($"Imported: {title}");
                        txtSearch.Text = title;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Tag Read Error (Using basic info): " + ex.Message);
                    }
                }
            }
        }

        private void BtnRequest_Click(object sender, EventArgs e)
        {
            if (selectedSongMetadata == null || string.IsNullOrWhiteSpace(txtInputName.Text)) { MessageBox.Show("Select a song and enter your name."); return; }
            requestList.Add(new SongRequest { Song = selectedSongMetadata, RequesterName = txtInputName.Text });
            RenderQueue();
        }

        private void RemoveRequest(SongRequest req)
        {
            requestList.Remove(req);
            RenderQueue();
        }

        private Bitmap CreateDiscImage()
        {
            Bitmap bmp = new Bitmap(200, 200);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                using (var darkBrush = new SolidBrush(Color.FromArgb(20, 20, 20)))
                {
                    g.FillEllipse(darkBrush, 10, 10, 180, 180);
                }

                g.DrawEllipse(Pens.Black, 10, 10, 180, 180);
                g.FillEllipse(Brushes.OrangeRed, 70, 70, 60, 60);
                g.FillEllipse(Brushes.White, 95, 95, 10, 10);
            }
            return bmp;
        }

        private void RenderQueue()
        {
            flowQueueList.SuspendLayout();
            flowQueueList.Controls.Clear();
            int pos = 1;
            foreach (var req in requestList)
            {
                Panel card = new Panel { Size = new Size(flowQueueList.Width - 25, 60), BackColor = Color.White, ForeColor = Color.Black, Margin = new Padding(0, 0, 0, 5) };

                Label lPos = new Label { Text = pos++.ToString(), Font = new Font("Segoe UI", 12, FontStyle.Bold), Location = new Point(5, 15), Size = new Size(30, 30) };

                // NEW: Added Requester Name to List
                Label lInfo = new Label { Text = $"{req.Song.Title}\n{req.Song.Artist}\nReq: {req.RequesterName}", Location = new Point(40, 5), Size = new Size(180, 50), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 8) };

                Button btnDel = new Button { Text = "X", ForeColor = Color.Red, Font = new Font("Segoe UI", 9, FontStyle.Bold), Location = new Point(card.Width - 35, 18), Size = new Size(30, 25), FlatStyle = FlatStyle.Flat };
                btnDel.Click += (s, e) => RemoveRequest(req);

                card.Controls.AddRange(new Control[] { lPos, lInfo, btnDel });
                flowQueueList.Controls.Add(card);
            }
            flowQueueList.ResumeLayout();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            audioPlayer.Dispose();
            base.OnFormClosing(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MoshPickDJForm());
        }
    }
}