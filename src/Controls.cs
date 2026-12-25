using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SteamAccountSwitcher
{
    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
    }

    public class ModernButton : Button
    {
        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }

        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            NormalColor = Theme.NeutralBtn;
            HoverColor = Theme.NeutralBtnHover;
            BorderColor = Color.Transparent;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontSmallBold;
            CornerRadius = 6;
            Cursor = Cursors.Hand;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CardBg);

            Color fill = NormalColor;
            if (!Enabled)
            {
                fill = Color.FromArgb(40, 50, 62);
            }
            else if (_pressed)
            {
                fill = Color.FromArgb(
                    Math.Max(0, HoverColor.R - 20),
                    Math.Max(0, HoverColor.G - 20),
                    Math.Max(0, HoverColor.B - 20));
            }
            else if (_hover)
            {
                fill = HoverColor;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = IconHelper.RoundedRect(rect, CornerRadius))
            using (SolidBrush br = new SolidBrush(fill))
            {
                g.FillPath(br, path);
                if (BorderColor != Color.Transparent)
                {
                    using (Pen pen = new Pen(BorderColor, 1f))
                        g.DrawPath(pen, path);
                }
            }

            Color textCol = Enabled ? ForeColor : Color.FromArgb(110, 122, 134);
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, textCol, flags);
        }
    }

    public class AccountComboItem
    {
        public string AccountName { get; set; } // null = "Usa account attuale"
        public string DisplayText { get; set; }
        public bool IsActive { get; set; }

        public override string ToString()
        {
            return DisplayText ?? "";
        }
    }

    public class GameCardControl : Panel
    {
        public SteamGame Game { get; private set; }
        public bool HasShortcut { get; private set; }
        public string ShortcutPath { get; private set; }

        public event Action<GameCardControl, string> AccountChanged;
        public event Action<GameCardControl> CreateShortcutClicked;
        public event Action<GameCardControl> LaunchClicked;
        public event Action<GameCardControl> RemoveShortcutClicked;

        private PictureBox _pic;
        private Label _lblTitle;
        private Label _lblMeta;
        private Label _lblBadge;
        private Label _lblAccountHint;
        private ComboBox _cmbAccount;
        private ModernButton _btnShortcut;
        private ModernButton _btnLaunch;
        private ModernButton _btnRemove;
        private ToolTip _tip;
        private bool _suppressEvent;
        private bool _hover;
        private Bitmap _thumbBitmap;

        public GameCardControl(SteamGame game, List<SteamAccount> accounts, string assignedAccountName, string existingShortcutPath)
        {
            Game = game;
            ShortcutPath = existingShortcutPath;
            HasShortcut = !string.IsNullOrEmpty(existingShortcutPath);

            Height = 96;
            Margin = new Padding(0, 0, 0, 10);
            BackColor = Theme.CardBg;
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            BuildControls(accounts, assignedAccountName);
            LayoutCardControls();

            WireHoverRecursive(this);
        }

        private void WireHoverRecursive(Control ctrl)
        {
            ctrl.MouseEnter += delegate { SetHover(true); };
            ctrl.MouseLeave += delegate { CheckLeave(); };
            foreach (Control child in ctrl.Controls)
            {
                WireHoverRecursive(child);
            }
        }

        private void BuildControls(List<SteamAccount> accounts, string assignedAccountName)
        {
            _tip = new ToolTip();

            _pic = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.HeaderBg
            };
            LoadThumbnail();
            Controls.Add(_pic);

            _lblTitle = new Label
            {
                Text = Game.Name,
                Font = Theme.FontSection,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            Controls.Add(_lblTitle);

            string meta = "AppID " + Game.AppId;
            if (!string.IsNullOrEmpty(Game.SizeText))
                meta += "  •  " + Game.SizeText;
            if (Game.IsRedistributable)
                meta += "  •  Utility";

            _lblMeta = new Label
            {
                Text = meta,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent
            };
            Controls.Add(_lblMeta);

            _lblBadge = new Label
            {
                Font = Theme.FontSmallBold,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                BackColor = Color.Transparent
            };
            _lblBadge.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(_hover ? Theme.CardHoverBg : Theme.CardBg);
                Color pillBg = HasShortcut ? Theme.BadgeOkBg : Theme.BadgeMissingBg;
                Color pillFg = HasShortcut ? Theme.BadgeOkText : Theme.BadgeMissingText;
                RectangleF r = new RectangleF(0.5f, 0.5f, _lblBadge.Width - 1.5f, _lblBadge.Height - 1.5f);
                using (GraphicsPath p = IconHelper.RoundedRect(r, 10))
                using (SolidBrush br = new SolidBrush(pillBg))
                    e.Graphics.FillPath(br, p);
                TextRenderer.DrawText(e.Graphics, _lblBadge.Text, Theme.FontSmallBold, _lblBadge.ClientRectangle, pillFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            };
            Controls.Add(_lblBadge);

            _lblAccountHint = new Label
            {
                Text = Loc.T("Account assegnato", "Assigned account"),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent
            };
            Controls.Add(_lblAccountHint);

            _cmbAccount = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.InputBg,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Math.Max(22, Theme.FontBody.Height + 6)
            };
            _cmbAccount.DrawItem += DrawAccountItem;
            _cmbAccount.SelectedIndexChanged += delegate
            {
                if (_suppressEvent) return;
                AccountComboItem sel = _cmbAccount.SelectedItem as AccountComboItem;
                string val = sel != null ? sel.AccountName : null;
                if (AccountChanged != null) AccountChanged(this, val);
            };
            PopulateAccounts(accounts, assignedAccountName);
            Controls.Add(_cmbAccount);

            _btnShortcut = new ModernButton
            {
                NormalColor = Theme.AccentBlue,
                HoverColor = Theme.AccentBlueHover,
                ForeColor = Color.White,
                Height = 32
            };
            _btnShortcut.Click += delegate
            {
                if (CreateShortcutClicked != null) CreateShortcutClicked(this);
            };
            Controls.Add(_btnShortcut);

            _btnLaunch = new ModernButton
            {
                Text = Loc.T("▶  Avvia", "▶  Play"),
                NormalColor = Theme.PlayGreen,
                HoverColor = Theme.PlayGreenHover,
                ForeColor = Color.White,
                Height = 32
            };
            _btnLaunch.Click += delegate
            {
                if (LaunchClicked != null) LaunchClicked(this);
            };
            Controls.Add(_btnLaunch);

            _btnRemove = new ModernButton
            {
                Text = "✕",
                NormalColor = Theme.NeutralBtn,
                HoverColor = Theme.DangerHover,
                ForeColor = Theme.TextPrimary,
                Height = 32,
                Width = 34
            };
            _tip.SetToolTip(_btnRemove, Loc.T("Rimuovi collegamento dal Desktop", "Remove shortcut from Desktop"));
            _btnRemove.Click += delegate
            {
                if (RemoveShortcutClicked != null) RemoveShortcutClicked(this);
            };
            Controls.Add(_btnRemove);

            UpdateShortcutStatus(ShortcutPath);
        }

        public void SetLaunchEnabled(bool enabled)
        {
            _btnLaunch.Enabled = enabled;
            _btnLaunch.Invalidate();
        }

        private void DrawAccountItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            AccountComboItem item = _cmbAccount.Items[e.Index] as AccountComboItem;
            if (item == null) return;

            bool isEditBox = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
            bool selected = !isEditBox && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(46, 74, 102) : Theme.InputBg;
            using (SolidBrush br = new SolidBrush(bg))
                e.Graphics.FillRectangle(br, e.Bounds);

            int textX = e.Bounds.X + 8;
            if (!string.IsNullOrEmpty(item.AccountName))
            {
                Color dotCol = item.IsActive ? Theme.StatusOnline : Theme.TextMuted;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush dotBr = new SolidBrush(dotCol))
                    e.Graphics.FillEllipse(dotBr, e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - 7) / 2, 7, 7);
                textX += 13;
            }

            Rectangle textRect = new Rectangle(textX, e.Bounds.Y, Math.Max(0, e.Bounds.Width - (textX - e.Bounds.X) - 4), e.Bounds.Height);
            Color fg = !_cmbAccount.Enabled
                ? Theme.TextMuted
                : (string.IsNullOrEmpty(item.AccountName) ? Theme.TextSecondary : Theme.TextPrimary);
            TextRenderer.DrawText(e.Graphics, item.DisplayText, Theme.FontBody, textRect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        private void LoadThumbnail()
        {
            string[] candidates = new string[] { Game.HeaderImagePath, Game.SquareImagePath };
            foreach (string path in candidates)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                try
                {
                    _thumbBitmap = IconHelper.LoadBitmapUnlocked(path);
                    _pic.SizeMode = PictureBoxSizeMode.Zoom;
                    _pic.Image = _thumbBitmap;
                    return;
                }
                catch
                {
                    // Try next candidate
                }
            }

            _thumbBitmap = new Bitmap(160, 74);
            using (Graphics g = Graphics.FromImage(_thumbBitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (LinearGradientBrush lg = new LinearGradientBrush(
                    new Rectangle(0, 0, 160, 74),
                    Color.FromArgb(44, 65, 92),
                    Color.FromArgb(24, 36, 51),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillRectangle(lg, 0, 0, 160, 74);
                }
                string initial = !string.IsNullOrEmpty(Game.Name) ? Game.Name.Substring(0, 1).ToUpperInvariant() : "S";
                using (Font f = new Font("Segoe UI", 24, FontStyle.Bold))
                using (SolidBrush br = new SolidBrush(Theme.AccentCyan))
                {
                    SizeF sz = g.MeasureString(initial, f);
                    g.DrawString(initial, f, br, (160 - sz.Width) / 2, (74 - sz.Height) / 2);
                }
            }
            _pic.SizeMode = PictureBoxSizeMode.StretchImage;
            _pic.Image = _thumbBitmap;
        }

        public void PopulateAccounts(List<SteamAccount> accounts, string selectedAccountName)
        {
            _suppressEvent = true;
            _cmbAccount.Items.Clear();

            _cmbAccount.Items.Add(new AccountComboItem
            {
                AccountName = null,
                DisplayText = Loc.T("Nessuno (account attuale)", "None (current account)"),
                IsActive = false
            });

            int selectedIndex = 0;
            bool foundAssigned = false;

            foreach (SteamAccount acc in accounts)
            {
                int idx = _cmbAccount.Items.Add(new AccountComboItem
                {
                    AccountName = acc.AccountName,
                    DisplayText = acc.DisplayLabel,
                    IsActive = acc.IsActive
                });

                if (!string.IsNullOrEmpty(selectedAccountName) &&
                    string.Equals(acc.AccountName, selectedAccountName, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = idx;
                    foundAssigned = true;
                }
            }

            if (!string.IsNullOrEmpty(selectedAccountName) && !foundAssigned)
            {
                selectedIndex = _cmbAccount.Items.Add(new AccountComboItem
                {
                    AccountName = selectedAccountName,
                    DisplayText = selectedAccountName + Loc.T(" (non trovato)", " (not found)"),
                    IsActive = false
                });
            }

            _cmbAccount.SelectedIndex = selectedIndex;
            _suppressEvent = false;
        }

        public string SelectedAccountName
        {
            get
            {
                AccountComboItem sel = _cmbAccount.SelectedItem as AccountComboItem;
                return sel != null ? sel.AccountName : null;
            }
        }

        public void ApplyLocalization(List<SteamAccount> accounts)
        {
            string selected = SelectedAccountName;
            _lblAccountHint.Text = Loc.T("Account assegnato", "Assigned account");
            _btnLaunch.Text = Loc.T("▶  Avvia", "▶  Play");
            _tip.SetToolTip(_btnRemove, Loc.T("Rimuovi collegamento dal Desktop", "Remove shortcut from Desktop"));
            PopulateAccounts(accounts, selected);
            UpdateShortcutStatus(ShortcutPath);
        }

        public void UpdateShortcutStatus(string shortcutPath)
        {
            ShortcutPath = shortcutPath;
            HasShortcut = !string.IsNullOrEmpty(shortcutPath) && File.Exists(shortcutPath);

            if (HasShortcut)
            {
                _lblBadge.Text = Loc.T("✓  Collegamento sul Desktop", "✓  Shortcut on Desktop");
                _btnShortcut.Text = Loc.T("Aggiorna", "Update");
                _btnShortcut.NormalColor = Theme.NeutralBtn;
                _btnShortcut.HoverColor = Theme.NeutralBtnHover;
                _btnRemove.Enabled = true;
            }
            else
            {
                _lblBadge.Text = Loc.T("Nessun collegamento", "No shortcut");
                _btnShortcut.Text = Loc.T("+ Crea collegamento", "+ Create shortcut");
                _btnShortcut.NormalColor = Theme.AccentBlue;
                _btnShortcut.HoverColor = Theme.AccentBlueHover;
                _btnRemove.Enabled = false;
            }
            LayoutCardControls();
            _lblBadge.Invalidate();
            _btnShortcut.Invalidate();
            _btnRemove.Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutCardControls();
        }

        private void LayoutCardControls()
        {
            if (_pic == null) return;

            int pad = 12;
            int thumbW = 152;
            int thumbH = 71;
            _pic.SetBounds(pad, (Height - thumbH) / 2, thumbW, thumbH);

            int right = Width - pad;
            int removeW = 34;
            int launchW = 88;
            int scW = 136;
            int gap = 8;

            _btnRemove.SetBounds(right - removeW, 40, removeW, 32);
            _btnLaunch.SetBounds(_btnRemove.Left - gap - launchW, 40, launchW, 32);
            _btnShortcut.SetBounds(_btnLaunch.Left - gap - scW, 40, scW, 32);

            int comboW = Math.Max(165, Math.Min(235, Width / 4));
            int comboRight = _btnShortcut.Left - 14;
            int comboLeft = comboRight - comboW;

            int infoLeft = _pic.Right + 14;
            int infoWidth = Math.Max(80, comboLeft - infoLeft - 12);

            _lblTitle.SetBounds(infoLeft, 13, infoWidth, 24);
            _lblMeta.SetBounds(infoLeft, 38, infoWidth, 18);

            int desiredBadgeW = HasShortcut ? 178 : 140;
            _lblBadge.SetBounds(infoLeft, 61, Math.Min(desiredBadgeW, infoWidth), 22);

            _lblAccountHint.SetBounds(comboLeft, 19, comboW, 18);
            _cmbAccount.SetBounds(comboLeft, 42, comboW, _cmbAccount.ItemHeight + 6);
        }

        private void SetHover(bool hover)
        {
            if (_hover == hover) return;
            _hover = hover;
            BackColor = hover ? Theme.CardHoverBg : Theme.CardBg;
            _lblBadge.Invalidate();
            Invalidate();
        }

        private void CheckLeave()
        {
            if (IsDisposed) return;
            Point pt = PointToClient(Cursor.Position);
            if (!ClientRectangle.Contains(pt))
                SetHover(false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.CanvasBg);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bg = _hover ? Theme.CardHoverBg : Theme.CardBg;
            Color border = _hover ? Color.FromArgb(74, 108, 145) : Theme.CardBorder;

            using (GraphicsPath path = IconHelper.RoundedRect(rect, 8))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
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
                if (_thumbBitmap != null)
                {
                    _thumbBitmap.Dispose();
                    _thumbBitmap = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
