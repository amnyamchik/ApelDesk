using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ApelDesk
{
    // Инструменты под чатом
    public partial class SessionForm
    {
        const byte ClipboardText = 10;

        void AddFun(Panel chat)
        {
            var tools = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                ColumnCount = 1,
                AutoSize = true,
                Padding = new Padding(0, 10, 0, 0)
            };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            if (!host)
            {
                AddTool(tools, "Отправить файл", async () =>
                {
                    if (sendingFile) { Note("Дождитесь окончания отправки"); return; }
                    using (var dialog = new OpenFileDialog { Multiselect = true })
                    {
                        if (dialog.ShowDialog(this) != DialogResult.OK) return;
                        sendingFile = true;
                        try { await SendItemsAsync(dialog.FileNames); }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            Note("Ошибка отправки: " + ex.Message);
                            await SendAsync(FileEnd, new byte[0]);
                        }
                        finally { sendingFile = false; progress.Visible = false; }
                    }
                });
                AddTool(tools, "Передать буфер обмена", async () =>
                {
                    try
                    {
                        string text = Clipboard.GetText();
                        if (text.Length == 0 || text.Length > 100000) { Note("В буфере нет текста или он слишком большой"); return; }
                        await SendAsync(ClipboardText, Encoding.UTF8.GetBytes(text));
                        Note("Буфер обмена передан");
                    }
                    catch (ExternalException) { Note("Буфер занят, попробуйте ещё раз"); }
                });
            }

            AddTool(tools, "Сохранить чат", () =>
            {
                using (var dialog = new SaveFileDialog { Filter = "Текст|*.txt", FileName = "chat.txt" })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    try { File.WriteAllLines(dialog.FileName, log.Lines); }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        Note("Не удалось сохранить: " + ex.Message);
                    }
                }
            });
            chat.Controls.Add(tools);
        }

        void AddTool(TableLayoutPanel tools, string text, Action action)
        {
            var b = FlatButton(text, DockStyle.Fill, 280);
            b.Height = 38;
            b.BackColor = Theme.Field;
            b.FlatAppearance.MouseOverBackColor = Theme.Accent;
            b.Click += (s, e) => action();
            tools.Controls.Add(b);
        }

        void ApplyClipboard(byte[] data)
        {
            try
            {
                if (data.Length == 0) return;
                Clipboard.SetText(Encoding.UTF8.GetString(data));
                Note("Партнёр заменил текст в буфере обмена");
            }
            catch (ExternalException) { Note("Не удалось записать в буфер обмена"); }
        }

        void ReceiveChat(string text)
        {
            Note("Партнёр: " + text);
        }
    }
}