using System;
using System.Drawing;
using System.Windows.Forms;

namespace ApelDesk
{
    // Внешний вид окна сеанса
    public partial class SessionForm
    {
        void BuildLayout(string partner)
        {
            BackColor = Theme.Back;

            var top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Card, Padding = new Padding(16, 12, 16, 12) };
            var title = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Theme.Fore,
                Font = new Font("Segoe UI Semibold", 12F),
                Text = host ? "● Идёт сеанс" : "● Подключено к " + partner
            };
            var stop = FlatButton(host ? "Отключить" : "Завершить сеанс", DockStyle.Right, 160);
            stop.Click += (s, e) => Close();
            top.Controls.Add(title);
            top.Controls.Add(stop);

            var chat = new Panel { Dock = host ? DockStyle.Fill : DockStyle.Right, Width = 320, BackColor = Theme.Card, Padding = new Padding(16) };
            var header = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                ForeColor = Theme.Muted,
                Text = host ? partner + " видит экран. Ctrl+Alt+Q — стоп" : "Чат. Файлы можно перетащить сюда"
            };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 10, 0, 0) };
            var send = FlatButton("➤", DockStyle.Right, 52);
            send.Click += (s, e) => { SendChat(); input.Focus(); };
            input.Dock = DockStyle.Fill;
            input.Font = new Font("Segoe UI", 13F);
            bottom.Controls.Add(input);
            bottom.Controls.Add(send);
            log.Font = new Font("Segoe UI", 11F);
            chat.Controls.Add(log);
            chat.Controls.Add(header);
            chat.Controls.Add(bottom);

            if (!host) Controls.Add(screen);
            Controls.Add(chat);
            if (!host) Controls.Add(progress);
            Controls.Add(top);
            AddBonus(top, title, chat);
            AddFun(chat);
        }

        static Button FlatButton(string text, DockStyle dock, int width)
        {
            var b = new Button
            {
                Text = text,
                Dock = dock,
                Width = width,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Accent,
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(Theme.Accent, 0.3f);
            return b;
        }

        async void SendChat()
        {
            string text = input.Text.Trim();
            if (text.Length == 0) return;
            input.Clear();
            Note("Я: " + text);
            await SendAsync(Chat, System.Text.Encoding.UTF8.GetBytes(text));
        }
    }
}