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
        Send = new Button();
        MessagesList = new ListBox();
        SuspendLayout();
        // 
        // TextField
        // 
        TextField.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        TextField.BackColor = Color.FromArgb(16, 16, 16);
        TextField.BorderStyle = BorderStyle.None;
        TextField.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        TextField.ForeColor = Color.FromArgb(227, 208, 255);
        TextField.Location = new Point(13, 525);
        TextField.Margin = new Padding(4);
        TextField.Name = "TextField";
        TextField.Size = new Size(260, 19);
        TextField.TabIndex = 0;
        TextField.KeyDown += TextField_KeyDown;
        // 
        // Send
        // 
        Send.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        Send.BackColor = Color.FromArgb(16, 16, 16);
        Send.FlatAppearance.BorderColor = Color.FromArgb(64, 64, 64);
        Send.FlatAppearance.BorderSize = 0;
        Send.FlatStyle = FlatStyle.Flat;
        Send.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        Send.ForeColor = Color.FromArgb(227, 208, 255);
        Send.Location = new Point(281, 525);
        Send.Margin = new Padding(4);
        Send.Name = "Send";
        Send.Size = new Size(75, 19);
        Send.TabIndex = 5;
        Send.Text = "Send";
        Send.UseCompatibleTextRendering = true;
        Send.UseVisualStyleBackColor = false;
        Send.Click += Send_Click;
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
        MessagesList.Size = new Size(343, 513);
        MessagesList.TabIndex = 12;
        // 
        // FormChat
        // 
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(369, 557);
        Controls.Add(MessagesList);
        Controls.Add(Send);
        Controls.Add(TextField);
        Font = new Font("Consolas", 12F);
        ForeColor = Color.FromArgb(227, 208, 255);
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        Name = "FormChat";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox TextField;
    private Button Send;
    private ListBox MessagesList;
}
