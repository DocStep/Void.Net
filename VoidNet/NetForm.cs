using System;
using System.Collections.Generic;
using System.Text;

namespace VoidNet;


internal class NetForm : Form {

    protected void ApplyTheme () {
        libf.EnableDarkMode(Handle);
        libf.SetTitleBarColors(Handle);

        //CreateTitleBar();

        for (int c = 0; c < Controls.Count; c++) {
            Control ctrl = Controls[c];
            switch (ctrl) {
                case ListBox listBox: {
                        libf.Apply(listBox.Handle);
                        break;
                    }
                case TextBox textBox: {

                        break;
                    }
                case Button button: {

                        break;
                    }
            }
        }
    }

    Panel TitleBar;
    Label TitleText;
    Button BtnClose;
    Button BtnMax;
    Button BtnMin;

    void CreateTitleBar () {
        FormBorderStyle = FormBorderStyle.None;

        int barWidth = 40;
        int barHeight = 30;

        TitleBar = new Panel();
        TitleBar.Height = barHeight;
        TitleBar.Dock = DockStyle.Top;
        TitleBar.BackColor = Color.Black;

        TitleText = new Label();
        TitleText.ForeColor = Color.White;
        TitleText.AutoSize = true;
        TitleText.Left = 10;
        TitleText.Top = 8;

        BtnMin = new Button();
        BtnMin.FlatStyle = FlatStyle.Flat;
        BtnMin.Text = "_";
        BtnMin.Width = barWidth;
        BtnMin.Height = barHeight;
        BtnMin.Dock = DockStyle.Right;
        BtnMin.Click += (s, e) =>
            WindowState = FormWindowState.Minimized;
        
        BtnMax = new Button();
        BtnMax.FlatStyle = FlatStyle.Flat;
        BtnMax.Text = "□";
        BtnMax.Width = barWidth;
        BtnMax.Height = barHeight;
        BtnMax.Dock = DockStyle.Right;
        BtnMax.Click += (s, e) =>
            WindowState = WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;

        BtnClose = new Button();
        BtnClose.FlatStyle = FlatStyle.Flat;
        BtnClose.Text = "X";
        BtnClose.Width = barWidth;
        BtnClose.Height = barHeight;
        BtnClose.Dock = DockStyle.Right;
        BtnClose.Click += (s, e) => Close();

        TitleBar.Controls.Add(BtnMin);
        TitleBar.Controls.Add(BtnMax);
        TitleBar.Controls.Add(BtnClose);
        TitleBar.Controls.Add(TitleText);

        Controls.Add(TitleBar);
    }


    protected bool listBoxClickOnItem (ListBox listBox, MouseEventArgs e) {
        int idx = listBox.IndexFromPoint(e.Location);
        if (idx < 0) return false;

        Rectangle rect = listBox.GetItemRectangle(idx);
        if (rect.Bottom < e.Y || e.Y < rect.Top) return false;

        if (listBox.SelectionMode != SelectionMode.None) listBox.SelectedIndex = idx;
        return true;
    }

    protected void ListBox_ItemDraw (object sender, DrawItemEventArgs e) {
        ListBox listBox = (ListBox)sender;
        bool isSelected;
        if (listBox.SelectionMode != SelectionMode.None) {
            DrawItemState isSelectedMask = DrawItemState.Selected;
            isSelected = (e.State & isSelectedMask) == isSelectedMask;
        } else {
            isSelected = false;
        }

        if (0 <= e.Index) {
            Color backColor = isSelected ? listBox.ForeColor : listBox.BackColor;
            using (SolidBrush backBrush = new SolidBrush(backColor)) 
                e.Graphics.FillRectangle(backBrush, e.Bounds);
        }

        Color foreColor = isSelected ? listBox.BackColor : listBox.ForeColor;
        using (SolidBrush textBrush = new SolidBrush(foreColor)) {
            StringFormat sf = new StringFormat();
            sf.LineAlignment = StringAlignment.Center;
            e.Graphics.DrawString(listBox.Items[e.Index].ToString(), e.Font, textBrush, e.Bounds, sf);
        }
    }


    internal static void Exit () {
        Program.Client.Disconnect();
        Application.Exit();
    }

}
