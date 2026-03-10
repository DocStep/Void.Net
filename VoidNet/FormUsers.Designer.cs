namespace VoidNet;

partial class FormUsers {
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose (bool disposing) {
        if (disposing && (components != null)) {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent () {
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormUsers));
        UsersOnlineList = new ListBox_InstantScroll();
        UsersOnlineText = new Label();
        UsersAllList = new ListBox_InstantScroll();
        UsersAllText = new Label();
        SuspendLayout();
        // 
        // UsersOnlineList
        // 
        UsersOnlineList.BackColor = Color.FromArgb(16, 16, 16);
        UsersOnlineList.BorderStyle = BorderStyle.None;
        UsersOnlineList.DrawMode = DrawMode.OwnerDrawVariable;
        UsersOnlineList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        UsersOnlineList.ForeColor = Color.FromArgb(230, 230, 230);
        UsersOnlineList.FormattingEnabled = true;
        UsersOnlineList.HorizontalScrollbar = true;
        UsersOnlineList.IntegralHeight = false;
        UsersOnlineList.Location = new Point(13, 26);
        UsersOnlineList.Margin = new Padding(4);
        UsersOnlineList.Name = "UsersOnlineList";
        UsersOnlineList.Size = new Size(214, 435);
        UsersOnlineList.TabIndex = 12;
        UsersOnlineList.DrawItem += UsersOnlineList_DrawItem;
        UsersOnlineList.MeasureItem += UsersOnlineList_MeasureItem;
        UsersOnlineList.SelectedIndexChanged += UsersOnlineList_SelectedIndexChanged;
        UsersOnlineList.MouseDown += UsersOnlineList_MouseDown;
        // 
        // UsersOnlineText
        // 
        UsersOnlineText.AutoSize = true;
        UsersOnlineText.ForeColor = Color.FromArgb(230, 230, 230);
        UsersOnlineText.Location = new Point(13, 3);
        UsersOnlineText.Name = "UsersOnlineText";
        UsersOnlineText.Size = new Size(63, 19);
        UsersOnlineText.TabIndex = 13;
        UsersOnlineText.Text = "Online";
        // 
        // UsersAllList
        // 
        UsersAllList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        UsersAllList.BackColor = Color.FromArgb(16, 16, 16);
        UsersAllList.BorderStyle = BorderStyle.None;
        UsersAllList.DrawMode = DrawMode.OwnerDrawVariable;
        UsersAllList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        UsersAllList.ForeColor = Color.FromArgb(230, 230, 230);
        UsersAllList.FormattingEnabled = true;
        UsersAllList.HorizontalScrollbar = true;
        UsersAllList.ImeMode = ImeMode.NoControl;
        UsersAllList.IntegralHeight = false;
        UsersAllList.Location = new Point(235, 26);
        UsersAllList.Margin = new Padding(4);
        UsersAllList.Name = "UsersAllList";
        UsersAllList.Size = new Size(214, 435);
        UsersAllList.TabIndex = 14;
        UsersAllList.DrawItem += UsersAllList_DrawItem;
        UsersAllList.MeasureItem += UsersAllList_MeasureItem;
        UsersAllList.SelectedIndexChanged += UsersAllList_SelectedIndexChanged;
        UsersAllList.MouseDown += UsersAllList_MouseDown;
        // 
        // UsersAllText
        // 
        UsersAllText.AutoSize = true;
        UsersAllText.ForeColor = Color.FromArgb(230, 230, 230);
        UsersAllText.Location = new Point(235, 3);
        UsersAllText.Name = "UsersAllText";
        UsersAllText.Size = new Size(36, 19);
        UsersAllText.TabIndex = 15;
        UsersAllText.Text = "All";
        // 
        // FormUsers
        // 
        AllowDrop = true;
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(462, 461);
        Controls.Add(UsersAllText);
        Controls.Add(UsersAllList);
        Controls.Add(UsersOnlineText);
        Controls.Add(UsersOnlineList);
        Font = new Font("Consolas", 12F);
        ForeColor = Color.FromArgb(227, 208, 255);
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        Name = "FormUsers";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net";
        FormClosing += FormUsers_FormClosing;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion
    private ListBox_InstantScroll UsersOnlineList;
    private Label UsersOnlineText;
    private ListBox_InstantScroll UsersAllList;
    private Label UsersAllText;
}
