using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SteamAccountSwitcher
{
    public class MainForm : Form
    {
        private readonly SteamService _steam;
        private readonly AppConfig _config;
        private List<SteamAccount> _accounts = new List<SteamAccount>();
        private List<SteamGame> _games = new List<SteamGame>();
        private List<GameCardControl> _allCards = new List<GameCardControl>();
        private bool _isSwitching;

        private Panel _headerPanel;
        private PictureBox _appIconPic;
        private Label _lblAppTitle;
        private Label _lblActiveAccount;
        private Panel _activeDot;
        private ComboBox _cmbQuickSwitch;
        private ModernButton _btnQuickSwitch;
        private ModernButton _btnRefresh;
        private ModernButton _btnLang;

        private Panel _toolbarPanel;
        private Label _lblSearchCaption;
        private TextBox _txtSearch;
        private CheckBox _chkShowUtils;
        private CheckBox _chkReplaceUrl;
        private CheckBox _chkSilent;
        private ModernButton _btnCreateAll;
        private ModernButton _btnOpenDesktop;
        private ModernButton _btnAppShortcut;

        private DoubleBufferedPanel _cardsHost;
        private Label _lblEmpty;

        private Panel _statusPanel;
        private Label _lblStatus;
        private ToolTip _tip;
        private Bitmap _appIconBmp;
        private Icon _windowIcon;

        public MainForm()
        {
            _steam = new SteamService();
            _config = ConfigStore.Load();
            Loc.ApplyFromConfig(_config);

            Text = "Steam Account Switcher";
            Size = new Size(1060, 680);
            MinimumSize = new Size(940, 500);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.CanvasBg;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;

            try
            {
                IconHelper.EnsureAppIcon();
                if (File.Exists(IconHelper.AppIconPath))
                {
                    _windowIcon = new Icon(IconHelper.AppIconPath);
                    Icon = _windowIcon;
                }
            }
            catch { }

            BuildUI();
            HandleCreated += delegate { Theme.ApplyDarkTitleBar(Handle); };
            Load += delegate { RefreshAllData(Loc.T("Pronto.", "Ready.")); };
            Resize += delegate { LayoutCards(); };
            FormClosing += OnFormClosingGuard;
        }

        private void OnFormClosingGuard(object sender, FormClosingEventArgs e)
        {
            if (_isSwitching && e.CloseReason == CloseReason.UserClosing)
            {
                MessageBox.Show(this,
                    Loc.T(
                        "Attendi il completamento del cambio account Steam prima di chiudere l'app.",
                        "Please wait for the Steam account switch to finish before closing the app."),
                    Loc.T("Cambio account in corso", "Account switch in progress"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                e.Cancel = true;
            }
        }

        private void BuildUI()
        {
            _tip = new ToolTip();

            // HEADER
            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 74,
                BackColor = Theme.HeaderBg
            };

            _appIconBmp = IconHelper.DrawAppIconBitmap(44);
            _appIconPic = new PictureBox
            {
                Image = _appIconBmp,
                SizeMode = PictureBoxSizeMode.Zoom,
                Bounds = new Rectangle(18, 15, 42, 42)
            };
            _headerPanel.Controls.Add(_appIconPic);

            _lblAppTitle = new Label
            {
                Text = "Steam Account Switcher",
                Font = Theme.FontTitle,
                ForeColor = Theme.TextPrimary,
                Bounds = new Rectangle(72, 12, 320, 28),
                AutoEllipsis = true
            };
            _headerPanel.Controls.Add(_lblAppTitle);

            _activeDot = new Panel
            {
                Bounds = new Rectangle(74, 46, 9, 9),
                BackColor = Theme.StatusOffline
            };
            _activeDot.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.Clear(Theme.HeaderBg);
                using (SolidBrush br = new SolidBrush(_activeDot.ForeColor))
                    e.Graphics.FillEllipse(br, 0, 0, 8, 8);
            };
            _headerPanel.Controls.Add(_activeDot);

            _lblActiveAccount = new Label
            {
                Text = Loc.T("Rilevamento Steam...", "Detecting Steam..."),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Bounds = new Rectangle(89, 42, 380, 18),
                AutoEllipsis = true
            };
            _headerPanel.Controls.Add(_lblActiveAccount);

            _btnLang = new ModernButton
            {
                Text = Loc.IsItalian ? "IT" : "EN",
                NormalColor = Theme.NeutralBtn,
                HoverColor = Theme.NeutralBtnHover,
                Width = 44,
                Height = 32,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnLang.Click += OnToggleLanguageClicked;
            _headerPanel.Controls.Add(_btnLang);

            _btnRefresh = new ModernButton
            {
                Text = Loc.T("↻  Aggiorna", "↻  Refresh"),
                NormalColor = Theme.NeutralBtn,
                HoverColor = Theme.NeutralBtnHover,
                Width = 98,
                Height = 32,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnRefresh.Click += delegate { RefreshAllData(Loc.T("Dati aggiornati.", "Refreshed.")); };
            _headerPanel.Controls.Add(_btnRefresh);

            _btnQuickSwitch = new ModernButton
            {
                Text = Loc.T("Cambia ora", "Switch now"),
                NormalColor = Theme.AccentBlue,
                HoverColor = Theme.AccentBlueHover,
                ForeColor = Color.White,
                Width = 100,
                Height = 32,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnQuickSwitch.Click += OnQuickSwitchClicked;
            _headerPanel.Controls.Add(_btnQuickSwitch);

            _cmbQuickSwitch = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody,
                Width = 220,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Math.Max(22, Theme.FontBody.Height + 6)
            };
            _cmbQuickSwitch.DrawItem += DrawQuickSwitchItem;
            _headerPanel.Controls.Add(_cmbQuickSwitch);

            _headerPanel.Resize += delegate { PositionHeaderRight(); };

            // TOOLBAR
            _toolbarPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Theme.ToolbarBg
            };

            _lblSearchCaption = new Label
            {
                Text = Loc.T("Cerca", "Search"),
                Font = Theme.FontSmallBold,
                ForeColor = Theme.TextSecondary,
                BackColor = Theme.ToolbarBg,
                AutoSize = true,
                Location = new Point(18, 18)
            };
            _toolbarPanel.Controls.Add(_lblSearchCaption);

            Panel searchWrap = new Panel
            {
                Bounds = new Rectangle(64, 11, 156, 30),
                BackColor = Theme.InputBg
            };
            searchWrap.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.InputBorder))
                    e.Graphics.DrawRectangle(pen, 0, 0, searchWrap.Width - 1, searchWrap.Height - 1);
            };
            _txtSearch = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody,
                Bounds = new Rectangle(8, 6, 140, 20)
            };
            _txtSearch.TextChanged += delegate { ApplyCardFilter(true); };
            searchWrap.Controls.Add(_txtSearch);
            _toolbarPanel.Controls.Add(searchWrap);

            _chkShowUtils = new CheckBox
            {
                Text = Loc.T("Mostra utility", "Show tools"),
                ForeColor = Theme.TextSecondary,
                Font = Theme.FontSmall,
                AutoSize = true,
                Location = new Point(234, 17),
                Cursor = Cursors.Hand
            };
            _chkShowUtils.CheckedChanged += delegate { ApplyCardFilter(true); };
            _toolbarPanel.Controls.Add(_chkShowUtils);

            _chkReplaceUrl = new CheckBox
            {
                Text = Loc.T("Rimuovi .url", "Remove .url"),
                ForeColor = Theme.TextSecondary,
                Font = Theme.FontSmall,
                AutoSize = true,
                Checked = _config.ReplaceSteamUrl,
                Location = new Point(336, 17),
                Cursor = Cursors.Hand
            };
            _chkReplaceUrl.CheckedChanged += delegate
            {
                _config.ReplaceSteamUrl = _chkReplaceUrl.Checked;
                if (!ConfigStore.Save(_config))
                    SetStatus(Loc.T("Avviso: impossibile salvare config.json.", "Warning: could not save config.json."));
            };
            _toolbarPanel.Controls.Add(_chkReplaceUrl);

            _chkSilent = new CheckBox
            {
                Text = Loc.T("Steam nel tray", "Start in tray"),
                ForeColor = Theme.TextSecondary,
                Font = Theme.FontSmall,
                AutoSize = true,
                Checked = _config.StartSteamSilent,
                Location = new Point(436, 17),
                Cursor = Cursors.Hand
            };
            _chkSilent.CheckedChanged += delegate
            {
                _config.StartSteamSilent = _chkSilent.Checked;
                if (!ConfigStore.Save(_config))
                    SetStatus(Loc.T("Avviso: impossibile salvare config.json.", "Warning: could not save config.json."));
            };
            _toolbarPanel.Controls.Add(_chkSilent);

            _btnAppShortcut = new ModernButton
            {
                Text = Loc.T("Icona app", "App icon"),
                NormalColor = Theme.NeutralBtn,
                HoverColor = Theme.NeutralBtnHover,
                Width = 84,
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnAppShortcut.Click += delegate
            {
                try
                {
                    IconHelper.EnsureAppIcon();
                    string p = ShortcutHelper.CreateAppShortcutOnDesktop(IconHelper.AppIconPath);
                    SetStatus(Loc.T("Collegamento app creato sul Desktop: ", "App shortcut created on Desktop: ") + Path.GetFileName(p));
                }
                catch (Exception ex)
                {
                    Logger.Error("Errore creazione collegamento app", ex);
                    MessageBox.Show(this, Loc.T("Impossibile creare il collegamento:\n", "Unable to create shortcut:\n") + ex.Message, Loc.T("Errore", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            _toolbarPanel.Controls.Add(_btnAppShortcut);

            _btnOpenDesktop = new ModernButton
            {
                Text = Loc.T("Cartella app", "App folder"),
                NormalColor = Theme.NeutralBtn,
                HoverColor = Theme.NeutralBtnHover,
                Width = 90,
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnOpenDesktop.Click += delegate
            {
                try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
            };
            _toolbarPanel.Controls.Add(_btnOpenDesktop);

            _btnCreateAll = new ModernButton
            {
                Text = Loc.T("Crea tutti", "Create all"),
                NormalColor = Theme.AccentBlue,
                HoverColor = Theme.AccentBlueHover,
                ForeColor = Color.White,
                Width = 104,
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _btnCreateAll.Click += OnCreateAllClicked;
            _toolbarPanel.Controls.Add(_btnCreateAll);

            _toolbarPanel.Resize += delegate { PositionToolbarRight(); };

            // STATUS BAR
            _statusPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                BackColor = Theme.HeaderBg
            };
            _lblStatus = new Label
            {
                Text = Loc.T("Pronto.", "Ready."),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 16, 0)
            };
            _statusPanel.Controls.Add(_lblStatus);

            // CARDS HOST
            _cardsHost = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.CanvasBg,
                Padding = new Padding(18, 14, 18, 14)
            };
            _lblEmpty = new Label
            {
                Text = Loc.T("Nessun gioco trovato.", "No games found."),
                Font = Theme.FontSection,
                ForeColor = Theme.TextMuted,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };
            _cardsHost.Controls.Add(_lblEmpty);

            Controls.Add(_cardsHost);
            Controls.Add(_toolbarPanel);
            Controls.Add(_headerPanel);
            Controls.Add(_statusPanel);

            ApplyStaticLocalization();
            PositionHeaderRight();
            PositionToolbarRight();
        }

        private void ApplyStaticLocalization()
        {
            _btnLang.Text = Loc.IsItalian ? "IT" : "EN";
            _tip.SetToolTip(_btnLang, Loc.T("Cambia lingua (IT / EN)", "Switch language (IT / EN)"));
            _btnRefresh.Text = Loc.T("↻  Aggiorna", "↻  Refresh");
            _btnQuickSwitch.Text = Loc.T("Cambia ora", "Switch now");

            _lblSearchCaption.Text = Loc.T("Cerca", "Search");
            _chkShowUtils.Text = Loc.T("Mostra utility", "Show tools");
            _chkReplaceUrl.Text = Loc.T("Rimuovi .url", "Remove .url");
            _chkSilent.Text = Loc.T("Steam nel tray", "Start in tray");
            _btnAppShortcut.Text = Loc.T("Icona app", "App icon");
            _btnOpenDesktop.Text = Loc.T("Cartella app", "App folder");
            _btnCreateAll.Text = Loc.T("Crea tutti", "Create all");

            _tip.SetToolTip(_chkReplaceUrl, Loc.T(
                "Se attivo, sposta il vecchio collegamento .url di Steam in backup_url\\ quando crei il nuovo collegamento.",
                "When enabled, moves the original Steam .url shortcut to backup_url\\ when creating the new shortcut."));
            _tip.SetToolTip(_chkSilent, Loc.T(
                "Se attivo, quando cambia account avvia Steam minimizzato nell'area di notifica (-silent).",
                "When enabled, starts Steam minimized to the system tray (-silent) when switching accounts."));
            _tip.SetToolTip(_btnAppShortcut, Loc.T(
                "Crea un collegamento sul Desktop per aprire Steam Account Switcher",
                "Create a Desktop shortcut to open Steam Account Switcher"));
            _tip.SetToolTip(_btnCreateAll, Loc.T(
                "Crea o aggiorna sul Desktop i collegamenti di tutti i giochi con un account assegnato",
                "Create or update Desktop shortcuts for all games with an assigned account"));

            _btnLang.Invalidate();
            _btnRefresh.Invalidate();
            _btnQuickSwitch.Invalidate();
            _btnAppShortcut.Invalidate();
            _btnOpenDesktop.Invalidate();
            _btnCreateAll.Invalidate();
        }

        private void OnToggleLanguageClicked(object sender, EventArgs e)
        {
            _config.Language = Loc.Toggle();
            ConfigStore.Save(_config);
            ApplyStaticLocalization();
            UpdateStatusHeader();
            PopulateQuickSwitch();
            foreach (GameCardControl card in _allCards)
            {
                card.ApplyLocalization(_accounts);
            }
            ApplyCardFilter(false);
            SetStatus(Loc.T("Lingua impostata: Italiano", "Language set: English"));
        }

        private void PositionHeaderRight()
        {
            int right = _headerPanel.ClientSize.Width - 18;
            _btnLang.SetBounds(right - _btnLang.Width, 21, _btnLang.Width, 32);
            _btnRefresh.SetBounds(_btnLang.Left - 8 - _btnRefresh.Width, 21, _btnRefresh.Width, 32);
            _btnQuickSwitch.SetBounds(_btnRefresh.Left - 8 - _btnQuickSwitch.Width, 21, _btnQuickSwitch.Width, 32);
            _cmbQuickSwitch.SetBounds(_btnQuickSwitch.Left - 8 - _cmbQuickSwitch.Width, 23, _cmbQuickSwitch.Width, _cmbQuickSwitch.ItemHeight + 6);

            int maxTitleW = Math.Max(80, _cmbQuickSwitch.Left - 14 - _lblAppTitle.Left);
            int maxStatusW = Math.Max(80, _cmbQuickSwitch.Left - 14 - _lblActiveAccount.Left);
            _lblAppTitle.Width = Math.Min(320, maxTitleW);
            _lblActiveAccount.Width = Math.Min(420, maxStatusW);
        }

        private void PositionToolbarRight()
        {
            int right = _toolbarPanel.ClientSize.Width - 18;
            _btnOpenDesktop.SetBounds(right - _btnOpenDesktop.Width, 11, _btnOpenDesktop.Width, 30);
            _btnAppShortcut.SetBounds(_btnOpenDesktop.Left - 8 - _btnAppShortcut.Width, 11, _btnAppShortcut.Width, 30);
            _btnCreateAll.SetBounds(_btnAppShortcut.Left - 8 - _btnCreateAll.Width, 11, _btnCreateAll.Width, 30);
        }

        private void DrawQuickSwitchItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            AccountComboItem item = _cmbQuickSwitch.Items[e.Index] as AccountComboItem;
            if (item == null) return;

            bool isEditBox = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            bool selected = !isEditBox && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(46, 74, 102) : Theme.InputBg;
            using (SolidBrush br = new SolidBrush(bg))
                e.Graphics.FillRectangle(br, e.Bounds);

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color dotCol = item.IsActive ? Theme.StatusOnline : Theme.TextMuted;
            using (SolidBrush dotBr = new SolidBrush(dotCol))
                e.Graphics.FillEllipse(dotBr, e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - 7) / 2, 7, 7);

            Rectangle textRect = new Rectangle(e.Bounds.X + 21, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 25), e.Bounds.Height);
            Color fg = _cmbQuickSwitch.Enabled ? Theme.TextPrimary : Theme.TextMuted;
            TextRenderer.DrawText(e.Graphics, item.DisplayText, Theme.FontBody, textRect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        private void ClearCards()
        {
            foreach (GameCardControl old in _allCards)
            {
                _cardsHost.Controls.Remove(old);
                old.Dispose();
            }
            _allCards.Clear();
        }

        private void UpdateStatusHeader()
        {
            if (!_steam.IsSteamFound)
            {
                _lblActiveAccount.Text = Loc.T("Steam non trovato su questo PC.", "Steam not found on this PC.");
                _activeDot.ForeColor = Theme.DangerHover;
                _activeDot.Invalidate();
                return;
            }

            bool running = _steam.IsSteamRunning();
            SteamAccount active = null;
            foreach (SteamAccount a in _accounts)
            {
                if (a.IsActive) { active = a; break; }
            }

            if (active != null)
            {
                _lblActiveAccount.Text = running
                    ? Loc.F("Steam attivo  •  Account: {0}", "Steam running  •  Account: {0}", active.ShortLabel)
                    : Loc.F("Steam chiuso  •  Ultimo account: {0}", "Steam closed  •  Last account: {0}", active.ShortLabel);
                _activeDot.ForeColor = running ? Theme.StatusOnline : Theme.StatusOffline;
            }
            else
            {
                _lblActiveAccount.Text = running
                    ? Loc.T("Steam attivo  •  Nessun account rilevato", "Steam running  •  No account detected")
                    : Loc.T("Steam chiuso  •  Nessun account salvato", "Steam closed  •  No saved account");
                _activeDot.ForeColor = Theme.StatusOffline;
            }
            _activeDot.Invalidate();
        }

        private void PopulateQuickSwitch()
        {
            string prevSel = null;
            AccountComboItem curItem = _cmbQuickSwitch.SelectedItem as AccountComboItem;
            if (curItem != null) prevSel = curItem.AccountName;

            _cmbQuickSwitch.Items.Clear();
            int quickSel = -1;
            int prevIdx = -1;
            for (int i = 0; i < _accounts.Count; i++)
            {
                SteamAccount acc = _accounts[i];
                _cmbQuickSwitch.Items.Add(new AccountComboItem
                {
                    AccountName = acc.AccountName,
                    DisplayText = acc.DisplayLabel,
                    IsActive = acc.IsActive
                });
                if (!acc.IsActive && quickSel == -1)
                    quickSel = i;
                if (!string.IsNullOrEmpty(prevSel) && string.Equals(acc.AccountName, prevSel, StringComparison.OrdinalIgnoreCase))
                    prevIdx = i;
            }
            if (_cmbQuickSwitch.Items.Count > 0)
                _cmbQuickSwitch.SelectedIndex = prevIdx >= 0 ? prevIdx : (quickSel >= 0 ? quickSel : 0);
            _btnQuickSwitch.Enabled = !_isSwitching && _accounts.Count > 0;
        }

        private void RefreshAllData(string statusMessage)
        {
            if (IsDisposed || Disposing) return;

            _steam.DetectSteam();
            if (!_steam.IsSteamFound)
            {
                _accounts.Clear();
                _games.Clear();
                ClearCards();
                _cmbQuickSwitch.Items.Clear();
                _btnQuickSwitch.Enabled = false;
                UpdateStatusHeader();
                _lblEmpty.Text = Loc.T("Installazione di Steam non trovata.", "Steam installation not found.");
                _lblEmpty.Visible = true;
                SetStatus(Loc.T("Installazione di Steam non trovata nel registro.", "Steam installation not found in registry."));
                return;
            }

            _accounts = _steam.GetAccounts();
            _games = _steam.GetInstalledGames();

            UpdateStatusHeader();
            PopulateQuickSwitch();
            RebuildAllCards();
            ApplyCardFilter(false);

            int visibleGames = 0;
            foreach (SteamGame g in _games)
            {
                if (!g.IsRedistributable || _chkShowUtils.Checked) visibleGames++;
            }
            SetStatus(Loc.F(
                "{0}  |  {1} giochi rilevati  •  {2} account Steam trovati",
                "{0}  |  {1} games detected  •  {2} Steam accounts found",
                statusMessage, visibleGames, _accounts.Count));
        }

        private void RebuildAllCards()
        {
            _cardsHost.SuspendLayout();
            ClearCards();

            // Single WScript.Shell scan for all Desktop .lnk shortcuts
            Dictionary<string, string> shortcutMap = ShortcutHelper.GetAllExistingShortcutsByAppId();

            foreach (SteamGame game in _games)
            {
                string assigned;
                _config.GameAccounts.TryGetValue(game.AppId, out assigned);
                string existingShortcut;
                shortcutMap.TryGetValue(game.AppId, out existingShortcut);

                GameCardControl card = new GameCardControl(game, _accounts, assigned, existingShortcut);
                card.AccountChanged += OnCardAccountChanged;
                card.CreateShortcutClicked += OnCardCreateShortcut;
                card.LaunchClicked += OnCardLaunch;
                card.RemoveShortcutClicked += OnCardRemoveShortcut;
                card.SetLaunchEnabled(!_isSwitching);

                _allCards.Add(card);
                _cardsHost.Controls.Add(card);
            }

            _cardsHost.ResumeLayout(true);
        }

        private void ApplyCardFilter(bool resetScroll)
        {
            string query = (_txtSearch.Text ?? "").Trim().ToLowerInvariant();
            bool showUtils = _chkShowUtils.Checked;

            _cardsHost.SuspendLayout();
            if (resetScroll)
            {
                _cardsHost.AutoScrollPosition = Point.Empty;
            }

            int visibleCount = 0;
            foreach (GameCardControl card in _allCards)
            {
                bool matchesUtil = !card.Game.IsRedistributable || showUtils;
                bool matchesSearch = string.IsNullOrEmpty(query) ||
                    card.Game.Name.ToLowerInvariant().IndexOf(query) >= 0 ||
                    card.Game.AppId.IndexOf(query) >= 0;

                bool show = matchesUtil && matchesSearch;
                card.Visible = show;
                if (show) visibleCount++;
            }

            if (visibleCount == 0)
            {
                _lblEmpty.Text = string.IsNullOrEmpty(query)
                    ? Loc.T("Nessun gioco Steam installato trovato.", "No installed Steam games found.")
                    : Loc.T("Nessun gioco corrisponde alla ricerca.", "No games match your search.");
                _lblEmpty.Visible = true;
            }
            else
            {
                _lblEmpty.Visible = false;
            }

            LayoutCards();
            _cardsHost.ResumeLayout(true);
            // Re-run once after ResumeLayout so scrollbar visibility reflects the final content height
            LayoutCards();
        }

        private void LayoutCards()
        {
            if (_cardsHost == null) return;

            int visibleCount = 0;
            foreach (GameCardControl card in _allCards)
            {
                if (card.Visible) visibleCount++;
            }

            int contentHeight = 28 + visibleCount * (96 + 10);
            bool needsScrollbar = contentHeight > _cardsHost.ClientSize.Height;
            int scrollbarPad = needsScrollbar ? SystemInformation.VerticalScrollBarWidth : 0;

            int left = 18;
            int width = Math.Max(600, _cardsHost.ClientSize.Width - 36 - (needsScrollbar ? 4 : 0));
            if (_cardsHost.VerticalScroll.Visible)
                width = Math.Max(600, _cardsHost.ClientSize.Width - 36 - 4);
            else if (scrollbarPad > 0 && _cardsHost.Width - _cardsHost.ClientSize.Width < scrollbarPad)
                width = Math.Max(600, _cardsHost.ClientSize.Width - 36 - scrollbarPad);

            int y = 14 + _cardsHost.AutoScrollPosition.Y;

            foreach (GameCardControl card in _allCards)
            {
                if (!card.Visible) continue;
                card.SetBounds(left, y, width, card.Height);
                y += card.Height + 10;
            }

            if (_lblEmpty != null && _lblEmpty.Visible)
            {
                _lblEmpty.SetBounds(20, 60, Math.Max(100, _cardsHost.ClientSize.Width - 40), 40);
            }
        }

        private void SetSwitchingState(bool switching)
        {
            _isSwitching = switching;
            _btnQuickSwitch.Enabled = !switching && _accounts.Count > 0;
            foreach (GameCardControl card in _allCards)
            {
                card.SetLaunchEnabled(!switching);
            }
        }

        private void OnCardAccountChanged(GameCardControl card, string accountName)
        {
            if (string.IsNullOrEmpty(accountName))
                _config.GameAccounts.Remove(card.Game.AppId);
            else
                _config.GameAccounts[card.Game.AppId] = accountName;

            if (!ConfigStore.Save(_config))
            {
                SetStatus(Loc.T("Avviso: impossibile salvare config.json.", "Warning: could not save config.json."));
                return;
            }

            SteamAccount acc = _steam.FindAccountByName(accountName);
            string label;
            if (string.IsNullOrEmpty(accountName))
                label = Loc.T("account attuale", "current account");
            else if (acc != null)
                label = acc.ShortLabel;
            else
                label = accountName + Loc.T(" (non trovato)", " (not found)");

            SetStatus(Loc.F("Salvato: {0} → {1}", "Saved: {0} → {1}", card.Game.Name, label));
        }

        private void OnCardCreateShortcut(GameCardControl card)
        {
            try
            {
                bool removeUrl = _chkReplaceUrl.Checked;
                if (!removeUrl)
                {
                    string existingUrl = ShortcutHelper.FindExistingSteamUrlForAppId(card.Game.AppId);
                    if (!string.IsNullOrEmpty(existingUrl))
                    {
                        DialogResult ans = MessageBox.Show(this,
                            Loc.F(
                                "Sul Desktop esiste già il collegamento Steam originale \"{0}\".\n\nVuoi spostarlo nella cartella backup_url\\ così sul Desktop rimane un solo collegamento?",
                                "The original Steam shortcut \"{0}\" already exists on your Desktop.\n\nDo you want to move it to backup_url\\ so only one shortcut remains on the Desktop?",
                                Path.GetFileName(existingUrl)),
                            Loc.T("Collegamento esistente", "Existing shortcut"),
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);
                        if (ans == DialogResult.Yes)
                            removeUrl = true;
                    }
                }

                string assignedName = card.SelectedAccountName;
                SteamAccount acc = _steam.FindAccountByName(assignedName);
                string iconPath = IconHelper.ResolveGameIcon(_steam.SteamPath, card.Game);
                string lnkPath = ShortcutHelper.CreateGameShortcut(card.Game, acc, iconPath, removeUrl);

                card.UpdateShortcutStatus(lnkPath);
                SetStatus(Loc.F("Collegamento creato sul Desktop: {0}", "Shortcut created on Desktop: {0}", Path.GetFileName(lnkPath)));
            }
            catch (Exception ex)
            {
                Logger.Error("Errore creazione collegamento per " + card.Game.Name, ex);
                MessageBox.Show(this, Loc.T("Errore durante la creazione del collegamento:\n", "Error creating shortcut:\n") + ex.Message, Loc.T("Errore", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnCreateAllClicked(object sender, EventArgs e)
        {
            List<SteamGame> targets = new List<SteamGame>();
            bool anyUrlExists = false;

            foreach (SteamGame game in _games)
            {
                string assignedName;
                if (_config.GameAccounts.TryGetValue(game.AppId, out assignedName) && !string.IsNullOrEmpty(assignedName))
                {
                    targets.Add(game);
                    if (!_chkReplaceUrl.Checked && !anyUrlExists &&
                        !string.IsNullOrEmpty(ShortcutHelper.FindExistingSteamUrlForAppId(game.AppId)))
                    {
                        anyUrlExists = true;
                    }
                }
            }

            if (targets.Count == 0)
            {
                MessageBox.Show(this,
                    Loc.T(
                        "Assegna prima un account Steam ad almeno un gioco dal menu a tendina.",
                        "Assign a Steam account to at least one game using the dropdown first."),
                    Loc.T("Nessun gioco assegnato", "No games assigned"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            bool removeUrl = _chkReplaceUrl.Checked;
            if (!removeUrl && anyUrlExists)
            {
                DialogResult ans = MessageBox.Show(this,
                    Loc.T(
                        "Uno o più giochi hanno già un collegamento .url originale di Steam sul Desktop.\n\nVuoi spostarli nella cartella backup_url\\ così restano solo i nuovi collegamenti?",
                        "One or more games already have an original Steam .url shortcut on your Desktop.\n\nDo you want to move them to backup_url\\ so only the new shortcuts remain?"),
                    Loc.T("Collegamenti esistenti", "Existing shortcuts"),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (ans == DialogResult.Yes)
                    removeUrl = true;
            }

            int created = 0;
            Dictionary<string, GameCardControl> cardByApp = new Dictionary<string, GameCardControl>(StringComparer.OrdinalIgnoreCase);
            foreach (GameCardControl c in _allCards)
                cardByApp[c.Game.AppId] = c;

            foreach (SteamGame game in targets)
            {
                try
                {
                    string assignedName;
                    _config.GameAccounts.TryGetValue(game.AppId, out assignedName);
                    SteamAccount acc = _steam.FindAccountByName(assignedName);
                    string iconPath = IconHelper.ResolveGameIcon(_steam.SteamPath, game);
                    string lnkPath = ShortcutHelper.CreateGameShortcut(game, acc, iconPath, removeUrl);

                    GameCardControl card;
                    if (cardByApp.TryGetValue(game.AppId, out card))
                        card.UpdateShortcutStatus(lnkPath);

                    created++;
                }
                catch (Exception ex)
                {
                    Logger.Error("Errore creazione batch per " + game.Name, ex);
                }
            }

            SetStatus(Loc.F("Creati/aggiornati {0} collegamenti sul Desktop.", "Created/updated {0} Desktop shortcuts.", created));
        }

        private void OnCardRemoveShortcut(GameCardControl card)
        {
            if (ShortcutHelper.RemoveGameShortcut(card.Game.AppId))
            {
                card.UpdateShortcutStatus(null);
                SetStatus(Loc.T("Collegamento rimosso per ", "Shortcut removed for ") + card.Game.Name);
            }
        }

        private void OnCardLaunch(GameCardControl card)
        {
            if (_isSwitching) return;

            string assignedName = card.SelectedAccountName;
            SteamAccount target = _steam.FindAccountByName(assignedName);

            if (target == null || !_steam.NeedsAccountSwitch(target))
            {
                SwitchResult r = _steam.SwitchAccountAndLaunchGame(target, card.Game.AppId, _config.ShutdownTimeoutSeconds, null, _config.StartSteamSilent);
                if (r.Busy)
                    SetStatus(r.Message ?? Loc.T("Cambio account già in corso...", "Account switch already in progress..."));
                else if (r.Success)
                    SetStatus(Loc.T("Avvio di ", "Launching ") + card.Game.Name + "...");
                else
                    MessageBox.Show(this, Loc.T("Errore avvio gioco:\n", "Error launching game:\n") + r.Error, Loc.T("Errore", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!Program.ConfirmCloseRunningGame(this, _steam, target))
            {
                SetStatus(Loc.T("Cambio account annullato (gioco Steam in esecuzione).", "Account switch cancelled (Steam game running)."));
                return;
            }

            SetSwitchingState(true);
            SwitchToastForm toast = new SwitchToastForm(
                Loc.T("Avvio di ", "Launching ") + card.Game.Name,
                Loc.T("Preparazione cambio verso ", "Preparing switch to ") + target.ShortLabel + "...",
                card.Game.IconPath ?? card.Game.SquareImagePath,
                this);
            toast.Show(this);
            toast.RunWork(
                delegate (Action<string> status)
                {
                    return _steam.SwitchAccountAndLaunchGame(target, card.Game.AppId, _config.ShutdownTimeoutSeconds, status, _config.StartSteamSilent);
                },
                delegate (SwitchResult res)
                {
                    if (IsDisposed || Disposing) return;
                    SetSwitchingState(false);
                    if (res.Busy)
                        RefreshAllData(res.Message ?? Loc.T("Cambio account già in corso.", "Account switch already in progress."));
                    else if (res.Success)
                        RefreshAllData(Loc.F("Avviato {0} con {1}", "Launched {0} with {1}", card.Game.Name, target.ShortLabel));
                    else
                        RefreshAllData(Loc.T("Errore: ", "Error: ") + (res.Error ?? Loc.T("Operazione fallita", "Operation failed")));
                });
        }

        private void OnQuickSwitchClicked(object sender, EventArgs e)
        {
            if (_isSwitching) return;

            AccountComboItem item = _cmbQuickSwitch.SelectedItem as AccountComboItem;
            if (item == null || string.IsNullOrEmpty(item.AccountName)) return;

            SteamAccount target = _steam.FindAccountByName(item.AccountName);
            if (target == null) return;

            if (!_steam.NeedsAccountSwitch(target) && _steam.IsSteamRunning())
            {
                SetStatus(Loc.T("Steam è già collegato con ", "Steam is already signed in as ") + target.ShortLabel);
                return;
            }

            if (!Program.ConfirmCloseRunningGame(this, _steam, target))
            {
                SetStatus(Loc.T("Cambio account annullato (gioco Steam in esecuzione).", "Account switch cancelled (Steam game running)."));
                return;
            }

            SetSwitchingState(true);
            SwitchToastForm toast = new SwitchToastForm(
                Loc.T("Cambio account Steam", "Switching Steam account"),
                Loc.T("Passaggio a ", "Switching to ") + target.ShortLabel + "...",
                IconHelper.AppIconPath,
                this);
            toast.Show(this);
            toast.RunWork(
                delegate (Action<string> status)
                {
                    return _steam.SwitchAccountAndLaunchGame(target, null, _config.ShutdownTimeoutSeconds, status, _config.StartSteamSilent);
                },
                delegate (SwitchResult res)
                {
                    if (IsDisposed || Disposing) return;
                    SetSwitchingState(false);
                    if (res.Busy)
                        RefreshAllData(res.Message ?? Loc.T("Cambio account già in corso.", "Account switch already in progress."));
                    else if (res.Success)
                        RefreshAllData(Loc.T("Passato a ", "Switched to ") + target.ShortLabel);
                    else
                        RefreshAllData(Loc.T("Errore: ", "Error: ") + (res.Error ?? Loc.T("Operazione fallita", "Operation failed")));
                });
        }

        private void SetStatus(string text)
        {
            if (IsDisposed || Disposing) return;
            _lblStatus.Text = text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_tip != null)
                {
                    _tip.Dispose();
                    _tip = null;
                }
                if (_appIconBmp != null)
                {
                    _appIconBmp.Dispose();
                    _appIconBmp = null;
                }
                if (_windowIcon != null)
                {
                    _windowIcon.Dispose();
                    _windowIcon = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
