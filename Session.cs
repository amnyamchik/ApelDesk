using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ApelDesk
{
    // Окно сеанса. host = тот, чей экран показывают
    public partial class SessionForm : Form
    {
        const byte Ready = 1, Frame = 2, Chat = 3;
        readonly NetworkStream stream;
        readonly bool host;
        readonly SemaphoreSlim sendLock = new SemaphoreSlim(1);
        readonly PictureBox screen = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        readonly RichTextBox log = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Fore };
        readonly TextBox input = new TextBox { Dock = DockStyle.Bottom, MaxLength = 1000, BackColor = Theme.Field, ForeColor = Theme.Fore, BorderStyle = BorderStyle.FixedSingle };
        readonly TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
        bool closed, streaming;

        public Task Completion { get { return done.Task; } }

        public SessionForm(TcpClient client, bool host, string partner)
        {
            this.host = host;
            client.NoDelay = true; // мышь и чат без задержек
            stream = client.GetStream();
            Font = new Font("Segoe UI", 10F);
            Text = host ? "ApelDesk: ваш экран видит " + partner : "ApelDesk: экран " + partner;
            ClientSize = host ? new Size(440, 560) : new Size(1400, 800);
            if (!host) WindowState = FormWindowState.Maximized;
            if (!host) { HookMouse(); HookKeyboard(); HookDrop(); }
            TopMost = host; // владелец всегда видит, что идёт сеанс

            BuildLayout(partner);
            input.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                SendChat();
            };
            Shown += async (s, e) => await ReceiveAsync();
            FormClosed += (s, e) =>
            {
                closed = true;
                ReleaseRemote();
                incoming?.Dispose();
                client.Close();
                done.TrySetResult(true);
            };
        }

        async Task SendAsync(byte type, byte[] data)
        {
            await sendLock.WaitAsync();
            try
            {
                var header = new byte[5];
                header[0] = type;
                BitConverter.GetBytes(data.Length).CopyTo(header, 1);
                await stream.WriteAsync(header, 0, 5);
                await stream.WriteAsync(data, 0, data.Length);
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException) { Close(); }
            finally { sendLock.Release(); }
        }

        async Task<byte[]> ReadAsync(int count)
        {
            var buffer = new byte[count];
            int got = 0;
            while (got < count)
            {
                int n = await stream.ReadAsync(buffer, got, count - got);
                if (n == 0) throw new IOException("Соединение закрыто");
                got += n;
            }
            return buffer;
        }

        async Task ReceiveAsync()
        {
            try
            {
                if (!host) await SendAsync(Ready, new byte[0]);
                while (!closed)
                {
                    var header = await ReadAsync(5);
                    int length = BitConverter.ToInt32(header, 1);
                    if (length < 0 || length > 10000000) throw new IOException("Неверные данные");
                    var data = await ReadAsync(length);

                    if (header[0] == Ready && host && !streaming)
                    {
                        streaming = true;
                        WatchOwner();
                        var ignored = StreamScreenAsync();
                    }
                    else if (header[0] == Frame && !host)
                    {
                        using (var ms = new MemoryStream(data))
                        using (var image = Image.FromStream(ms))
                        {
                            var old = screen.Image;
                            screen.Image = new Bitmap(image);
                            old?.Dispose();
                        }
                    }
                    else if (header[0] == Mouse && host)
                        ApplyMouse(data);
                    else if (header[0] == KeyInput && host)
                        ApplyKey(data);
                    else if (header[0] == Layout && host)
                        ApplyLayout(data);
                    else if (header[0] >= FileStart && header[0] <= FileEnd && host)
                        ReceiveFile(header[0], data);
                    else if (header[0] == ClipboardText && host)
                        ApplyClipboard(data);
                    else if (header[0] == Chat)
                        ReceiveChat(Encoding.UTF8.GetString(data));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is ArgumentException)
            {
                if (!closed) Close();
            }
        }

        async Task StreamScreenAsync()
        {
            var area = Screen.PrimaryScreen.Bounds;
            double k = Math.Min(1.0, 1280.0 / area.Width);
            var codec = Array.Find(ImageCodecInfo.GetImageEncoders(), c => c.FormatID == ImageFormat.Jpeg.Guid);
            byte[] previous = new byte[0];

            using (var full = new Bitmap(area.Width, area.Height))
            using (var small = new Bitmap((int)(area.Width * k), (int)(area.Height * k)))
            using (var g = Graphics.FromImage(full))
            using (var gs = Graphics.FromImage(small))
            using (var quality = new EncoderParameters(1))
            using (var ms = new MemoryStream())
            {
                quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 55L);
                while (!closed)
                {
                    try
                    {
                        g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                        gs.DrawImage(full, 0, 0, small.Width, small.Height);
                        ms.SetLength(0);
                        small.Save(ms, codec, quality);
                        var frame = ms.ToArray();
                        // Если на экране ничего не изменилось, не отправляем
                        if (!System.Linq.Enumerable.SequenceEqual(frame, previous))
                        {
                            await SendAsync(Frame, frame);
                            previous = frame;
                        }
                    }
                    catch (System.ComponentModel.Win32Exception) { } // экран заблокирован
                    await Task.Delay(70);
                }
            }
        }
    }
}