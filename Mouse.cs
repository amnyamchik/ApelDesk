using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ApelDesk
{
    public partial class SessionForm
    {
        const byte Mouse = 4;
        const int MoveAction = 0, LeftDown = 0x02, LeftUp = 0x04, RightDown = 0x08, RightUp = 0x10, Wheel = 0x800;
        int lastMove;
        Point expected;      // где курсор оставила программа
        int ownerMovedAt;
        bool ownerActive;
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 30 };

        // Если курсор сдвинулся не нами, значит его двигает владелец
        void WatchOwner()
        {
            expected = Cursor.Position;
            watch.Tick += (s, e) =>
            {
                var now = Cursor.Position;
                if (Math.Abs(now.X - expected.X) > 2 || Math.Abs(now.Y - expected.Y) > 2)
                {
                    ownerActive = true;
                    ownerMovedAt = Environment.TickCount;
                    expected = now;
                }
                else if (ownerActive && Environment.TickCount - ownerMovedAt > 1500)
                    ownerActive = false;
            };
            watch.Start();
            FormClosed += (s, e) => watch.Dispose();
        }

        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern void mouse_event(int flags, int dx, int dy, int data, IntPtr extra);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);

        // Владелец: Ctrl+Alt+Q мгновенно обрывает сеанс
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitle(this);
            if (host) RegisterHotKey(Handle, 1, 3, (int)Keys.Q);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) Close();
            else base.WndProc(ref m);
        }

        void HookMouse()
        {
            screen.MouseEnter += (s, e) => { if (!input.Focused) screen.Focus(); };
            screen.MouseMove += (s, e) =>
            {
                if (Environment.TickCount - lastMove < 30) return;
                lastMove = Environment.TickCount;
                SendMouse(MoveAction, e.Location, 0);
            };
            screen.MouseDown += (s, e) => screen.Focus();
            screen.MouseDown += (s, e) => SendButton(e, LeftDown, RightDown);
            screen.MouseUp += (s, e) => SendButton(e, LeftUp, RightUp);
            screen.MouseWheel += (s, e) => SendMouse(Wheel, e.Location, e.Delta);
        }

        void SendButton(MouseEventArgs e, int left, int right)
        {
            if (e.Button == MouseButtons.Left) SendMouse(left, e.Location, 0);
            if (e.Button == MouseButtons.Right) SendMouse(right, e.Location, 0);
        }

        async void SendMouse(int action, Point p, int delta)
        {
            if (screen.Image == null) return;
            // Учитываем чёрные поля режима Zoom
            float scale = Math.Min((float)screen.Width / screen.Image.Width, (float)screen.Height / screen.Image.Height);
            float w = screen.Image.Width * scale, h = screen.Image.Height * scale;
            float x = (p.X - (screen.Width - w) / 2) / w;
            float y = (p.Y - (screen.Height - h) / 2) / h;
            x = Math.Max(0, Math.Min(1, x));
            y = Math.Max(0, Math.Min(1, y));

            var data = new byte[16];
            BitConverter.GetBytes(action).CopyTo(data, 0);
            BitConverter.GetBytes(x).CopyTo(data, 4);
            BitConverter.GetBytes(y).CopyTo(data, 8);
            BitConverter.GetBytes(delta).CopyTo(data, 12);
            await SendAsync(Mouse, data);
        }

        void ApplyMouse(byte[] data)
        {
            if (data.Length != 16) return;
            int action = BitConverter.ToInt32(data, 0);
            var area = Screen.PrimaryScreen.Bounds;
            if (ownerActive)
            {
                // Пропускаем только отпускание кнопок, чтобы они не залипли
                if (action == LeftUp || action == RightUp) mouse_event(action, 0, 0, 0, IntPtr.Zero);
                return;
            }
            SetCursorPos((int)(BitConverter.ToSingle(data, 4) * (area.Width - 1)),
                         (int)(BitConverter.ToSingle(data, 8) * (area.Height - 1)));
            expected = Cursor.Position;
            if (action == LeftDown || action == LeftUp || action == RightDown || action == RightUp || action == Wheel)
                mouse_event(action, 0, 0, BitConverter.ToInt32(data, 12), IntPtr.Zero);
        }
    }
}