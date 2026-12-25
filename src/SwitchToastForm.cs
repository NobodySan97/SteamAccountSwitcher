using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SteamAccountSwitcher
{
    public class SwitchToastForm : Form
    {
        private Label _lblTitle;
        private Label _lblStatus;
        private PictureBox _pic;
        private Panel _barTrack;
        private Panel _barFill;
        private System.Windows.Forms.Timer _animTimer;
        private System.Windows.Forms.Timer _closeTimer;
        private int _animPos = 0;
        private Bitmap _iconBmp;

        public SwitchResult Result { get; private set; }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public SwitchToastForm(string title, string initialStatus, string imagePath, Form ownerForm = null)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Width = 370;
            Height = 96;
            BackColor = Theme.HeaderBg;
            DoubleBuffered = true;

            Screen targetScreen = ownerForm != null && !ownerForm.IsDisposed
                ? Screen.FromControl(ownerForm)
                : Screen.FromPoint(Cursor.Position);
            Rectangle workArea = targetScreen.WorkingArea;
            Location = new Point(workArea.Right - Width - 18, workArea.Bottom - Height - 18);

            _pic = new PictureBox
            {
                Bounds = new Rectangle(16, 18, 56, 56),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.HeaderBg
            };
            LoadImage(imagePath);
            Controls.Add(_pic);

            _lblTitle = new Label
            {
                Text = title,
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                Bounds = new Rectangle(84, 18, Width - 100, 22),
                AutoEllipsis = true
            };
            Controls.Add(_lblTitle);

            _lblStatus = new Label
            {
                Text = initialStatus,
                Font = Theme.FontSmall,
                ForeColor = Theme.AccentCyan,
                Bounds = new Rectangle(84, 41, Width - 100, 20),
                AutoEllipsis = true
            };
            Controls.Add(_lblStatus);

            _barTrack = new Panel
            {
                Bounds = new Rectangle(84, 68, Width - 104, 4),
                BackColor = Color.FromArgb(40, 56, 74)
            };
            _barFill = new Panel
            {
                Bounds = new Rectangle(0, 0, 76, 4),
                BackColor = Theme.AccentBlue
            };
            _barTrack.Controls.Add(_barFill);
            Controls.Add(_barTrack);

            _animTimer = new System.Windows.Forms.Timer { Interval = 24 };
            _animTimer.Tick += delegate
            {
                _animPos += 5;
                int max = _barTrack.Width + _barFill.Width;
                if (_animPos > max) _animPos = -_barFill.Width;
                _barFill.Left = _animPos;
            };
            _animTimer.Start();
        }

        private void LoadImage(string imagePath)
        {
            try
            {
                if (!string.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
                {
                    if (imagePath.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Icon ico = new Icon(imagePath, 64, 64))
                            _iconBmp = ico.ToBitmap();
                    }
                    else
                    {
                        _iconBmp = IconHelper.LoadBitmapUnlocked(imagePath);
                    }
                    _pic.Image = _iconBmp;
                    return;
                }
            }
            catch
            {
                // Fallback
            }
            _iconBmp = IconHelper.DrawAppIconBitmap(64);
            _pic.Image = _iconBmp;
        }

        public void SetStatus(string text)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(SetStatus), text); } catch { }
                return;
            }
            _lblStatus.Text = text;
        }

        public void RunWork(Func<Action<string>, SwitchResult> work, Action<SwitchResult> onComplete)
        {
            Shown += delegate
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    SwitchResult res;
                    try
                    {
                        res = work(SetStatus);
                        if (res == null)
                            res = new SwitchResult { Success = false, Error = Loc.T("Risultato nullo.", "Null result.") };
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("Errore imprevisto durante l'operazione di cambio account", ex);
                        res = new SwitchResult { Success = false, Error = ex.Message };
                    }

                    Result = res;

                    if (IsDisposed || Disposing) return;

                    try
                    {
                        BeginInvoke(new Action(delegate
                        {
                            if (IsDisposed || Disposing) return;

                            _animTimer.Stop();
                            _barFill.Left = 0;
                            _barFill.Width = _barTrack.Width;

                            if (res.Busy)
                            {
                                _barFill.BackColor = Theme.StatusOffline;
                                _lblStatus.ForeColor = Theme.StatusOffline;
                                _lblStatus.Text = res.Message ?? Loc.T("Cambio account già in corso...", "Account switch already in progress...");
                            }
                            else if (res.Success)
                            {
                                _barFill.BackColor = Theme.StatusOnline;
                                _lblStatus.ForeColor = Theme.BadgeOkText;
                                _lblStatus.Text = res.Message ?? Loc.T("Completato!", "Done!");
                            }
                            else
                            {
                                _barFill.BackColor = Theme.DangerHover;
                                _lblStatus.ForeColor = Color.FromArgb(255, 160, 160);
                                _lblStatus.Text = Loc.T("Errore: ", "Error: ") + (res.Error ?? Loc.T("Operazione fallita", "Operation failed"));
                            }

                            int delay = res.Success ? 1400 : (res.Busy ? 1800 : 3000);
                            _closeTimer = new System.Windows.Forms.Timer { Interval = delay };
                            _closeTimer.Tick += delegate
                            {
                                if (_closeTimer != null)
                                {
                                    _closeTimer.Stop();
                                    _closeTimer.Dispose();
                                    _closeTimer = null;
                                }
                                if (onComplete != null)
                                {
                                    try { onComplete(res); } catch { }
                                }
                                if (!IsDisposed && !Disposing)
                                    Close();
                            };
                            _closeTimer.Start();
                        }));
                    }
                    catch
                    {
                        // Form already closed
                    }
                });
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Theme.AccentBlue, 1.5f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null)
                {
                    _animTimer.Stop();
                    _animTimer.Dispose();
                    _animTimer = null;
                }
                if (_closeTimer != null)
                {
                    _closeTimer.Stop();
                    _closeTimer.Dispose();
                    _closeTimer = null;
                }
                if (_iconBmp != null)
                {
                    _iconBmp.Dispose();
                    _iconBmp = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
