using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal sealed class UpdateForm : Form
    {
        private readonly bool _ru;
        private readonly Action _installed;
        private readonly Label _text;
        private readonly Button _action;
        private Action _next;

        private string T(string en, string ru) => _ru ? ru : en;

        /// <param name="installed">Called instead of the restart when the dialog was closed during the download.</param>
        internal UpdateForm(Font font, bool ru, Action installed)
        {
            _ru = ru;
            _installed = installed;
            SuspendLayout();
            Text = T("Updates","Обновления");
            Font = font;
            BackColor = DarkUi.Canvas;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            HandleCreated += (s,e) => DarkUi.Title(this);
            _text = new Label { ForeColor = DarkUi.Ink, Bounds = new Rectangle(16,14,320,36),
                TextAlign = ContentAlignment.MiddleLeft };
            _action = DarkUi.ActionButton("");
            _action.SetBounds(16,62,184,32);
            _action.Click += (s,e) => _next();
            var close = DarkUi.ActionButton(T("Close","Закрыть"));
            close.SetBounds(224,62,112,32);
            Controls.AddRange(new Control[] { _text, _action, close });
            CancelButton = close;
            ClientSize = new Size(352,110);
            Shown += (s,e) =>
            {
                Bounds = MinimalView.Fit(Bounds);
                Check();
            };
            // Last, so the finished window is scaled once. Set earlier, labels are scaled again as they are added.
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
        }

        // While work runs there is no action, so the button is hidden and cannot be pressed twice.
        private void Display(string text, string action = null, Action next = null)
        {
            if (IsDisposed) return;
            _text.Text = text;
            _next = next;
            _action.Text = action;
            _action.Visible = next != null;
            if (next != null) ActiveControl = _action;
        }

        private void DisplayReady() =>
            Display(T($"Version {Updater.Installed} is ready.", $"Версия {Updater.Installed} готова."),
                T("Restart now","Перезапустить"), Restart);

        private void Failed(string text, Action again) => Display(text, T("Try again","Повторить"), again);

        private async void Check()
        {
            // Swapped in the background. A still newer version is found after the restart.
            if (Updater.Installed > Updater.Running) { DisplayReady(); return; }
            Display(T("Checking…","Проверка…"));
            try
            {
                var release = await Updater.CheckAsync();
                if (Updater.Installed > Updater.Running) DisplayReady();
                else if (release.Version > Updater.Running)
                    Display(T($"Version {release.Version} is available.", $"Доступна версия {release.Version}."),
                        T("Download and install","Скачать и установить"), () => Install(release));
                else
                    Display(T($"You have the latest version ({Updater.Running}).",
                        $"У вас последняя версия ({Updater.Running})."));
            }
            catch (Exception) { Failed(T("Could not check for updates.","Не удалось проверить обновления."), Check); }
        }

        private async void Install(Release release)
        {
            Display(T("Downloading…","Скачивание…"));
            try
            {
                await Updater.InstallAsync(release);
                if (IsDisposed) _installed();
                else Restart();
            }
            catch (Exception)
            {
                Failed(T("Could not install the update.","Не удалось установить обновление."), () => Install(release));
            }
        }

        private void Restart()
        {
            try { Updater.Restart(); }
            catch (Exception) { Failed(T("Could not restart the app.","Не удалось перезапустить приложение."), Restart); }
        }
    }

    public partial class MainForm
    {
        private bool _updating;   // the update dialog is open, but not from Settings

        private void OpenUpdates()
        {
            if (_editing || _switching) return;
            _editing = _updating = true;
            try
            {
                using (var dialog = new UpdateForm(_guideFont ?? _settings.Font, _view.Russian, UpdateInstalled))
                    dialog.ShowDialog(ActiveView);
            }
            finally { _editing = _updating = false; }
        }

        private async void UpdateInBackground()
        {
            try
            {
                var release = await Task.Run(Updater.CheckAsync);
                if (release.Version <= Updater.Installed) return;
                await Updater.InstallAsync(release);
                UpdateInstalled();
            }
            catch (Exception) { }   // no network, read-only folder and so on: the next start tries again
        }

        private void UpdateInstalled()
        {
            Invalidate();   // the title shows both versions
            ShowBalloon(L($"Version {Updater.Installed} is installed. It starts next time.",
                $"Версия {Updater.Installed} установлена. Она включится при следующем запуске."));
        }
    }
}
