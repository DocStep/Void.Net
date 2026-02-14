namespace VoidNet;

partial class Main {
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
        TextField = new TextBox();
        Send = new Button();
        MessagesList = new ListBox();
        SuspendLayout();
        // 
        // TextField
        // 
        TextField.BackColor = Color.FromArgb(16, 16, 16);
        TextField.Font = new Font("Segoe UI", 12F);
        TextField.ForeColor = Color.FromArgb(224, 224, 224);
        TextField.Location = new Point(12, 421);
        TextField.Name = "TextField";
        TextField.Size = new Size(698, 29);
        TextField.TabIndex = 0;
        TextField.KeyDown += TextField_KeyDown;
        // 
        // Send
        // 
        Send.BackColor = Color.FromArgb(16, 16, 16);
        Send.FlatStyle = FlatStyle.Flat;
        Send.ForeColor = Color.FromArgb(224, 224, 224);
        Send.Location = new Point(713, 421);
        Send.Name = "Send";
        Send.Size = new Size(75, 29);
        Send.TabIndex = 5;
        Send.Text = "Send";
        Send.UseVisualStyleBackColor = false;
        Send.Click += Send_Click;
        // 
        // MessagesList
        // 
        MessagesList.BackColor = Color.FromArgb(16, 16, 16);
        MessagesList.Font = new Font("Segoe UI", 12F);
        MessagesList.ForeColor = Color.FromArgb(224, 224, 224);
        MessagesList.FormattingEnabled = true;
        MessagesList.Location = new Point(12, 12);
        MessagesList.Name = "MessagesList";
        MessagesList.SelectionMode = SelectionMode.None;
        MessagesList.Size = new Size(776, 403);
        MessagesList.TabIndex = 12;
        // 
        // Main
        // 
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.FromArgb(16, 16, 16);
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(800, 460);
        Controls.Add(MessagesList);
        Controls.Add(Send);
        Controls.Add(TextField);
        MaximumSize = new Size(816, 499);
        MinimumSize = new Size(816, 499);
        Name = "Main";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net";
        Load += Main_Load;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox TextField;
    private Button Send;
    private ListBox MessagesList;
}
