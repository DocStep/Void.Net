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
        UsersList = new ListBox();
        SuspendLayout();
        // 
        // UsersList
        // 
        UsersList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        UsersList.BackColor = Color.FromArgb(16, 16, 16);
        UsersList.BorderStyle = BorderStyle.None;
        UsersList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        UsersList.ForeColor = Color.FromArgb(227, 208, 255);
        UsersList.FormattingEnabled = true;
        UsersList.HorizontalScrollbar = true;
        UsersList.IntegralHeight = false;
        UsersList.Location = new Point(0, 0);
        UsersList.Margin = new Padding(4);
        UsersList.Name = "UsersList";
        UsersList.SelectionMode = SelectionMode.None;
        UsersList.Size = new Size(284, 460);
        UsersList.TabIndex = 12;
        // 
        // FormUsers
        // 
        AllowDrop = true;
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(284, 461);
        Controls.Add(UsersList);
        Font = new Font("Consolas", 12F);
        ForeColor = Color.FromArgb(227, 208, 255);
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        Name = "FormUsers";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net";
        FormClosing += FormUsers_FormClosing;
        ResumeLayout(false);
    }

    #endregion
    private ListBox UsersList;
}
