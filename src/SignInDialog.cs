// Bark Park - signing in. You type your password on your server's own web page, never in Bark Park.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace BarkPark
{
    class SignInDialog : Form
    {
        readonly TextBox _server = new TextBox { Dock = DockStyle.Fill };
        readonly Button _go = new Button { Text = S.SignInButton, AutoSize = true };
        readonly Button _cancel = new Button { Text = S.CancelButton, AutoSize = true, DialogResult = DialogResult.Cancel };
        readonly Label _status = new Label { Dock = DockStyle.Fill, AutoSize = true, MaximumSize = new Size(440, 0) };
        readonly CancellationTokenSource _stop = new CancellationTokenSource();

        public SignIn Result;

        public SignInDialog()
        {
            Text = S.SignInTitle;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(470, 190);

            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            buttons.Controls.Add(_go);
            buttons.Controls.Add(_cancel);
            table.Controls.Add(new Label { Text = S.ServerLabel, AutoSize = true });
            table.Controls.Add(_server);
            table.Controls.Add(buttons);
            table.Controls.Add(_status);
            Controls.Add(table);

            AcceptButton = _go;
            CancelButton = _cancel;
            _go.Click += Go;
            FormClosed += (s, e) => _stop.Cancel();
        }

        void Say(string text)
        {
            _status.Text = text;
            Speech.Say(text);
        }

        async void Go(object sender, EventArgs e)
        {
            var address = Mastodon.ServerAddress(_server.Text);
            if (address == null)
            {
                _status.Text = S.BadServer;
                MessageBox.Show(this, S.BadServer, Text);
                _server.Focus();
                return;
            }
            _go.Enabled = false;
            _server.ReadOnly = true;
            _server.Focus();
            try
            {
                Say(S.Contacting);
                var api = new Mastodon(address, null);
                using (var answer = new BrowserAnswer())
                {
                    var app = await api.RegisterApp(answer.Redirect);
                    if (_stop.IsCancellationRequested) return;
                    var state = Mastodon.RandomCode();
                    var verifier = Mastodon.RandomCode();
                    Say(S.WaitingForBrowser);
                    var waiting = answer.Wait(state, _stop.Token);
                    Process.Start(new ProcessStartInfo(api.AuthorizeUrl(app, answer.Redirect, state, verifier)) { UseShellExecute = true });
                    var code = await waiting;
                    if (code == null) throw new MastodonException(S.SignInRefused, 0);
                    var token = await api.GetToken(app, answer.Redirect, code, verifier);
                    if (_stop.IsCancellationRequested) return;
                    Result = new SignIn { Server = address, ClientId = app.ClientId, ClientSecret = app.ClientSecret, AccessToken = token };
                }
                DialogResult = DialogResult.OK;
                // Come back in front of the browser.
                if (Owner != null) Owner.Activate();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (IsDisposed || _stop.IsCancellationRequested) return;
                _go.Enabled = true;
                _server.ReadOnly = false;
                _status.Text = S.SignInFailed + ex.Message;
                MessageBox.Show(this, _status.Text, Text);
                _server.Focus();
            }
        }
    }
}
