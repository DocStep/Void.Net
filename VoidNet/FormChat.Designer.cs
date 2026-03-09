namespace VoidNet;

partial class FormChat {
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
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FormChat));
        TextField = new TextBox();
        SendButton = new Button();
        MessagesList = new ListBox_InstantScroll();
        StatusText = new Label();
        RoomsList = new ListBox_InstantScroll();
        UsersButton = new Button();
        SuspendLayout();
        // 
        // TextField
        // 
        TextField.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        TextField.BackColor = Color.FromArgb(16, 16, 16);
        TextField.BorderStyle = BorderStyle.None;
        TextField.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        TextField.ForeColor = Color.FromArgb(227, 208, 255);
        TextField.Location = new Point(181, 529);
        TextField.Margin = new Padding(4);
        TextField.Name = "TextField";
        TextField.Size = new Size(607, 19);
        TextField.TabIndex = 0;
        TextField.KeyDown += TextField_KeyDown;
        // 
        // SendButton
        // 
        SendButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        SendButton.BackColor = Color.FromArgb(16, 16, 16);
        SendButton.FlatAppearance.BorderColor = Color.FromArgb(64, 64, 64);
        SendButton.FlatAppearance.BorderSize = 0;
        SendButton.FlatStyle = FlatStyle.Flat;
        SendButton.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        SendButton.ForeColor = Color.FromArgb(227, 208, 255);
        SendButton.Location = new Point(796, 529);
        SendButton.Margin = new Padding(4);
        SendButton.Name = "SendButton";
        SendButton.Size = new Size(75, 19);
        SendButton.TabIndex = 5;
        SendButton.Text = "Send";
        SendButton.UseCompatibleTextRendering = true;
        SendButton.UseVisualStyleBackColor = false;
        SendButton.Click += Send_Click;
        // 
        // MessagesList
        // 
        MessagesList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        MessagesList.BackColor = Color.FromArgb(16, 16, 16);
        MessagesList.BorderStyle = BorderStyle.None;
        MessagesList.DrawMode = DrawMode.OwnerDrawVariable;
        MessagesList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        MessagesList.ForeColor = Color.FromArgb(227, 208, 255);
        MessagesList.FormattingEnabled = true;
        MessagesList.IntegralHeight = false;
        MessagesList.Location = new Point(181, 0);
        MessagesList.Margin = new Padding(4);
        MessagesList.Name = "MessagesList";
        MessagesList.SelectionMode = SelectionMode.None;
        MessagesList.Size = new Size(690, 502);
        MessagesList.TabIndex = 12;
        MessagesList.DrawItem += MessagesList_DrawItem;
        MessagesList.MeasureItem += MessagesList_MeasureItem;
        //MessagesList.MouseWheel += MessagesList_MouseWheel;
        // 
        // StatusText
        // 
        StatusText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        StatusText.AutoSize = true;
        StatusText.Location = new Point(181, 506);
        StatusText.Name = "StatusText";
        StatusText.Size = new Size(63, 19);
        StatusText.TabIndex = 13;
        StatusText.Text = "Status";
        // 
        // RoomsList
        // 
        RoomsList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        RoomsList.BackColor = Color.FromArgb(16, 16, 16);
        RoomsList.BorderStyle = BorderStyle.None;
        RoomsList.DrawMode = DrawMode.OwnerDrawVariable;
        RoomsList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        RoomsList.ForeColor = Color.FromArgb(227, 208, 255);
        RoomsList.FormattingEnabled = true;
        RoomsList.IntegralHeight = false;
        RoomsList.Location = new Point(0, 38);
        RoomsList.Margin = new Padding(4);
        RoomsList.Name = "RoomsList";
        RoomsList.Size = new Size(173, 510);
        RoomsList.TabIndex = 14;
        RoomsList.DrawItem += RoomsList_DrawItem;
        RoomsList.MeasureItem += RoomsList_MeasureItem;
        RoomsList.SelectedIndexChanged += RoomsList_SelectedIndexChanged;
        RoomsList.MouseDown += RoomsList_MouseDown;
        // 
        // UsersButton
        // 
        UsersButton.BackColor = Color.FromArgb(16, 16, 16);
        UsersButton.FlatAppearance.BorderColor = Color.FromArgb(64, 64, 64);
        UsersButton.FlatAppearance.BorderSize = 0;
        UsersButton.FlatStyle = FlatStyle.Flat;
        UsersButton.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        UsersButton.ForeColor = Color.FromArgb(227, 208, 255);
        UsersButton.Location = new Point(0, 0);
        UsersButton.Margin = new Padding(4);
        UsersButton.Name = "UsersButton";
        UsersButton.Size = new Size(173, 30);
        UsersButton.TabIndex = 15;
        UsersButton.Text = "Users";
        UsersButton.UseCompatibleTextRendering = true;
        UsersButton.UseVisualStyleBackColor = false;
        UsersButton.Click += UsersButton_Click;
        // 
        // FormChat
        // 
        AllowDrop = true;
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(884, 561);
        Controls.Add(UsersButton);
        Controls.Add(RoomsList);
        Controls.Add(StatusText);
        Controls.Add(MessagesList);
        Controls.Add(SendButton);
        Controls.Add(TextField);
        Font = new Font("Consolas", 12F);
        ForeColor = Color.FromArgb(227, 208, 255);
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        Name = "FormChat";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net";
        FormClosing += FormChat_FormClosing;
        ResizeBegin += FormChat_ResizeBegin;
        ResizeEnd += FormChat_ResizeEnd;
        DragDrop += FormChat_DragDrop;
        DragEnter += FormChat_DragEnter;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox TextField;
    private Button SendButton;
    private ListBox_InstantScroll MessagesList;
    private Label StatusText;
    private ListBox_InstantScroll RoomsList;
    private Button UsersButton;
}
