using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ApelDesk
{
    // Клавиши передаются только пока активна картинка удалённого экрана
    public partial class SessionForm : IMessageFilter
    {
        const byte KeyInput = 5;
        readonly HashSet<int> held = new HashSet<int>();

        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);

        void HookKeyboard()
        {
            Application.AddMessageFilter(this);
            screen.LostFocus += (s, e) => ReleaseSent();
            Deactivate += (s, e) => ReleaseSent();
            FormClosed += (s, e) => Application.RemoveMessageFilter(this);
        }

        public bool PreFilterMessage(ref Message m)
        {
            bool down = m.Msg == 0x100 || m.Msg == 0x104;
            bool up = m.Msg == 0x101 || m.Msg == 0x105;
            if ((!down && !up) || !screen.Focused) return false;

            int vk = (int)m.WParam;
            if (down) SendLayout();
            if (down) held.Add(vk); else held.Remove(vk);
            SendKey(vk, down);
            return true; // не обрабатывать нажатие у себя
        }

        void ReleaseSent()
        {
            foreach (int vk in held) SendKey(vk, false);
            held.Clear();
        }

        async void SendKey(int vk, bool down)
        {
            await SendAsync(KeyInput, new byte[] { (byte)vk, (byte)(down ? 1 : 0) });
        }

        // Сторона владельца
        readonly HashSet<byte> pressed = new HashSet<byte>();

        void ApplyKey(byte[] data)
        {
            if (data.Length != 2) return;
            byte vk = data[0];
            bool down = data[1] == 1;
            if (down && ownerActive) return;
            if (down) pressed.Add(vk); else pressed.Remove(vk);
            Press(vk, down);
        }

        static void Press(byte vk, bool down)
        {
            int flags = down ? 0 : 2;
            if (vk >= 0x21 && vk <= 0x2E) flags |= 1; // стрелки, Home, End, Delete и т. п.
            keybd_event(vk, 0, flags, IntPtr.Zero);
        }

        void ReleaseRemote()
        {
            foreach (byte vk in pressed) Press(vk, false);
            pressed.Clear();
        }
    }
}