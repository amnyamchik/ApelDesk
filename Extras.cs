using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ApelDesk
{
    // Раскладка клавиатуры и передача файлов
    public partial class SessionForm
    {
        const byte Layout = 6, FileStart = 7, FilePart = 8, FileEnd = 9;
        int sentLayout;
        bool sendingFile;
        readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Bottom, Height = 8, Visible = false };
        FileStream incoming;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadKeyboardLayout(string id, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        async void SendLayout()
        {
            int id = InputLanguage.CurrentInputLanguage.Culture.KeyboardLayoutId;
            if (id == sentLayout) return;
            sentLayout = id;
            await SendAsync(Layout, BitConverter.GetBytes(id));
        }

        void ApplyLayout(byte[] data)
        {
            if (data.Length != 4 || ownerActive) return;
            IntPtr layout = LoadKeyboardLayout(BitConverter.ToInt32(data, 0).ToString("X8"), 1);
            PostMessage(GetForegroundWindow(), 0x50, IntPtr.Zero, layout);
        }

        void HookDrop()
        {
            foreach (Control c in new Control[] { screen, log })
            {
                c.AllowDrop = true;
                c.DragEnter += (s, e) =>
                {
                    if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
                };
                c.DragDrop += async (s, e) =>
                {
                    if (sendingFile) { Note("Дождитесь окончания отправки"); return; }
                    sendingFile = true;
                    try { await SendItemsAsync((string[])e.Data.GetData(DataFormats.FileDrop)); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        Note("Ошибка отправки: " + ex.Message);
                        await SendAsync(FileEnd, new byte[0]);
                    }
                    finally
                    {
                        sendingFile = false;
                        progress.Visible = false;
                    }
                };
            }
        }

        async Task SendItemsAsync(string[] items)
        {
            // Пары: полный путь и путь, который увидит получатель
            var files = new List<Tuple<string, string>>();
            foreach (string item in items)
            {
                string root = Path.GetDirectoryName(item);
                var found = Directory.Exists(item)
                    ? Directory.GetFiles(item, "*", SearchOption.AllDirectories)
                    : new[] { item };
                foreach (string path in found)
                    files.Add(Tuple.Create(path, path.Substring(root.Length).TrimStart('\\')));
            }

            long total = 0, sent = 0;
            foreach (var f in files) total += new FileInfo(f.Item1).Length;
            Note("Отправляю файлов: " + files.Count + " (" + (total / 1048576.0).ToString("0.0") + " МБ)");
            progress.Value = 0;
            progress.Visible = true;

            var buffer = new byte[65536];
            foreach (var f in files)
            {
                using (var file = File.OpenRead(f.Item1))
                {
                    await SendAsync(FileStart, Encoding.UTF8.GetBytes(f.Item2));
                    int n;
                    while (!closed && (n = await file.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        var part = new byte[n];
                        Array.Copy(buffer, part, n);
                        await SendAsync(FilePart, part);
                        sent += n;
                        if (total > 0) progress.Value = (int)Math.Min(100, sent * 100 / total);
                    }
                    await SendAsync(FileEnd, new byte[0]);
                }
                if (closed) return;
            }
            Note("Готово!");
        }

        // Очищает путь, чтобы файл не мог выйти из папки ApelDesk
        static string SafePath(string name)
        {
            string result = "";
            foreach (string raw in name.Split('\\', '/'))
            {
                string part = raw;
                foreach (char bad in Path.GetInvalidFileNameChars()) part = part.Replace(bad, '_');
                part = part.Trim().TrimEnd('.');
                if (part.Length > 0) result = Path.Combine(result, part);
            }
            return result;
        }

        void Note(string text)
        {
            if (!closed) log.AppendText(DateTime.Now.ToString("HH:mm  ") + text + Environment.NewLine);
        }

        // Сторона владельца: только сохраняет, ничего не запускает
        void ReceiveFile(byte type, byte[] data)
        {
            try
            {
                if (type == FileStart)
                {
                    incoming?.Dispose();
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "ApelDesk");
                    Directory.CreateDirectory(folder);
                    string name = Encoding.UTF8.GetString(data);
                    string target = Path.Combine(folder, SafePath(name));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    if (File.Exists(target))
                        target = Path.Combine(Path.GetDirectoryName(target), DateTime.Now.Ticks + "_" + Path.GetFileName(target));
                    incoming = new FileStream(target, FileMode.CreateNew);
                    Note("Получаю в Загрузки\\ApelDesk: " + name);
                }
                else if (type == FilePart) incoming?.Write(data, 0, data.Length);
                else
                {
                    incoming?.Dispose();
                    incoming = null;
                    Note("Файл получен");
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                incoming?.Dispose();
                incoming = null;
                Note("Не удалось сохранить: " + ex.Message);
            }
        }
    }
}