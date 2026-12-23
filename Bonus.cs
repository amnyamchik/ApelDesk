using System;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace ApelDesk
{
    public partial class SessionForm
    {
        void AddBonus(Panel top, Label title, Panel chat)
        {
            // Таймер сеанса
            var started = DateTime.Now;
            string caption = title.Text;
            var clock = new System.Windows.Forms.Timer { Interval = 1000 };
            clock.Tick += (s, e) => title.Text = caption + "   " + (DateTime.Now - started).ToString(@"hh\:mm\:ss");
            clock.Start();
            FormClosed += (s, e) => clock.Dispose();
            if (host) return;

            var shot = FlatButton("Скриншот", DockStyle.Right, 120);
            shot.Click += (s, e) =>
            {
                if (screen.Image == null) return;
                try
                {
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ApelDesk");
                    Directory.CreateDirectory(folder);
                    screen.Image.Save(Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png"), ImageFormat.Png);
                    Note("Скриншот сохранён в Изображения\\ApelDesk");
                }
                catch (Exception ex) { Note("Не удалось сохранить: " + ex.Message); }
            };

            var hide = FlatButton("Скрыть чат", DockStyle.Right, 130);
            hide.Click += (s, e) =>
            {
                chat.Visible = !chat.Visible;
                hide.Text = chat.Visible ? "Скрыть чат" : "Показать чат";
            };

            var full = FlatButton("Весь экран", DockStyle.Right, 130);
            full.Click += (s, e) =>
            {
                bool on = FormBorderStyle != FormBorderStyle.None;
                WindowState = FormWindowState.Normal; // чтобы перекрыть панель задач
                FormBorderStyle = on ? FormBorderStyle.None : FormBorderStyle.Sizable;
                WindowState = FormWindowState.Maximized;
                full.Text = on ? "В окне" : "Весь экран";
            };

            top.Controls.Add(shot);
            top.Controls.Add(hide);
            top.Controls.Add(full);
        }
    }
}