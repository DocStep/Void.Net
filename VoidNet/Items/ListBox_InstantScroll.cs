using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;

internal class ListBox_InstantScroll : ListBox {

    protected override void WndProc (ref Message m) {
        const int WM_MOUSEWHEEL = 0x020A;

        if (m.Msg == WM_MOUSEWHEEL) {
            long wParam = m.WParam.ToInt64();
            int delta = (short)((wParam >> 16) & 0xffff);
            int direction = Math.Sign(delta);
            int newIndex = TopIndex - direction * 3;

            if (newIndex < 0) newIndex = 0;
            if (Items.Count - 1 < newIndex) newIndex = Items.Count - 1;
            TopIndex = newIndex;

            return;
        }

        base.WndProc(ref m);
    }

}
