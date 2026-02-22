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
        MessagesList = new ListBox();
        StatusText = new Label();
        SuspendLayout();
        // 
        // TextField
        // 
        TextField.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        TextField.BackColor = Color.FromArgb(16, 16, 16);
        TextField.BorderStyle = BorderStyle.None;
        TextField.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        TextField.ForeColor = Color.FromArgb(227, 208, 255);
        TextField.Location = new Point(13, 529);
        TextField.Margin = new Padding(4);
        TextField.Name = "TextField";
        TextField.Size = new Size(775, 19);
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
        MessagesList.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        MessagesList.ForeColor = Color.FromArgb(227, 208, 255);
        MessagesList.FormattingEnabled = true;
        MessagesList.HorizontalScrollbar = true;
        MessagesList.IntegralHeight = false;
        MessagesList.Location = new Point(13, 0);
        MessagesList.Margin = new Padding(4);
        MessagesList.Name = "MessagesList";
        MessagesList.SelectionMode = SelectionMode.None;
        MessagesList.Size = new Size(858, 502);
        MessagesList.TabIndex = 12;
        // 
        // StatusText
        // 
        StatusText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        StatusText.AutoSize = true;
        StatusText.Location = new Point(12, 506);
        StatusText.Name = "StatusText";
        StatusText.Size = new Size(54, 19);
        StatusText.TabIndex = 13;
        StatusText.Text = "State";
        // 
        // FormChat
        // 
        AllowDrop = true;
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(884, 561);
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
        DragDrop += FormChat_DragDrop;
        DragEnter += FormChat_DragEnter;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox TextField;
    private Button SendButton;
    private ListBox MessagesList;
    private Label StatusText;
}
