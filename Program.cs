using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ApelDesk
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            SetProcessDPIAware(); // чтобы экран захватывался целиком
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        const int Port = 5050;
        static readonly Color Accent = Theme.Accent;
        static readonly Color Back = Theme.Back;
        static readonly Color Muted = Theme.Muted;

        readonly TextBox txtIp = new TextBox();
        readonly Label lblStatus = new Label();
        readonly Button btnConnect = new Button();
        TcpListener listener;

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "ApelDesk";
            ClientSize = new Size(1100, 640);
            MinimumSize = new Size(1000, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back;
            ForeColor = Theme.Fore;
            Font = new Font("Segoe UI", 11F);

            var side = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = Theme.Card };
            AddLabel(side, "ApelDesk", 24, 28, 24F, Theme.Fore);
            side.Controls.Add(new Panel { Bounds = new Rectangle(0, 110, 4, 44), BackColor = Accent });
            AddLabel(side, "Подключение", 24, 118, 13F, Theme.Fore);

            var page = new Panel { Bounds = new Rectangle(250, 0, 850, 640), Anchor = AnchorStyles.Top };
            AddLabel(page, "Удалённый рабочий стол", 40, 32, 22F, Theme.Fore);

            var left = new Panel { Bounds = new Rectangle(40, 110, 370, 300), BackColor = Theme.Card };
            AddLabel(left, "Это рабочее место", 28, 24, 16F, Theme.Fore);
            AddLabel(left, "Ваш IP-адрес", 28, 90, 11F, Muted);
            string ip = GetLocalIp();
            AddLabel(left, ip, 22, 120, 28F, Accent);
            var btnCopy = new Button();
            Style(btnCopy, "Копировать IP", 28, 220, false);
            btnCopy.Click += (s, e) => Clipboard.SetText(ip);
            left.Controls.Add(btnCopy);

            var right = new Panel { Bounds = new Rectangle(440, 110, 370, 300), BackColor = Theme.Card };
            AddLabel(right, "Подключиться", 28, 24, 16F, Theme.Fore);
            AddLabel(right, "IP-адрес партнёра", 28, 90, 11F, Muted);
            txtIp.SetBounds(28, 125, 314, 45);
            txtIp.Font = new Font("Segoe UI", 20F);
            txtIp.BackColor = Theme.Field;
            txtIp.ForeColor = Theme.Fore;
            txtIp.BorderStyle = BorderStyle.FixedSingle;
            right.Controls.Add(txtIp);
            Style(btnConnect, "Подключиться", 28, 220, true);
            btnConnect.Click += async (s, e) => await ConnectAsync();
            right.Controls.Add(btnConnect);
            AcceptButton = btnConnect;

            page.Controls.Add(left);
            page.Controls.Add(right);

            lblStatus.Dock = DockStyle.Bottom;
            lblStatus.Height = 36;
            lblStatus.ForeColor = Muted;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;

            Controls.Add(page);
            Controls.Add(side);
            Controls.Add(lblStatus);
            ResumeLayout(false);

            // Запоминаем последний IP
            string memory = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ApelDesk_last.txt");
            try { if (System.IO.File.Exists(memory)) txtIp.Text = System.IO.File.ReadAllText(memory); }
            catch (IOException) { }
            btnConnect.Click += (s, e) =>
            {
                try { System.IO.File.WriteAllText(memory, txtIp.Text.Trim()); }
                catch (IOException) { }
            };

            HandleCreated += (s, e) => Theme.DarkTitle(this);
            Shown += async (s, e) => await ListenAsync();
            FormClosed += (s, e) => listener?.Stop();
        }


        // Принимающая сторона: всегда спрашивает разрешение
        async Task ListenAsync()
        {
            try
            {
                listener = new TcpListener(IPAddress.Any, Port);
                listener.Start();
            }
            catch (SocketException ex)
            {
                lblStatus.Text = "Не удалось открыть порт: " + ex.Message;
                return;
            }
            lblStatus.Text = "Готово. Ожидаю подключения";

            while (!IsDisposed)
            {
                try
                {
                    using (var client = await listener.AcceptTcpClientAsync())
                    {
                        var reader = new StreamReader(client.GetStream());
                        var writer = new StreamWriter(client.GetStream()) { AutoFlush = true };
                        var read = reader.ReadLineAsync();
                        if (await Task.WhenAny(read, Task.Delay(5000)) != read || read.Result != "APELDESK")
                            continue;

                        var from = ((IPEndPoint)client.Client.RemoteEndPoint).Address;
                        var answer = MessageBox.Show(this,
                            "Разрешить " + from + " видеть ваш экран и управлять мышью и клавиатурой и присылать файлы?\nОтключить: Ctrl+Alt+Q", "ApelDesk",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2);
                        await writer.WriteLineAsync(answer == DialogResult.Yes ? "OK" : "NO");
                        if (answer != DialogResult.Yes) continue;

                        var session = new SessionForm(client, true, from.ToString());
                        session.Show();
                        await session.Completion;
                        lblStatus.Text = "Сеанс завершён";
                    }
                }
                catch (ObjectDisposedException) { return; }
                catch (IOException) { lblStatus.Text = "Связь прервана"; }
                catch (SocketException) { lblStatus.Text = "Ошибка сети"; }
            }
        }

        // Подключающаяся сторона
        async Task ConnectAsync()
        {
            IPAddress address;
            if (!IPAddress.TryParse(txtIp.Text.Trim(), out address))
            {
                Show("Введите правильный IP-адрес", MessageBoxIcon.Warning);
                return;
            }
            btnConnect.Enabled = false;
            lblStatus.Text = "Подключаюсь...";
            try
            {
                using (var client = new TcpClient())
                {
                    var connect = client.ConnectAsync(address, Port);
                    if (await Task.WhenAny(connect, Task.Delay(5000)) != connect)
                        throw new TimeoutException();
                    await connect;

                    var writer = new StreamWriter(client.GetStream()) { AutoFlush = true };
                    await writer.WriteLineAsync("APELDESK");
                    var read = new StreamReader(client.GetStream()).ReadLineAsync();
                    if (await Task.WhenAny(read, Task.Delay(30000)) != read)
                        throw new TimeoutException();

                    if (await read == "OK")
                    {
                        var session = new SessionForm(client, false, address.ToString());
                        session.Show();
                        await session.Completion;
                        lblStatus.Text = "Сеанс завершён";
                    }
                    else Show("Подключение отклонено", MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex) when (ex is SocketException || ex is IOException || ex is TimeoutException)
            {
                Show("Не удалось подключиться: " + ex.Message, MessageBoxIcon.Error);
            }
            finally { btnConnect.Enabled = true; }
        }

        void Show(string text, MessageBoxIcon icon)
        {
            lblStatus.Text = text;
            MessageBox.Show(this, text, "ApelDesk", MessageBoxButtons.OK, icon);
        }

        static string GetLocalIp()
        {
            try
            {
                // UDP Connect ничего не отправляет, только выбирает сетевой адаптер
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Connect("8.8.8.8", 80);
                    return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
                }
            }
            catch (SocketException) { return "нет сети"; }
        }

        static void AddLabel(Control parent, string text, int x, int y, float size, Color color)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Segoe UI", size),
                ForeColor = color
            });
        }

        static void Style(Button b, string text, int x, int y, bool primary)
        {
            b.Text = text;
            b.SetBounds(x, y, 220, 48);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = primary ? Accent : Theme.Field;
            b.ForeColor = Theme.Fore;
            b.Cursor = Cursors.Hand;
        }
    }
}