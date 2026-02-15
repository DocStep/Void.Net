namespace VoidNet;

partial class Login {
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
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Login));
        LoginTextField = new TextBox();
        LoginButton = new Button();
        WaitingServerText = new Label();
        IPTextField = new TextBox();
        LoginText = new Label();
        IPText = new Label();
        SuspendLayout();
        // 
        // LoginTextField
        // 
        LoginTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        LoginTextField.BackColor = Color.FromArgb(16, 16, 16);
        LoginTextField.BorderStyle = BorderStyle.None;
        LoginTextField.Font = new Font("Consolas", 12F);
        LoginTextField.ForeColor = Color.FromArgb(227, 208, 255);
        LoginTextField.Location = new Point(13, 32);
        LoginTextField.Margin = new Padding(4);
        LoginTextField.Name = "LoginTextField";
        LoginTextField.Size = new Size(403, 19);
        LoginTextField.TabIndex = 0;
        LoginTextField.KeyDown += LoginTextField_KeyDown;
        // 
        // LoginButton
        // 
        LoginButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        LoginButton.BackColor = Color.FromArgb(16, 16, 16);
        LoginButton.BackgroundImageLayout = ImageLayout.None;
        LoginButton.FlatAppearance.BorderSize = 0;
        LoginButton.FlatStyle = FlatStyle.Flat;
        LoginButton.Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        LoginButton.ForeColor = Color.FromArgb(227, 208, 255);
        LoginButton.Location = new Point(13, 115);
        LoginButton.Margin = new Padding(4);
        LoginButton.Name = "LoginButton";
        LoginButton.Size = new Size(75, 19);
        LoginButton.TabIndex = 5;
        LoginButton.Text = "Login";
        LoginButton.UseCompatibleTextRendering = true;
        LoginButton.UseVisualStyleBackColor = false;
        LoginButton.Click += LoginButton_Click;
        // 
        // WaitingServerText
        // 
        WaitingServerText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        WaitingServerText.AutoSize = true;
        WaitingServerText.Font = new Font("Consolas", 12F);
        WaitingServerText.ForeColor = Color.FromArgb(227, 208, 255);
        WaitingServerText.Location = new Point(96, 115);
        WaitingServerText.Margin = new Padding(4, 0, 4, 0);
        WaitingServerText.Name = "WaitingServerText";
        WaitingServerText.Size = new Size(108, 19);
        WaitingServerText.TabIndex = 6;
        WaitingServerText.Text = "Waiting...1";
        // 
        // IPTextField
        // 
        IPTextField.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        IPTextField.BackColor = Color.FromArgb(16, 16, 16);
        IPTextField.BorderStyle = BorderStyle.None;
        IPTextField.Font = new Font("Consolas", 12F);
        IPTextField.ForeColor = Color.FromArgb(227, 208, 255);
        IPTextField.Location = new Point(13, 78);
        IPTextField.Margin = new Padding(4);
        IPTextField.Name = "IPTextField";
        IPTextField.Size = new Size(403, 19);
        IPTextField.TabIndex = 7;
        // 
        // LoginText
        // 
        LoginText.AutoSize = true;
        LoginText.Font = new Font("Consolas", 12F);
        LoginText.ForeColor = Color.FromArgb(227, 208, 255);
        LoginText.Location = new Point(13, 9);
        LoginText.Margin = new Padding(4, 0, 4, 0);
        LoginText.Name = "LoginText";
        LoginText.Size = new Size(45, 19);
        LoginText.TabIndex = 8;
        LoginText.Text = "Name";
        // 
        // IPText
        // 
        IPText.AutoSize = true;
        IPText.Font = new Font("Consolas", 12F);
        IPText.ForeColor = Color.FromArgb(227, 208, 255);
        IPText.Location = new Point(13, 55);
        IPText.Margin = new Padding(4, 0, 4, 0);
        IPText.Name = "IPText";
        IPText.Size = new Size(27, 19);
        IPText.TabIndex = 9;
        IPText.Text = "IP";
        // 
        // Login
        // 
        AutoScaleDimensions = new SizeF(9F, 19F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.None;
        ClientSize = new Size(429, 147);
        Controls.Add(IPText);
        Controls.Add(LoginText);
        Controls.Add(IPTextField);
        Controls.Add(WaitingServerText);
        Controls.Add(LoginButton);
        Controls.Add(LoginTextField);
        Font = new Font("Consolas", 12F, FontStyle.Regular, GraphicsUnit.Point, 0);
        ForeColor = Color.FromArgb(227, 208, 255);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        Icon = (Icon)resources.GetObject("$this.Icon");
        Margin = new Padding(4);
        MaximizeBox = false;
        Name = "Login";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Void.Net Login";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private TextBox LoginTextField;
    private Button LoginButton;
    private Label WaitingServerText;
    private TextBox IPTextField;
    private Label LoginText;
    private Label IPText;
}
